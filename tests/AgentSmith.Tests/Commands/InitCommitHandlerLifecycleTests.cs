using AgentSmith.Contracts.Models;
using AgentSmith.Application.Services.Lifecycle;
using AgentSmith.Tests.TestHelpers;
using AgentSmith.Contracts.Services;
using AgentSmith.Application.Models;
using AgentSmith.Application.Services;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Domain.Entities;
using AgentSmith.Domain.Models;
using AgentSmith.Sandbox.Wire;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Commands;

/// <summary>
/// p0133: InitCommitHandler gains an optional ticket-lifecycle branch — when a
/// TicketId is in pipeline context (label-triggered init), the handler
/// transitions the ticket to done_status (or closes it) and posts a PR-link
/// summary, identical to the lifecycle CommitAndPRHandler runs. Slack-modal /
/// CLI init paths publish no TicketId; the lifecycle branch then no-ops.
/// </summary>
public sealed class InitCommitHandlerLifecycleTests
{
    private readonly Mock<ISourceProviderFactory> _sourceFactoryMock = new();
    private readonly Mock<ITicketProviderFactory> _ticketFactoryMock = new();
    private readonly Mock<ISourceProvider> _sourceProviderMock = new();
    private readonly Mock<ITicketProvider> _ticketProviderMock = new();
    private readonly Mock<ISandbox> _sandboxMock = new();
    private readonly InitCommitHandler _sut;

    public InitCommitHandlerLifecycleTests()
    {
        _sourceFactoryMock.Setup(f => f.Create(It.IsAny<RepoConnection>()))
            .Returns(_sourceProviderMock.Object);
        _ticketFactoryMock.Setup(f => f.Create(It.IsAny<TrackerConnection>()))
            .Returns(_ticketProviderMock.Object);

        _sourceProviderMock.Setup(s => s.CreatePullRequestAsync(
                It.IsAny<Repository>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<CancellationToken>(), It.IsAny<PullRequestTicket?>()))
            .ReturnsAsync("https://github.com/test/repo/pull/7");

        _sandboxMock.Setup(s => s.RunStepAsync(
                It.IsAny<Step>(), It.IsAny<IProgress<StepEvent>?>(), It.IsAny<CancellationToken>()))
            .Returns<Step, IProgress<StepEvent>?, CancellationToken>((step, _, _) =>
                Task.FromResult(new StepResult(StepResult.CurrentSchemaVersion, step.StepId, 0, false, 0.1, null)));

        _sut = new InitCommitHandler(
            _sourceFactoryMock.Object,
            _ticketFactoryMock.Object,
            new InitBranchCommit(new SandboxGitOperations(AgentSmith.Tests.TestSupport.TestPushers.Plain(), AgentSmith.Tests.TestSupport.TestGitCredentials.Resolver, NullLogger<SandboxGitOperations>.Instance, new StubSandboxFileReaderFactory(), new SandboxGitIdentity(NullLogger<SandboxGitIdentity>.Instance)), NullLogger<InitBranchCommit>.Instance),
            new TicketLifecycle(), new SandboxTargets(), NullLogger<InitCommitHandler>.Instance);
    }

    [Fact]
    public async Task ExecuteAsync_NoTicketIdInPipeline_SkipsLifecycleAndStillCommitsPR()
    {
        var context = CreateContext(NewPipelineWithSandbox());

        var result = await _sut.ExecuteAsync(context, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Message.Should().Contain("pull/7");

        _ticketProviderMock.Verify(t => t.FinalizeAsync(
            It.IsAny<TicketId>(), It.IsAny<string>(), It.IsAny<string?>(),
            It.IsAny<CancellationToken>()), Times.Never);
        _ticketFactoryMock.Verify(f => f.Create(It.IsAny<TrackerConnection>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_AnInitPullRequestIsAlreadyOpen_RefreshesItInsteadOfOpeningAnother()
    {
        // 2026-11-17-713ea: the init branch is cut fresh each run, so an init PR an earlier run
        // left open carries this run's work once pushed — opening a second one would be refused.
        _sourceProviderMock.Setup(s => s.FindOpenPullRequestAsync(It.IsAny<Repository>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("https://github.com/test/repo/pull/3");

        var result = await _sut.ExecuteAsync(CreateContext(NewPipelineWithSandbox()), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Message.Should().Contain("pull/3");
        _sourceProviderMock.Verify(s => s.UpdatePullRequestBodyAsync(
            "https://github.com/test/repo/pull/3", It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
        _sourceProviderMock.Verify(s => s.CreatePullRequestAsync(
            It.IsAny<Repository>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>(),
            It.IsAny<PullRequestTicket?>(), It.IsAny<bool>(), It.IsAny<BranchName?>()), Times.Never);
    }

    [Fact]
    public async Task ExecuteAsync_TicketIdWithDoneStatus_FinalizesAtomicallyWithStatus()
    {
        var pipeline = NewPipelineWithSandbox();
        pipeline.Set(ContextKeys.TicketId, new TicketId("42"));
        var context = CreateContext(pipeline, "closed");

        string? postedSummary = null;
        _ticketProviderMock.Setup(t => t.FinalizeAsync(
                It.IsAny<TicketId>(), It.IsAny<string>(), It.IsAny<string?>(),
                It.IsAny<CancellationToken>()))
            .Callback<TicketId, string, string?, CancellationToken>((_, s, _, _) => postedSummary = s)
            .Returns(Task.FromResult(TicketFinalizeResult.Moved()));

        var result = await _sut.ExecuteAsync(context, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();

        // Comment + transition collapsed into ONE provider call so AzDO can
        // land both as a single PATCH (no TF26071 rev race).
        _ticketProviderMock.Verify(t => t.FinalizeAsync(
            It.Is<TicketId>(id => id.Value == "42"),
            It.Is<string>(s => s.Contains("pull/7")),
            "closed",
            It.IsAny<CancellationToken>()), Times.Once);

        postedSummary.Should().Contain("pull/7");
        postedSummary.Should().Contain("Init Complete");
    }

    // 2026-11-18-550aa: the builder reads done_status from the project, so the init run finalizes to it.
    [Fact]
    public async Task ExecuteAsync_ContextFromBuilder_FinalizesWithTheProjectsDoneStatus()
    {
        var pipeline = NewPipelineWithSandbox();
        pipeline.Set(ContextKeys.TicketId, new TicketId("42"));
        pipeline.Set(ContextKeys.Repository, new Repository(new BranchName("agentsmith/init"), "https://github.com/test/repo"));
        pipeline.Set<IReadOnlyList<RepoConnection>>(ContextKeys.Repos, [new RepoConnection()]);
        var project = new ResolvedProject
        {
            Tracker = new TrackerConnection { Type = TrackerType.AzureDevOps },
            AzuredevopsTrigger = new WebhookTriggerConfig { DoneStatus = "Resolved" },
        };
        var context = (InitCommitContext)new AgentSmith.Application.Services.Builders.InitCommitContextBuilder().Build(
            PipelineCommand.Simple(CommandNames.InitCommit), project, pipeline);

        await _sut.ExecuteAsync(context, CancellationToken.None);

        _ticketProviderMock.Verify(t => t.FinalizeAsync(
            It.Is<TicketId>(id => id.Value == "42"), It.IsAny<string>(), "Resolved", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ExecuteAsync_TicketIdWithoutDoneStatus_FinalizesAtomicallyWithNullStatus()
    {
        var pipeline = NewPipelineWithSandbox();
        pipeline.Set(ContextKeys.TicketId, new TicketId("99"));
        var context = CreateContext(pipeline);

        string? postedSummary = null;
        _ticketProviderMock.Setup(t => t.FinalizeAsync(
                It.IsAny<TicketId>(), It.IsAny<string>(), It.IsAny<string?>(),
                It.IsAny<CancellationToken>()))
            .Callback<TicketId, string, string?, CancellationToken>((_, s, _, _) => postedSummary = s)
            .Returns(Task.FromResult(TicketFinalizeResult.Moved()));

        var result = await _sut.ExecuteAsync(context, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();

        _ticketProviderMock.Verify(t => t.FinalizeAsync(
            It.Is<TicketId>(id => id.Value == "99"),
            It.Is<string>(s => s.Contains("pull/7")),
            null,
            It.IsAny<CancellationToken>()), Times.Once);

        postedSummary.Should().Contain("pull/7");
    }

    [Fact]
    public async Task ExecuteAsync_TicketFinalizeFails_StillReturnsPRSuccess()
    {
        var pipeline = NewPipelineWithSandbox();
        pipeline.Set(ContextKeys.TicketId, new TicketId("42"));
        var context = CreateContext(pipeline, "closed");

        _ticketProviderMock.Setup(t => t.FinalizeAsync(
                It.IsAny<TicketId>(), It.IsAny<string>(), It.IsAny<string?>(),
                It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("API error"));

        var result = await _sut.ExecuteAsync(context, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Message.Should().Contain("pull/7");
    }

    [Fact]
    public async Task ExecuteAsync_MultiRepo_SummaryListsEveryRepoNotJustPrimary()
    {
        // Pre-fix the init summary only included `Primary PR: {url}`; with N
        // repos the operator reading the ticket only saw one of the N PRs.
        // Listing every repo + its PR keeps the ticket self-contained without
        // forcing a traversal into the primary PR body's sibling block.
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.Sandbox, _sandboxMock.Object);
        pipeline.Set<IReadOnlyDictionary<string, ISandbox>>(
            ContextKeys.Sandboxes,
            new Dictionary<string, ISandbox>(StringComparer.Ordinal)
            {
                ["server"] = _sandboxMock.Object,
                ["client"] = _sandboxMock.Object,
                ["docs"] = _sandboxMock.Object,
            });
        pipeline.Set(ContextKeys.TicketId, new TicketId("42"));
        var repo = new Repository(new BranchName("agentsmith/init"), "https://github.com/test/repo");
        var configs = new[]
        {
            new RepoConnection { Name = "server" },
            new RepoConnection { Name = "client" },
            new RepoConnection { Name = "docs" },
        };
        var context = new InitCommitContext(repo, configs, new TrackerConnection(), pipeline, "closed");

        string? postedSummary = null;
        _ticketProviderMock.Setup(t => t.FinalizeAsync(
                It.IsAny<TicketId>(), It.IsAny<string>(), It.IsAny<string?>(),
                It.IsAny<CancellationToken>()))
            .Callback<TicketId, string, string?, CancellationToken>((_, s, _, _) => postedSummary = s)
            .Returns(Task.FromResult(TicketFinalizeResult.Moved()));

        await _sut.ExecuteAsync(context, CancellationToken.None);

        postedSummary.Should().NotBeNull();
        postedSummary.Should().Contain("Pull requests");
        postedSummary.Should().Contain("**server**:");
        postedSummary.Should().Contain("**client**:");
        postedSummary.Should().Contain("**docs**:");
    }

    // p0321: the PR is init's output, not its success criterion — a re-init on an
    // already-bootstrapped repo commits nothing (SkippedNoChanges) and must STILL
    // move the ticket to done_status, or the tracker poller re-claims it forever.
    [Fact]
    public async Task InitCommit_NoChanges_FinalizesTicketToDoneStatus()
    {
        var pipeline = NewPipelineWithSandbox();
        pipeline.Set(ContextKeys.TicketId, new TicketId("42"));
        var context = CreateContext(pipeline, "closed");
        SetupCommitReportsNothingToCommit();

        string? postedSummary = null;
        _ticketProviderMock.Setup(t => t.FinalizeAsync(
                It.IsAny<TicketId>(), It.IsAny<string>(), It.IsAny<string?>(),
                It.IsAny<CancellationToken>()))
            .Callback<TicketId, string, string?, CancellationToken>((_, s, _, _) => postedSummary = s)
            .Returns(Task.FromResult(TicketFinalizeResult.Moved()));

        var result = await _sut.ExecuteAsync(context, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _sourceProviderMock.Verify(s => s.CreatePullRequestAsync(
            It.IsAny<Repository>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>(), It.IsAny<PullRequestTicket?>()), Times.Never);
        _ticketProviderMock.Verify(t => t.FinalizeAsync(
            It.Is<TicketId>(id => id.Value == "42"),
            It.IsAny<string>(),
            "closed",
            It.IsAny<CancellationToken>()), Times.Once);

        postedSummary.Should().Contain("No changes");
        postedSummary.Should().NotContain("Pull requests");
    }

    [Fact]
    public async Task InitCommit_PrOpened_FinalizesWithPrUrlSummary()
    {
        var pipeline = NewPipelineWithSandbox();
        pipeline.Set(ContextKeys.TicketId, new TicketId("42"));
        var context = CreateContext(pipeline, "closed");

        string? postedSummary = null;
        _ticketProviderMock.Setup(t => t.FinalizeAsync(
                It.IsAny<TicketId>(), It.IsAny<string>(), It.IsAny<string?>(),
                It.IsAny<CancellationToken>()))
            .Callback<TicketId, string, string?, CancellationToken>((_, s, _, _) => postedSummary = s)
            .Returns(Task.FromResult(TicketFinalizeResult.Moved()));

        var result = await _sut.ExecuteAsync(context, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _ticketProviderMock.Verify(t => t.FinalizeAsync(
            It.Is<TicketId>(id => id.Value == "42"),
            It.Is<string>(s => s.Contains("pull/7")),
            "closed",
            It.IsAny<CancellationToken>()), Times.Once);

        postedSummary.Should().Contain("Pull requests");
        postedSummary.Should().NotContain("No changes");
    }

    // p0321: CLI/Slack-modal init runs publish no TicketId; the no-change path
    // must stay a plain no-op there — no lifecycle call, still a success result.
    [Fact]
    public async Task InitCommit_NoTicket_DoesNotFinalize()
    {
        var context = CreateContext(NewPipelineWithSandbox());
        SetupCommitReportsNothingToCommit();

        var result = await _sut.ExecuteAsync(context, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _ticketProviderMock.Verify(t => t.FinalizeAsync(
            It.IsAny<TicketId>(), It.IsAny<string>(), It.IsAny<string?>(),
            It.IsAny<CancellationToken>()), Times.Never);
        _ticketFactoryMock.Verify(f => f.Create(It.IsAny<TrackerConnection>()), Times.Never);
    }

    // p0322c: WriteRunResult seeds .codeably/runs/ into EVERY repo's sandbox, so
    // the tree is never clean — the ghost PR #8780 committed+pushed+PR'd a diff
    // whose only content was the run-record. A record-only stage must route to
    // SkippedNoChanges (no commit, no push, no PR) and — p0321 — still finalize
    // the ticket to done_status.
    [Fact]
    public async Task InitCommit_RunRecordOnlyDiff_SkipsPr_AndStillFinalizesTicket()
    {
        var pipeline = NewPipelineWithSandbox();
        pipeline.Set(ContextKeys.TicketId, new TicketId("42"));
        var context = CreateContext(pipeline, "closed");
        SetupStagedNameOnlyDiff(
            ".codeably/runs/run-1-init/plan.md\n.codeably/runs/run-1-init/result.md\n");

        var result = await _sut.ExecuteAsync(context, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        _sandboxMock.Verify(s => s.RunStepAsync(
            It.Is<Step>(st => st.Command == "git" && st.Args!.Contains("commit")),
            It.IsAny<IProgress<StepEvent>?>(), It.IsAny<CancellationToken>()), Times.Never);
        _sandboxMock.Verify(s => s.RunStepAsync(
            It.Is<Step>(st => st.Command == "git" && st.Args!.Contains("push")),
            It.IsAny<IProgress<StepEvent>?>(), It.IsAny<CancellationToken>()), Times.Never);
        _sourceProviderMock.Verify(s => s.CreatePullRequestAsync(
            It.IsAny<Repository>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>(), It.IsAny<PullRequestTicket?>()), Times.Never);
        _ticketProviderMock.Verify(t => t.FinalizeAsync(
            It.Is<TicketId>(id => id.Value == "42"),
            It.Is<string>(s => s.Contains("No changes")),
            "closed",
            It.IsAny<CancellationToken>()), Times.Once);
    }

    // p0322c: a mixed diff — run-record plus real bootstrap output — proceeds
    // exactly as before, run-record included in the PR.
    [Fact]
    public async Task InitCommit_RecordPlusContextYamlDiff_OpensPr()
    {
        var context = CreateContext(NewPipelineWithSandbox());
        SetupStagedNameOnlyDiff(
            ".codeably/runs/run-1-init/result.md\n.codeably/context.yaml\n.codeably/principles.md\n");

        var result = await _sut.ExecuteAsync(context, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Message.Should().Contain("pull/7");
        _sandboxMock.Verify(s => s.RunStepAsync(
            It.Is<Step>(st => st.Command == "git" && st.Args!.Contains("commit")),
            It.IsAny<IProgress<StepEvent>?>(), It.IsAny<CancellationToken>()), Times.Once);
        _sourceProviderMock.Verify(s => s.CreatePullRequestAsync(
            It.IsAny<Repository>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>(), It.IsAny<PullRequestTicket?>()), Times.Once);
    }

    // p0322c: a genuinely clean tree (nothing staged at all — git's canonical
    // "nothing to commit" on STDOUT) still routes to SkippedNoChanges.
    [Fact]
    public async Task Commit_CleanTree_StillSkippedNoChanges()
    {
        var context = CreateContext(NewPipelineWithSandbox());
        _sandboxMock.Setup(s => s.RunStepAsync(
                It.Is<Step>(st => st.Command == "git" && st.Args != null && st.Args.Contains("commit")),
                It.IsAny<IProgress<StepEvent>?>(), It.IsAny<CancellationToken>()))
            .Returns<Step, IProgress<StepEvent>?, CancellationToken>((step, _, _) =>
                Task.FromResult(new StepResult(
                    StepResult.CurrentSchemaVersion, step.StepId, 1, false, 0.1,
                    ErrorMessage: null,
                    OutputContent: "On branch agentsmith/init\nnothing to commit, working tree clean\n")));

        var result = await _sut.ExecuteAsync(context, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Message.Should().Contain("No changes");
        _sandboxMock.Verify(s => s.RunStepAsync(
            It.Is<Step>(st => st.Command == "git" && st.Args!.Contains("push")),
            It.IsAny<IProgress<StepEvent>?>(), It.IsAny<CancellationToken>()), Times.Never);
        _sourceProviderMock.Verify(s => s.CreatePullRequestAsync(
            It.IsAny<Repository>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>(), It.IsAny<PullRequestTicket?>()), Times.Never);
    }

    // p0322c: a real commit failure (hook, perms, config) is a Failed outcome —
    // never SkippedNoChanges — and the ticket is left to the error lifecycle.
    [Fact]
    public async Task InitCommit_RealCommitFailure_ReportsFailed_NotSkippedNoChanges()
    {
        var pipeline = NewPipelineWithSandbox();
        pipeline.Set(ContextKeys.TicketId, new TicketId("42"));
        var context = CreateContext(pipeline, "closed");
        SetupStagedNameOnlyDiff(".codeably/context.yaml\n");
        _sandboxMock.Setup(s => s.RunStepAsync(
                It.Is<Step>(st => st.Command == "git" && st.Args != null && st.Args.Contains("commit")),
                It.IsAny<IProgress<StepEvent>?>(), It.IsAny<CancellationToken>()))
            .Returns<Step, IProgress<StepEvent>?, CancellationToken>((step, _, _) =>
                Task.FromResult(new StepResult(
                    StepResult.CurrentSchemaVersion, step.StepId, 1, false, 0.1,
                    "pre-commit hook failed: lint errors")));

        var result = await _sut.ExecuteAsync(context, CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        pipeline.TryGet<IReadOnlyList<OpenedPullRequest>>(
            ContextKeys.OpenedPullRequests, out var opened).Should().BeTrue();
        opened![0].Status.Should().Be(OpenStatus.Failed);
        opened[0].Reason.Should().Contain("pre-commit hook failed");
        _sourceProviderMock.Verify(s => s.CreatePullRequestAsync(
            It.IsAny<Repository>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>(), It.IsAny<PullRequestTicket?>()), Times.Never);
        _ticketProviderMock.Verify(t => t.FinalizeAsync(
            It.IsAny<TicketId>(), It.IsAny<string>(), It.IsAny<string?>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    // Routes `git diff --cached --name-only` to the given staged path list so the
    // p0322c run-record-only gate sees a deterministic stage.
    private void SetupStagedNameOnlyDiff(string namesOutput)
    {
        _sandboxMock.Setup(s => s.RunStepAsync(
                It.Is<Step>(st => st.Command == "git" && st.Args != null && st.Args.Contains("--name-only")),
                It.IsAny<IProgress<StepEvent>?>(), It.IsAny<CancellationToken>()))
            .Returns<Step, IProgress<StepEvent>?, CancellationToken>((step, _, _) =>
                Task.FromResult(new StepResult(
                    StepResult.CurrentSchemaVersion, step.StepId, 0, false, 0.1, null, namesOutput)));
    }

    // Routes `git commit` to the "nothing to commit" outcome so the handler takes
    // the SkippedNoChanges branch; every other git step keeps the exit-0 default.
    private void SetupCommitReportsNothingToCommit()
    {
        _sandboxMock.Setup(s => s.RunStepAsync(
                It.Is<Step>(st => st.Command == "git" && st.Args != null && st.Args.Contains("commit")),
                It.IsAny<IProgress<StepEvent>?>(), It.IsAny<CancellationToken>()))
            .Returns<Step, IProgress<StepEvent>?, CancellationToken>((step, _, _) =>
                Task.FromResult(new StepResult(
                    StepResult.CurrentSchemaVersion, step.StepId, 1, false, 0.1,
                    "nothing to commit, working tree clean")));
    }

    private InitCommitContext CreateContext(PipelineContext pipeline, string? doneStatus = null)
    {
        var repo = new Repository(new BranchName("agentsmith/init"), "https://github.com/test/repo");
        return new InitCommitContext(repo, new[] { new RepoConnection() }, new TrackerConnection(), pipeline, doneStatus);
    }

    private PipelineContext NewPipelineWithSandbox()
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.Sandbox, _sandboxMock.Object);
        pipeline.Set<IReadOnlyDictionary<string, ISandbox>>(
            ContextKeys.Sandboxes,
            new Dictionary<string, ISandbox>(StringComparer.Ordinal) { [string.Empty] = _sandboxMock.Object });
        return pipeline;
    }
}
