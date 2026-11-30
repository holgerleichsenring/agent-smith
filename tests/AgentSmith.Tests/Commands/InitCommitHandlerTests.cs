using AgentSmith.Application.Models;
using AgentSmith.Application.Services;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Lifecycle;
using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Domain.Entities;
using AgentSmith.Domain.Models;
using AgentSmith.Sandbox.Wire;
using AgentSmith.Tests.TestHelpers;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Commands;

/// <summary>
/// 2026-11-30-de1eb: init's move is a commit of its own made before the rounds, so a re-init whose rounds change
/// nothing still has a branch ahead of its base. That branch is pushed and its pull request opened, saying the move.
/// </summary>
public sealed class InitCommitHandlerTests
{
    private readonly Mock<ISourceProvider> _host = new();
    private readonly List<IReadOnlyList<string>> _gitCalls = [];

    [Fact]
    public async Task AheadOfBase_NothingElseStaged_OpensPr()
    {
        string? body = null;
        _host.Setup(s => s.CreatePullRequestAsync(It.IsAny<Repository>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<CancellationToken>(), It.IsAny<PullRequestTicket?>(), It.IsAny<bool>(), It.IsAny<BranchName?>()))
            .Callback<Repository, string, string, CancellationToken, PullRequestTicket?, bool, BranchName?>(
                (_, _, b, _, _, _, _) => body = b)
            .ReturnsAsync("https://github.com/test/repo/pull/9");

        var result = await Handler().ExecuteAsync(Context(Sandbox(ahead: "chore: move .agentsmith/ to .codeably/\n")), CancellationToken.None);

        result.IsSuccess.Should().BeTrue(result.Message);
        result.Message.Should().Contain("pull/9");
        _gitCalls.Should().NotContain(args => args.Contains("commit"), "nothing was staged, so nothing is committed");
        body.Should().StartWith("`.agentsmith/` moved to `.codeably/` in its own commit");
    }

    [Fact]
    public async Task LevelWithBase_NothingStaged_OpensNothing()
    {
        var result = await Handler().ExecuteAsync(Context(Sandbox(ahead: "", commitClean: true)), CancellationToken.None);

        result.Message.Should().Contain("No changes");
        _host.Verify(s => s.CreatePullRequestAsync(It.IsAny<Repository>(), It.IsAny<string>(), It.IsAny<string>(),
            It.IsAny<CancellationToken>(), It.IsAny<PullRequestTicket?>(), It.IsAny<bool>(), It.IsAny<BranchName?>()), Times.Never);
    }

    [Fact]
    public async Task UnreadableBase_HeadIsTheMove_StillOpensPr()
    {
        _host.Setup(s => s.CreatePullRequestAsync(It.IsAny<Repository>(), It.IsAny<string>(), It.IsAny<string>(),
                It.IsAny<CancellationToken>(), It.IsAny<PullRequestTicket?>(), It.IsAny<bool>(), It.IsAny<BranchName?>()))
            .ReturnsAsync("https://github.com/test/repo/pull/10");

        var result = await Handler().ExecuteAsync(
            Context(Sandbox(ahead: "chore: move .agentsmith/ to .codeably/\n", baseUnreadable: true)), CancellationToken.None);

        result.Message.Should().Contain("pull/10", "a base git cannot resolve must not hide the move commit");
    }

    private ISandbox Sandbox(string ahead, bool commitClean = false, bool baseUnreadable = false)
    {
        var sandbox = new Mock<ISandbox>();
        sandbox.Setup(s => s.RunStepAsync(It.IsAny<Step>(), It.IsAny<IProgress<StepEvent>?>(), It.IsAny<CancellationToken>()))
            .Returns<Step, IProgress<StepEvent>?, CancellationToken>((step, _, _) =>
            {
                var args = step.Args ?? [];
                _gitCalls.Add(args);
                var (exit, output) = args switch
                {
                    _ when args.Contains("log") && baseUnreadable && args.Any(a => a.Contains("..")) => (128, string.Empty),
                    _ when args.Contains("log") => (0, ahead),
                    _ when args.Contains("commit") && commitClean => (1, "nothing to commit, working tree clean"),
                    _ => (0, string.Empty),
                };
                return Task.FromResult(new StepResult(StepResult.CurrentSchemaVersion, step.StepId, exit, false, 0.1, null, output));
            });
        return sandbox.Object;
    }

    private InitCommitHandler Handler()
    {
        var sources = new Mock<ISourceProviderFactory>();
        sources.Setup(f => f.Create(It.IsAny<RepoConnection>())).Returns(_host.Object);
        var git = new SandboxGitOperations(TestSupport.TestPushers.Plain(), TestSupport.TestGitCredentials.Resolver,
            NullLogger<SandboxGitOperations>.Instance, new StubSandboxFileReaderFactory(),
            new SandboxGitIdentity(NullLogger<SandboxGitIdentity>.Instance));
        return new InitCommitHandler(sources.Object, new Mock<ITicketProviderFactory>().Object,
            new InitBranchCommit(git, NullLogger<InitBranchCommit>.Instance), new TicketLifecycle(), new SandboxTargets(),
            NullLogger<InitCommitHandler>.Instance);
    }

    private static InitCommitContext Context(ISandbox sandbox)
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.Sandbox, sandbox);
        pipeline.Set<IReadOnlyDictionary<string, ISandbox>>(ContextKeys.Sandboxes,
            new Dictionary<string, ISandbox>(StringComparer.Ordinal) { ["repo"] = sandbox });
        return new InitCommitContext(new Repository(new BranchName("agentsmith/init"), "https://github.com/test/repo"),
            [new RepoConnection { Name = "repo" }], new TrackerConnection(), pipeline, null);
    }
}
