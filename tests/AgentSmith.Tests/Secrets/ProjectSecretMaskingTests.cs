using AgentSmith.Application.Services.Loop.Sanity;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Runs;
using AgentSmith.Contracts.Services;
using FluentAssertions;
using Microsoft.Extensions.AI;

namespace AgentSmith.Tests.Secrets;

/// <summary>
/// 2026-11-30-9f35a: a project's own values are loaded apart from the installation's — never resolved by name nor listed
/// in All() — and masked only on a flow whose run frame names that project (or outside any run's frame), read live.
/// </summary>
public sealed class ProjectSecretMaskingTests
{
    private const string Alpha = "alpha-value-9f35a";
    private const string Beta = "beta-value-9f35a";
    private readonly RunMaskFrame _frame = new();

    private static AgentSmithConfig Config(string alpha = Alpha) => new()
    {
        Secrets = new Dictionary<string, string> { ["github_token"] = "installation-token-1" },
        ProjectSecrets = new Dictionary<string, IReadOnlyDictionary<string, string>>(ConfigNames.Comparer)
        {
            ["alpha"] = new Dictionary<string, string> { ["DB_URL"] = alpha },
            ["beta"] = new Dictionary<string, string> { ["DB_URL"] = Beta, ["github_token"] = "beta-shadow-1" },
        },
    };

    [Fact]
    public void SecretValues_AllAndResolve_NeverAnswerAProjectValue()
    {
        var values = new LoadedSecretValues(Config());

        values.All().Should().Equal("installation-token-1");
        values.Resolve("DB_URL").Should().BeNull();
        values.Resolve("github_token").Should().Be("installation-token-1");
        values.ProjectValues("ALPHA").Should().Equal(Alpha);
        values.AllProjectValues().Should().BeEquivalentTo(Alpha, Beta, "beta-shadow-1");
    }

    [Fact]
    public void SecretMasker_ProjectValue_MaskedInItsProjectsRunOnly()
    {
        var masker = new SecretMasker(new LoadedSecretValues(Config()), _frame);
        var text = $"{Alpha} {Beta}";

        using (_frame.Begin([], "alpha")) masker.Apply(text).Should().Be($"*** {Beta}");
        using (_frame.Begin([], "beta")) masker.Apply(text).Should().Be($"{Alpha} ***");
        masker.Apply(text).Should().Be("*** ***", "a flow outside any run's frame masks every project's values");
        using (_frame.Begin([], InstallationScope.Name)) masker.Apply(text).Should().Be("*** ***");
    }

    [Fact]
    public void SecretMasker_ValueWrittenMidRun_MaskedFromTheNextCall()
    {
        var values = new SwappableValues(new LoadedSecretValues(Config(alpha: "old-alpha-value")));
        var masker = new SecretMasker(values, _frame);
        using var run = _frame.Begin([], "alpha");
        masker.Apply(Alpha).Should().Be(Alpha);

        values.Current = new LoadedSecretValues(Config());

        masker.Apply(Alpha).Should().Be("***");
    }

    [Fact]
    public async Task MaskedPlaceholderWrite_AnotherProjectsValue_IsNotRefused()
    {
        var masker = new SecretMasker(new LoadedSecretValues(Config()), _frame);
        var calls = 0;
        var tool = new MaskedPlaceholderWrite(AIFunctionFactory.Create(() => { calls++; return "ok"; }, "write_file"));
        using var run = _frame.Begin([], "alpha");

        var content = masker.Apply($"connection={Beta}", SecretMasker.ProviderPlaceholder);
        await tool.InvokeAsync(new AIFunctionArguments { ["path"] = "a.txt", ["content"] = content });

        content.Should().Contain(Beta);
        calls.Should().Be(1, "another project's value is no placeholder in this project's run");
    }

    [Fact]
    public void CurrentSecretValues_ProjectValues_FollowTheLoadedConfiguration()
    {
        var store = new Moq.Mock<IConfigStore>();
        store.Setup(s => s.Catalog).Returns(new AgentSmith.Contracts.Models.ConfigStudio.ConfigCatalog());
        var loader = new Moq.Mock<IConfigurationLoader>();
        loader.Setup(l => l.LoadConfig(Moq.It.IsAny<string>())).Returns(Config());

        var values = new AgentSmith.Server.Services.Config.CurrentSecretValues(
            new AgentSmith.Server.Services.Config.CurrentConfigSnapshot(store.Object, loader.Object, new ServerContext("x")));

        values.ProjectValues("alpha").Should().Equal(Alpha);
        values.AllProjectValues().Should().Contain([Alpha, Beta]);
        values.All().Should().NotContain(Alpha);
    }

    private sealed class SwappableValues(ISecretValues initial) : ISecretValues
    {
        public ISecretValues Current { get; set; } = initial;
        public string? Resolve(string name) => Current.Resolve(name);
        public string? Unreadable(string name) => Current.Unreadable(name);
        public IReadOnlyList<string> All() => Current.All();
        public IReadOnlyList<string> ProjectValues(string project) => Current.ProjectValues(project);
        public IReadOnlyList<string> AllProjectValues() => Current.AllProjectValues();
    }
}
