using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Deployment;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Application.Services.Pocs.Lifetime;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging.Abstractions;
using AgentSmith.Tests.Pocs.Lifetime;
using Moq;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>2026-11-23-c81eb: GitOpsCommitHandler over the real render and commit, an in-memory branch holding the
/// default template, an in-memory row and recorded events.</summary>
internal sealed class GitOpsCommitRig
{
    public FakeGitOpsBranch Branch { get; } = new();

    public FakeGitOpsStore Store { get; } = new();

    public List<PocDeployedEvent> Published { get; } = [];

    public List<PocActedEvent> Acted { get; } = [];

    public PocsConfig Pocs { get; } = PocsConfigTests.Sound();

    /// <summary>2026-11-23-c81ee: the time the lifetime is computed at.</summary>
    public PocClock Clock { get; } = new(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));

    public GitOpsCommitRig()
    {
        foreach (var file in PocLegacyTemplate.Files) // 2026-12-01-ebf3c: the six-file template installed before the starter
            Branch.Files[$"poc-template/app/{file.Name}"] = file.Text;
    }

    public GitOpsCommitHandler Handler()
    {
        var events = new Mock<IEventPublisher>();
        events.Setup(e => e.PublishAsync(It.IsAny<RunEvent>(), It.IsAny<CancellationToken>()))
            .Callback<RunEvent, CancellationToken>((e, _) => Record(e)).Returns(Task.CompletedTask);
        var config = new AgentSmithConfig // 2026-12-01-ebf3a: the target's repos come from the catalog
        {
            Pocs = Pocs,
            Repos = new()
            {
                [Pocs.Targets[0].SourceRepo] = new RepoConnection { Name = "poc-src", Type = RepoType.GitHub, Url = "https://github.com/example/poc-src" },
                ["poc-ops"] = new RepoConnection { Name = "poc-ops", Type = RepoType.GitHub, Url = "https://github.com/example/poc-ops" },
            },
        };
        var source = new PocsConfigSource(Mock.Of<IConfigurationLoader>(l => l.LoadConfig(It.IsAny<string>()) == config), new ServerContext("c.yml"));
        var factory = Mock.Of<ISourceProviderFactory>(f => f.Create(It.IsAny<RepoConnection>()) == Mock.Of<ISourceProvider>()); // 2026-12-01-d644a: the source branch delete only; GitOps goes through Branch
        var file = new PocDeployFile();
        var planner = new PocGitOpsPlanner(new PocTemplateRead(), PocRenderRig.Render(),
            new PocDeployFilePlan(file, PocRenderRig.SealedDocuments(file), new PocLegacyDeployFolder(file)), new PocSealedScope());
        var acted = new PocActedPublisher(events.Object, TimeProvider.System);
        var commit = new PocGitOpsCommit(Branch, planner, Store, new PocDeployedPublisher(events.Object, TimeProvider.System), acted);
        var delete = new PocGitOpsDelete(Branch, new PocDeployRemovalPlan(file, new PocLegacyDeployFolder(file)), Store, acted); // 2026-11-23-c81ed
        return new GitOpsCommitHandler(Store, source, new PocDesiredStates(Store, source, new PocLifetime(), Clock), new PocRenderInputs(Store), commit, delete,
            new PocTargetRepos(Mock.Of<IConnectionRepoUrlBuilder>()),
            new AgentSmith.Application.Services.Pocs.Commit.PocSourceBranchDelete(factory, NullLogger<AgentSmith.Application.Services.Pocs.Commit.PocSourceBranchDelete>.Instance),
            NullLogger<GitOpsCommitHandler>.Instance);
    }

    private void Record(RunEvent e)
    {
        if (e is PocDeployedEvent deployed) Published.Add(deployed);
        if (e is PocActedEvent act) Acted.Add(act);
    }

    public GitOpsCommitContext Context(PocSealResult? seal, string runId = "run-1")
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.RunId, runId);
        pipeline.Set(ContextKeys.PocId, "7");
        pipeline.Set(ContextKeys.PocRevision, "2");
        pipeline.Set(ContextKeys.PocActor, "ann");
        pipeline.Set(ContextKeys.PocImageDigest, PocRenderRig.Digest);
        if (seal is not null) pipeline.Set(ContextKeys.PocSeal, seal);
        var project = new ResolvedProject { Name = "poc-ann", Repos = [new RepoConnection { Name = "poc-src", Type = RepoType.GitHub, Url = "https://github.com/example/poc-src" }] };
        return new GitOpsCommitContext(pipeline, project, PocSeeds.From(pipeline));
    }

    public Task<CommandResult> RunAsync(PocSealResult? seal, string runId = "run-1") => Handler().ExecuteAsync(Context(seal, runId), default);

}
