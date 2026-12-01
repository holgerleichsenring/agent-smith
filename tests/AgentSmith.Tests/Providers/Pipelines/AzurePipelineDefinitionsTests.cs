using System.Text.Json;
using AgentSmith.Infrastructure.Services.Providers.Pipelines;
using FluentAssertions;

namespace AgentSmith.Tests.Providers.Pipelines;

/// <summary>2026-12-01-ebf3b: Azure DevOps pipeline definitions over REST — found by name with each one read for its
/// repository and file, created through the pipelines API, updated as a whole GET + PUT that keeps every property.</summary>
public sealed class AzurePipelineDefinitionsTests
{
    private const string Api = "https://dev.azure.com/example/pocs/_apis";
    private readonly FakePipelineHost _host = new();

    private AzurePipelineDefinitions Sut() => new(_host.Http(), Api, "poc-src");

    [Fact]
    public async Task Find_ListsByNameAndReadsEachDefinition()
    {
        _host.On("GET", "/build/definitions?name=poc-build-main&api-version=7.1", """{"value":[{"id":7}]}""")
            .On("GET", "/build/definitions/7?api-version=7.1",
                """{"id":7,"name":"poc-build-main","path":"\\","repository":{"id":"repo-1"},"process":{"yamlFilename":"/pocs/azure-pipelines.poc-build.yml"}}""");

        var found = await Sut().FindAsync("poc-build-main", default);

        found.Should().ContainSingle().Which.Should().Be(new AgentSmith.Contracts.Providers.HostPipelineDefinition(
            7, "poc-build-main", "\\", "repo-1", "pocs/azure-pipelines.poc-build.yml"));
    }

    [Fact]
    public async Task Create_PostsAYamlPipelineOfTheRepositoryAtTheRootFolder()
    {
        _host.On("POST", "/pipelines?api-version=7.1", """{"id":42}""");

        (await Sut().CreateAsync("poc-build-main", "pocs/azure-pipelines.poc-build.yml", "repo-1", default)).Should().Be(42);

        var body = JsonDocument.Parse(_host.Requests.Single().Body!).RootElement;
        (body.GetProperty("name").GetString(), body.GetProperty("folder").GetString()).Should().Be(("poc-build-main", "\\"));
        var configuration = body.GetProperty("configuration");
        configuration.GetProperty("path").GetString().Should().Be("/pocs/azure-pipelines.poc-build.yml");
        configuration.GetProperty("repository").GetProperty("id").GetString().Should().Be("repo-1");
    }

    [Fact]
    public async Task Update_PutsTheWholeDefinitionBack_WithTheFileAndTheSecrets_KeepingTheRest()
    {
        _host.On("GET", "/build/definitions/7?api-version=7.1",
                """{"id":7,"revision":5,"queue":{"id":3},"process":{"type":2,"yamlFilename":"old.yml"},"variables":{"OTHER":{"value":"x"}}}""")
            .On("PUT", "/build/definitions/7?api-version=7.1", """{"id":7}""");

        await Sut().UpdateAsync(7, "pocs/azure-pipelines.poc-build.yml", new Dictionary<string, string> { ["POC_REGISTRY_PASSWORD"] = "pw" }, default);

        var put = JsonDocument.Parse(_host.Requests.Single(r => r.Method == "PUT").Body!).RootElement;
        (put.GetProperty("revision").GetInt32(), put.GetProperty("queue").GetProperty("id").GetInt32()).Should().Be((5, 3));
        put.GetProperty("process").GetProperty("yamlFilename").GetString().Should().Be("pocs/azure-pipelines.poc-build.yml");
        put.GetProperty("variables").GetProperty("OTHER").GetProperty("value").GetString().Should().Be("x");
        var secret = put.GetProperty("variables").GetProperty("POC_REGISTRY_PASSWORD");
        (secret.GetProperty("value").GetString(), secret.GetProperty("isSecret").GetBoolean()).Should().Be(("pw", true));
    }

    [Fact]
    public async Task VariablesAndRepository_AreReadBack()
    {
        _host.On("GET", "/build/definitions/7?api-version=7.1", """{"id":7,"variables":{"POC_REGISTRY_USER":{"value":"u"},"POC_REGISTRY_PASSWORD":{"isSecret":true}}}""")
            .On("GET", "/git/repositories/poc-src?api-version=7.1", """{"id":"repo-1"}""");

        (await Sut().VariablesAsync(7, default)).Should().BeEquivalentTo(["POC_REGISTRY_USER", "POC_REGISTRY_PASSWORD"]);
        (await Sut().RepositoryIdAsync(default)).Should().Be("repo-1");
    }
}
