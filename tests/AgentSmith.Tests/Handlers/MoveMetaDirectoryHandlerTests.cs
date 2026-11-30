using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Domain.Models;
using AgentSmith.Infrastructure.Services.Sandbox;
using AgentSmith.Sandbox.Wire;
using AgentSmith.Tests.Architecture;
using AgentSmith.Tests.Integration;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Handlers;

/// <summary>
/// 2026-11-30-de1eb: real git. Re-running init moves the retired methodology directory as its own commit of pure
/// renames, rewrites the attribute and ignore lines that name it and keeps every other line; a repository carrying
/// both directories fails the run with nothing written; one already on the current directory is left alone.
/// </summary>
[Trait("TestProcess", "serial")]
[Collection(ExternalProcessCollection.Name)]
public sealed class MoveMetaDirectoryHandlerTests : IAsyncLifetime
{
    private const string Repo = "shop-api";
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "as-de1eb-" + Guid.NewGuid().ToString("N"));
    private InProcessSandbox _sandbox = null!;

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_dir);
        _sandbox = new InProcessSandbox("test", _dir, ownsWorkDir: true, InProcessStepEnvironment.Inherit, NullLogger.Instance);
        if (SandboxToolAvailability.IsAvailable("git")) await GitAsync("init", "-q", "-b", "main");
    }

    public async Task DisposeAsync() => await _sandbox.DisposeAsync();

    [Fact]
    public async Task OnlyRetired_MovesWithGitMvAndCommits()
    {
        if (!SandboxToolAvailability.IsAvailable("git")) return;
        await CommitAsync(new()
        {
            [".agentsmith/contexts/api/context.yaml"] = "meta:\n  workdir: .\n",
            [".agentsmith/contexts/web/principles.md"] = "# rules\n",
            ["src/app.cs"] = "class A {}\n",
        });
        Write(".codeably/reference/set-1/site.css", "h1 {}"); // an untracked set the checkout already wrote

        var result = await RunAsync();

        result.IsSuccess.Should().BeTrue(result.Message);
        (await GitAsync("log", "-1", "--format=%s")).Trim().Should().Be("chore: move .agentsmith/ to .codeably/");
        (await GitAsync("show", "--name-status", "--format=", "HEAD")).Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Should().HaveCount(2).And.OnlyContain(line => line.StartsWith('R'), "the move is pure renames");
        (await GitAsync("ls-files", "--", ".agentsmith")).Should().BeEmpty();
        (await GitAsync("ls-files", "--", ".codeably")).Should().Contain(".codeably/contexts/api/context.yaml")
            .And.Contain(".codeably/contexts/web/principles.md");
        File.Exists(Path.Combine(_dir, ".codeably", "reference", "set-1", "site.css")).Should().BeTrue(
            "an untracked directory already under the new name is joined, never nested");
    }

    [Fact]
    public async Task Both_FailsNamingTheRepo()
    {
        if (!SandboxToolAvailability.IsAvailable("git")) return;
        await CommitAsync(new() { [".agentsmith/contexts/api/context.yaml"] = "a", [".codeably/contexts/api/context.yaml"] = "b" });
        var head = await GitAsync("rev-parse", "HEAD");

        var result = await RunAsync();

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Be("shop-api carries both .agentsmith/ and .codeably/ — keep one, delete the other, then re-run init.");
        (await GitAsync("rev-parse", "HEAD")).Should().Be(head, "nothing is written");
        (await GitAsync("status", "--porcelain")).Should().BeEmpty();
    }

    [Fact]
    public async Task AttributesAndIgnoreLines_Rewritten_OthersKept()
    {
        if (!SandboxToolAvailability.IsAvailable("git")) return;
        await CommitAsync(new()
        {
            [".agentsmith/contexts/default/done.md"] = "- x\n",
            [".gitattributes"] = ".agentsmith/contexts/*/done.md merge=union\n*.png binary\n",
            [".gitignore"] = "bin/\n.agentsmith/runs/\n",
        });

        await RunAsync();

        File.ReadAllText(Path.Combine(_dir, ".gitattributes")).Should().Be(".codeably/contexts/*/done.md merge=union\n*.png binary\n");
        File.ReadAllText(Path.Combine(_dir, ".gitignore")).Should().Be("bin/\n.codeably/runs/\n");
        (await GitAsync("status", "--porcelain")).Should().BeEmpty("the rewritten lines are part of the move commit");
    }

    [Fact]
    public async Task CurrentOnly_DoesNothing()
    {
        if (!SandboxToolAvailability.IsAvailable("git")) return;
        await CommitAsync(new() { [".codeably/contexts/api/context.yaml"] = "a" });
        var head = await GitAsync("rev-parse", "HEAD");

        var result = await RunAsync();

        result.IsSuccess.Should().BeTrue();
        result.Message.Should().Contain("nothing to move");
        (await GitAsync("rev-parse", "HEAD")).Should().Be(head);
    }

    private Task<CommandResult> RunAsync()
    {
        var pipeline = new PipelineContext();
        pipeline.Set<IReadOnlyList<RepoConnection>>(ContextKeys.Repos, [new RepoConnection { Name = Repo, Url = "https://x/y.git" }]);
        pipeline.Set<IReadOnlyDictionary<string, ISandbox>>(ContextKeys.Sandboxes, new Dictionary<string, ISandbox> { [Repo] = _sandbox });
        pipeline.Set<IReadOnlyDictionary<string, string>>(ContextKeys.SandboxRepos, new Dictionary<string, string> { [Repo] = Repo });
        return new MoveMetaDirectoryHandler(
                new MetaDirectoryMove(new SandboxGitIdentity(NullLogger<SandboxGitIdentity>.Instance)),
                new SandboxTargets(), NullLogger<MoveMetaDirectoryHandler>.Instance)
            .ExecuteAsync(new MoveMetaDirectoryContext(pipeline), CancellationToken.None);
    }

    private async Task CommitAsync(Dictionary<string, string> files)
    {
        foreach (var (path, content) in files) Write(path, content);
        await GitAsync("add", "-A");
        await GitAsync("-c", "user.name=t", "-c", "user.email=t@example.com", "commit", "-q", "-m", "seed");
    }

    private void Write(string path, string content)
    {
        var full = Path.Combine(_dir, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, content);
    }

    private async Task<string> GitAsync(params string[] args)
    {
        var result = await _sandbox.RunStepAsync(new Step(Step.CurrentSchemaVersion, Guid.NewGuid(), StepKind.Run,
            Command: "git", Args: args, TimeoutSeconds: 30), null, CancellationToken.None);
        result.ExitCode.Should().Be(0, result.ErrorMessage);
        return result.OutputContent ?? string.Empty;
    }
}
