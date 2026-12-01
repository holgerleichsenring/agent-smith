using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Argo;
using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;
using AgentSmith.Server.Services.Acts;
using AgentSmith.Server.Services.Pocs.Targets;
using AgentSmith.Server.Services.Tickets;
using AgentSmith.Tests.Pocs.Argo;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Pocs.Build;

/// <summary>2026-11-23-933dd: the poc-target-install run writes the build pipeline once, refuses a foreign file at its
/// path, and the Install action starts it as a run on the installation.</summary>
public sealed class PocTargetInstallTests
{
    private readonly Mock<ISourceProvider> _provider = new();
    private readonly List<IReadOnlyList<RepoFile>> _writes = [];
    private readonly Dictionary<string, string> _held = new(StringComparer.Ordinal);

    /// <summary>2026-11-23-c81ec: the target's Argo CD the install upserts the ApplicationSet on.</summary>
    internal FakeArgoCd Argo { get; } = new();

    private IArgoCdClient? _argoOverride;

    private Action<PocTargetConfig>? _edit;

    /// <summary>2026-12-01-ebf3a: the GitOps repo's provider and what it was given, when gitops_repo names another repo.</summary>
    private readonly Mock<ISourceProvider> _gitops = new();

    /// <summary>2026-12-01-ebf3b: the Azure DevOps pipeline definitions Install sets up, and the catalog's secrets.</summary>
    private readonly Mock<IPipelineDefinitions> _definitions = new();
    private readonly Dictionary<string, string> _secrets = new() { ["poc_push"] = "push-value" };
    private readonly List<IReadOnlyList<RepoFile>> _gitopsWrites = [];

    public PocTargetInstallTests()
    {
        Fake(_gitops, _gitopsWrites, new Dictionary<string, string>(StringComparer.Ordinal));
        Fake(_provider, _writes, _held);
    }

    private static void Fake(Mock<ISourceProvider> provider, List<IReadOnlyList<RepoFile>> writes, Dictionary<string, string> held)
    {
        provider.Setup(p => p.GetDefaultBranchAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new BranchName("main"));
        provider.Setup(p => p.TryReadFileAsync(It.IsAny<string>(), It.IsAny<BranchName>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string path, BranchName _, CancellationToken _) => held.GetValueOrDefault(path));
        provider.Setup(p => p.ListFilesUnderAsync(It.IsAny<string>(), It.IsAny<BranchName>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string folder, BranchName _, int _, CancellationToken _) =>
                new RepoFileListing(held.Keys.Where(k => k.StartsWith(folder + "/", StringComparison.Ordinal)).ToList(), false));
        provider.Setup(p => p.WriteFilesToBranchAsync(It.IsAny<BranchName>(), It.IsAny<IReadOnlyList<RepoFile>>(), It.IsAny<string>(), It.IsAny<CancellationToken>(), It.IsAny<BranchName?>()))
            .Callback<BranchName, IReadOnlyList<RepoFile>, string, CancellationToken, BranchName?>((_, files, _, _, _) =>
            {
                writes.Add(files);
                foreach (var file in files) held[file.Path] = file.Content;
            })
            .ReturnsAsync(BranchWriteResult.Ok("abc123"));
    }

    [Fact]
    public async Task Execute_WritesTheDefinitionOnce_ASecondRunWritesNothingAndSaysSo()
    {
        var first = await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);
        var second = await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);

        first.IsSuccess.Should().BeTrue(first.Message);
        first.Message.Should().Contain("commit abc123").And.Contain(".github/workflows/poc-build.yml");
        _writes[0].Single().Path.Should().Be(".github/workflows/poc-build.yml");
        _writes.Should().HaveCount(2, "the pipeline, then the app template");
        second.Message.Should().Contain("nothing was written");
        second.Message.Should().Contain("already holds the app template");
    }

    // 2026-12-01-ebf3a: the pipeline goes to the source repo, the app template to the GitOps repo.
    [Fact]
    public async Task Execute_WithAGitOpsRepo_WritesThePipelineToTheSourceAndTheTemplateToTheGitOpsRepo()
    {
        _edit = t => t.GitopsRepo = "poc-ops";

        var result = await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        _writes.Should().ContainSingle().Which.Single().Path.Should().Be(".github/workflows/poc-build.yml");
        _gitopsWrites.Should().ContainSingle().Which.Should().OnlyContain(f => f.Path.StartsWith("poc-template/app/", StringComparison.Ordinal));
        result.Message.Should().Contain("poc-ops:poc-template/app/");
    }

    // 2026-12-01-ebf3b: on Azure DevOps Install creates the pipeline and hands it the push credential as secrets.
    [Fact]
    public async Task Execute_OnAzureDevOps_CreatesThePipelineWithThePushVariables()
    {
        _edit = t => (t.SourceRepo, t.Registry!.PushUser, t.Registry.PushPassword) = ("poc-azure", "pusher", "poc_push");
        _definitions.Setup(d => d.RepositoryIdAsync(It.IsAny<CancellationToken>())).ReturnsAsync("repo-1");
        _definitions.Setup(d => d.FindAsync("poc-build-main", It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _definitions.Setup(d => d.CreateAsync("poc-build-main", "pocs/azure-pipelines.poc-build.yml", "repo-1", It.IsAny<CancellationToken>())).ReturnsAsync(42);

        var result = await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        result.Message.Should().Contain("The pipeline 'poc-build-main' in Azure DevOps is created")
            .And.Contain("POC_REGISTRY_USER and POC_REGISTRY_PASSWORD are set as secrets").And.NotContain("push-value");
        _definitions.Verify(d => d.UpdateAsync(42, "pocs/azure-pipelines.poc-build.yml", It.Is<IReadOnlyDictionary<string, string>>(v =>
            v["POC_REGISTRY_USER"] == "pusher" && v["POC_REGISTRY_PASSWORD"] == "push-value"), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task Execute_OnAzureDevOps_WithoutThePushPassword_FailsBeforeAnyWrite()
    {
        _edit = t => (t.SourceRepo, t.Registry!.PushUser, t.Registry.PushPassword) = ("poc-azure", "pusher", "missing");

        var result = await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("push_password of target 'main' names 'missing'");
        _writes.Should().BeEmpty();
    }

    [Fact]
    public async Task Execute_OnGitHub_AsksForNoDefinition()
    {
        var result = await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        _definitions.VerifyNoOtherCalls();
    }

    // 2026-12-01-ebf3c: the Gateway API starter is written once, under <template_path>/app/, routed through the gateway.
    [Fact]
    public async Task Execute_WritesTheFourGatewayStarterFilesOnce()
    {
        await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);
        await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);

        _writes.Should().HaveCount(2);
        _writes[1].Select(f => f.Path).Should().BeEquivalentTo(
            new[] { "namespace", "deployment", "service", "httproute" }.Select(n => $"poc-template/app/{n}.yaml"));
        _held["poc-template/app/httproute.yaml"].Should().Contain("- name: \"poc-gateway\"").And.Contain("namespace: \"gateway-system\"")
            .And.Contain("hostnames: [\"{host}\"]").And.NotContain("@@");
        _held["poc-template/app/deployment.yaml"].Should().Contain("image: \"{image}\"").And.Contain("replicas: {replicas}")
            .And.Contain("optional: true").And.Contain("agent-smith.io/variables-checksum: \"{variables_checksum}\"");
    }

    [Fact]
    public async Task Execute_AnEmptyTemplateFolderWithoutAGateway_FailsBeforeAnyWrite()
    {
        _edit = t => t.Gateway = new PocGatewayConfig();

        var result = await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("pocs.targets[].gateway.name and namespace of target 'main' are not both set");
        _writes.Should().BeEmpty();
    }

    [Fact]
    public async Task Execute_AnOperatorEditedTemplateFile_IsNeverOverwritten()
    {
        _held["poc-template/app/deployment.yaml"] = "# mine\n";

        var result = await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        _held["poc-template/app/deployment.yaml"].Should().Be("# mine\n");
    }

    // 2026-11-30-6917: a folder holding the operator's own template is never topped up with the defaults it replaced.
    [Fact]
    public async Task Execute_TemplateFolderHoldingOnlyAnApplication_GetsNoDefaultFile()
    {
        _held["poc-template/app/application.yaml"] = "kind: Application\n";

        var result = await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        _held.Keys.Where(k => k.StartsWith("poc-template/app/", StringComparison.Ordinal)).Should().Equal("poc-template/app/application.yaml");
        result.Message.Should().Contain("already holds the app template");
    }

    [Fact]
    public async Task Execute_AFileAgentSmithDidNotWrite_IsRefusedNamingIt()
    {
        _held[".github/workflows/poc-build.yml"] = "name: ci\n";

        var result = await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain(".github/workflows/poc-build.yml").And.Contain("did not write");
        _writes.Should().BeEmpty();
    }

    // 2026-11-23-c81ec: the ApplicationSet is created on the first install; a stored one with server-added defaults but
    // an equal subset writes nothing, a changed one is upserted.
    [Fact]
    public async Task Execute_TheApplicationSet_IsCreatedThenUnchangedDespiteServerDefaults_ThenUpdatedWhenChanged()
    {
        var first = await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);
        Argo.StoredSet!["status"] = new System.Text.Json.Nodes.JsonObject { ["conditions"] = new System.Text.Json.Nodes.JsonArray() };
        Argo.StoredSet["metadata"]!["uid"] = "u-1";
        ((System.Text.Json.Nodes.JsonObject)Argo.StoredSet["spec"]!["template"]!["spec"]!)["revisionHistoryLimit"] = 10;
        var second = await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);
        Argo.StoredSet["spec"]!["generators"]![0]!["git"]!["requeueAfterSeconds"] = 180;
        var third = await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);

        first.Message.Should().Contain("The ApplicationSet pocs-main on Argo CD https://argocd.poc.example.internal is created.");
        second.Message.Should().Contain("is unchanged");
        third.Message.Should().Contain("is updated");
        Argo.Upserts.Should().HaveCount(2);
        Argo.Upserts[1]["spec"]!["generators"]![0]!["git"]!["requeueAfterSeconds"]!.GetValue<int>().Should().Be(30);
    }

    [Fact]
    public async Task Execute_ArgoRefusesTheToken_FailsNamingIt()
    {
        Argo.StoredSet = null;
        var refusing = new Mock<IArgoCdClient>();
        refusing.Setup(c => c.GetApplicationSetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AgentSmith.Contracts.Exceptions.ArgoCdException("Argo CD https://argocd.poc.example.internal answered status 403 for api/v1/applicationsets/pocs-main"));
        _argoOverride = refusing.Object;

        var result = await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("The ApplicationSet pocs-main was not installed").And.Contain("403");
    }

    // 2026-11-30-c7d6: an operator's app-of-apps deploys the folders; Install writes no ApplicationSet.
    [Fact]
    public async Task Execute_InstallApplicationSetFalse_WritesPipelineAndTemplate_AndNoApplicationSet()
    {
        _edit = target => target.Argo!.InstallApplicationSet = false;

        var result = await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        _writes.Should().HaveCount(2, "the pipeline, then the app template");
        Argo.Upserts.Should().BeEmpty();
        result.Message.Should().Contain("No ApplicationSet was installed").And.Contain("install_application_set");
    }

    [Fact]
    public async Task Execute_NoArgo_Succeeds_AndSaysNoApplicationSetWasInstalled()
    {
        _edit = target => target.Argo = null;

        var result = await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        result.Message.Should().Contain("No ApplicationSet was installed: pocs.targets[].argo of target 'main' is not set.");
    }

    [Fact]
    public async Task Execute_AnUnknownTarget_Fails() =>
        (await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "other"), default)).IsSuccess.Should().BeFalse();

    [Fact]
    public async Task Install_StartsTheRunOnTheInstallation_AndAnswersItsOutcome()
    {
        var runs = new Mock<IActRun>();
        runs.Setup(r => r.RunAsync(InstallationScope.Name, PipelinePresets.PocTargetInstallName, It.IsAny<IReadOnlyDictionary<string, object>>(),
                null, It.IsAny<string>())).ReturnsAsync(CommandResult.Ok("The build pipeline of target 'main' is commit abc123."));
        var launcher = new PocTargetInstallLauncher(runs.Object, new TicketProjects(Loader(), new ServerContext("c.yml")), TimeProvider.System);

        var answer = await launcher.InstallAsync("MAIN", default);

        answer!.Succeeded.Should().BeTrue();
        answer.Message.Should().Contain("abc123");
        answer.RunId.Should().NotBeNullOrEmpty();
        runs.Verify(r => r.RunAsync(InstallationScope.Name, PipelinePresets.PocTargetInstallName,
            It.Is<IReadOnlyDictionary<string, object>>(s => (string)s[ContextKeys.PocTargetName] == "main"), null, answer.RunId));
        (await launcher.InstallAsync("other", default)).Should().BeNull();
    }

    private PocTargetInstallHandler Handler()
    {
        var factory = new Mock<ISourceProviderFactory>();
        factory.Setup(f => f.Create(It.IsAny<RepoConnection>())).Returns(_provider.Object);
        factory.Setup(f => f.Create(It.Is<RepoConnection>(r => r.Name == "poc-ops"))).Returns(_gitops.Object); // 2026-12-01-ebf3a
        var sources = factory.Object;
        return new PocTargetInstallHandler(new PocsConfigSource(Loader(), new ServerContext("c.yml")),
            new PocTargetRepos(Mock.Of<IConnectionRepoUrlBuilder>()), PocPipelineTemplateTests.Template(), new PocPipelineWrite(sources),
            new PocAppTemplateWrite(sources, new PocAppTemplateDefaults(new PocYamlFill())),
            new PocApplicationSetInstall(_argoOverride is null ? Argo : Mock.Of<IArgoCdClientFactory>(f => f.Create(It.IsAny<PocArgoConfig>()) == _argoOverride), sources, new PocApplicationSet(), new PocApplicationSetMatch(),
                Microsoft.Extensions.Logging.Abstractions.NullLogger<PocApplicationSetInstall>.Instance),
            new PocPushCredential(Secrets()), new PocPipelineDefinition(Definitions(), sources,
                Microsoft.Extensions.Logging.Abstractions.NullLogger<PocPipelineDefinition>.Instance));
    }

    private ISecretValues Secrets()
    {
        var secrets = new Mock<ISecretValues>();
        secrets.Setup(s => s.Resolve(It.IsAny<string>())).Returns((string name) => _secrets.GetValueOrDefault(name));
        return secrets.Object;
    }

    private IPipelineDefinitionsFactory Definitions()
    {
        var factory = new Mock<IPipelineDefinitionsFactory>();
        factory.Setup(f => f.Create(It.Is<RepoConnection>(r => r.Type == RepoType.AzureDevOps))).Returns(_definitions.Object);
        return factory.Object;
    }

    private IConfigurationLoader Loader()
    {
        var pocs = PocsConfigTests.Sound();
        pocs.Targets[0].SourceRepo = "poc-src";
        _edit?.Invoke(pocs.Targets[0]);
        var config = new AgentSmithConfig
        {
            Pocs = pocs,
            Repos = new()
            {
                ["poc-src"] = new RepoConnection { Name = "poc-src", Type = RepoType.GitHub, Url = "https://github.com/example/poc-src" },
                ["poc-ops"] = new RepoConnection { Name = "poc-ops", Type = RepoType.GitLab, Url = "https://gitlab.example.internal/ops/poc-ops" },
                ["poc-azure"] = new RepoConnection { Name = "poc-azure", Type = RepoType.AzureDevOps, Url = "https://dev.azure.com/example/pocs/_git/poc-azure" },
            },
        };
        return Mock.Of<IConfigurationLoader>(l => l.LoadConfig(It.IsAny<string>()) == config);
    }
}
