using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Pocs;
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

    private Action<PocTargetConfig>? _edit;

    /// <summary>2026-12-01-ebf3a: the GitOps repo's provider and what it was given, when gitops_repo names another repo.</summary>
    private readonly Mock<ISourceProvider> _gitops = new();

    /// <summary>2026-12-01-ebf3b: the Azure DevOps pipeline definitions Install sets up, and the catalog's secrets.</summary>
    private readonly Mock<IPipelineDefinitions> _definitions = new();
    private readonly Dictionary<string, string> _secrets = new() { ["poc_push"] = "push-value" };
    private readonly List<IReadOnlyList<RepoFile>> _gitopsWrites = [];
    private readonly Dictionary<string, string> _gitopsHeld = new(StringComparer.Ordinal);

    /// <summary>2026-12-01-d644b: what the dry-run push answers, and the fake branches it was asked on.</summary>
    private string? _refusePush;
    private readonly List<GitOps.FakeGitOpsBranch> _branches = [];

    public PocTargetInstallTests()
    {
        Fake(_gitops, _gitopsWrites, _gitopsHeld);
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

    // 2026-12-01-2e9e: a template in the deploy root's subtree is a warning after Install, never a failure.
    [Fact]
    public async Task Execute_ATemplateBelowTheRepoRootDeployRoot_SucceedsAndWarnsTheSyncScope()
    {
        _edit = t => t.DeployRoot = "";

        var result = await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        result.Message.Should().Contain("below the deploy root the repository root").And.Contain("exclude 'poc-template/**'");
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
    // 2026-12-01-f674: as one file, poc.yaml, holding the four documents.
    [Fact]
    public async Task Execute_WritesTheGatewayStarterFileOnce()
    {
        await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);
        await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);

        _writes.Should().HaveCount(2);
        _writes[1].Select(f => f.Path).Should().Equal("poc-template/app/poc.yaml");
        var starter = _held["poc-template/app/poc.yaml"];
        foreach (var kind in new[] { "Namespace", "Deployment", "Service", "HTTPRoute" }) starter.Should().Contain($"kind: {kind}\n");
        starter.Should().Contain("- name: \"poc-gateway\"").And.Contain("namespace: \"gateway-system\"")
            .And.Contain("hostnames: [\"{host}\"]").And.NotContain("@@");
        starter.Should().Contain("image: \"{image}\"").And.Contain("replicas: {replicas}")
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

    // 2026-12-01-d644b: the GitOps push token is proven by a dry-run push before anything is written.
    [Fact]
    public async Task Execute_APushTokenThatCannotPush_FailsNamingIt_BeforeAnyWrite()
    {
        _edit = t => (t.GitopsRepo, t.GitopsPushSecret) = ("poc-ops", "ops_push");
        _refusePush = "git push --dry-run failed (exit 128): remote: You are not allowed to push code to this project.";

        var result = await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("pocs.targets[].gitops_push_secret 'ops_push' of target 'main' cannot push to poc-ops")
            .And.Contain("write_repository").And.Contain("not allowed to push");
        (_writes.Count, _gitopsWrites.Count).Should().Be((0, 0));
        _branches.SelectMany(b => b.DryRunAs).Should().ContainSingle().Which.Auth.Should().Be("ops_push");
    }

    [Fact]
    public async Task Execute_WithAPushToken_WritesTheTemplateAsIt()
    {
        _edit = t => (t.GitopsRepo, t.GitopsPushSecret) = ("poc-ops", "ops_push");

        var result = await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        _branches.SelectMany(b => b.PushedAs).Should().ContainSingle().Which.Auth.Should().Be("ops_push");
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

    // 2026-12-01-f674: the ApplicationSet is retired; Install writes the pipeline and the template, argo set or not.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Execute_WritesPipelineAndTemplate_AndNoApplicationSet(bool argo)
    {
        if (!argo) _edit = target => target.Argo = null;

        var result = await Handler().ExecuteAsync(new PocTargetInstallContext(new PipelineContext(), "main"), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        _writes.Should().HaveCount(2, "the pipeline, then the app template");
        result.Message.Should().NotContain("ApplicationSet");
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
            new PocAppTemplateWrite(Checkout(), new PocAppTemplateDefaults(new PocYamlFill())),
            new PocPushCredential(Secrets()), new PocPipelineDefinition(Definitions(), sources,
                Microsoft.Extensions.Logging.Abstractions.NullLogger<PocPipelineDefinition>.Instance));
    }

    /// <summary>2026-12-01-d644a: the app template goes through git — a clone of the GitOps repo over the same files.</summary>
    private IPocGitOpsCheckout Checkout()
    {
        var source = new GitOps.FakeGitOpsBranch(_held, _writes) { RefusePush = _refusePush };
        var gitops = new GitOps.FakeGitOpsBranch(_gitopsHeld, _gitopsWrites) { RefusePush = _refusePush };
        _branches.AddRange([source, gitops]);
        var checkout = new Mock<IPocGitOpsCheckout>();
        checkout.Setup(c => c.OpenAsync(It.IsAny<RepoConnection>(), It.IsAny<PocTargetConfig>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>()))
            .Returns((RepoConnection repo, PocTargetConfig target, IReadOnlyList<string> paths, CancellationToken ct) =>
                (repo.Name == "poc-ops" ? gitops : source).OpenAsync(repo, target, paths, ct));
        return checkout.Object;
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
