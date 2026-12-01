using AgentSmith.Application.Services;
using AgentSmith.Application.Services.Builders;
using AgentSmith.Application.Services.Pocs.Commit;
using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Services.Sandbox;
using AgentSmith.Sandbox.Wire;
using AgentSmith.Tests.Integration;
using AgentSmith.Tests.Sandbox;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Commit;

/// <summary>
/// 2026-11-23-933dc: a shared source repo for PoC commits — a real bare origin on 'main' seeded with a root README and
/// another person's PoC folder — and a <see cref="PocFolderWrite"/> whose sandboxes are real in-process ones, each
/// optionally wrapped (to push a concurrent commit or refuse a push). Null without git.
/// </summary>
internal sealed class PocGitRig : IAsyncDisposable
{
    // 2026-12-01-9351a: this PoC has the new shape (no person); the other one the shape PoCs created before keep.
    internal const string Folder = "pocs/7-todo";
    internal const string OtherFolder = "pocs/poc-bob/shop";
    internal const string Branch = "poc/main/7-todo";
    internal const string Pipeline = ".github/workflows/poc-build.yml";
    private readonly string _root = Path.Combine(Path.GetTempPath(), "as-933dc-git-" + Guid.NewGuid().ToString("N"));

    internal string Origin => Path.Combine(_root, "origin.git");

    internal List<string> Sandboxes { get; } = [];

    internal Func<ISandbox, ISandbox>? Wrap { get; set; }

    internal RepoConnection Repo => new() { Name = "poc-src", Type = RepoType.GitHub, Url = Origin, DefaultBranch = "main" };

    internal static async Task<PocGitRig?> CreateAsync()
    {
        if (!SandboxToolAvailability.IsAvailable("git")) return null;
        var rig = new PocGitRig();
        var seed = Path.Combine(rig._root, "seed");
        Directory.CreateDirectory(Path.Combine(seed, OtherFolder));
        await File.WriteAllTextAsync(Path.Combine(seed, "README.md"), "root\n");
        await File.WriteAllTextAsync(Path.Combine(seed, OtherFolder, "app.py"), "print('bob')\n");
        Directory.CreateDirectory(Path.Combine(seed, ".github", "workflows"));
        await File.WriteAllTextAsync(Path.Combine(seed, Pipeline), "# pipeline v1\n");
        await rig.GitAsync(seed, "init", "-q", "-b", "main");
        await rig.CommitAllAsync(seed, "seed");
        await rig.GitAsync(rig._root, "clone", "-q", "--bare", seed, rig.Origin);
        return rig;
    }

    internal PocFolderWrite Writer()
    {
        var files = new SandboxFileReaderFactory();
        var git = new PocGit(TestGitCredentials.Resolver);
        var operations = SeriesDoubles.Git(files);
        return new PocFolderWrite(Sandbox(), new PocSparseCheckout(git, TestGitCredentials.Resolver),
            new PocFolderReplace(git, new ReferenceSetMaterialiser(Mock.Of<IReferenceSetReader>(), files, new SandboxBinaryFileWriter())),
            new PocPipelineRefresh(git), Push(git, operations), operations);
    }

    /// <summary>2026-12-01-d644a: the GitOps checkout over the same origin and sandboxes.</summary>
    internal AgentSmith.Application.Services.Pocs.GitOps.PocGitOpsCheckout GitOps(IGitTokenResolver? credentials = null)
    {
        var tokens = credentials ?? TestGitCredentials.Resolver; // 2026-12-01-d644b: a resolver per auth name proves which token went
        var files = new SandboxFileReaderFactory();
        var git = new PocGit(tokens);
        var operations = new SandboxGitOperations(TestPushers.Plain(), tokens, NullLogger<SandboxGitOperations>.Instance, files,
            new SandboxGitIdentity(NullLogger<SandboxGitIdentity>.Instance));
        return new(Sandbox(), new PocSparseCheckout(git, tokens), git, files, Push(git, operations, tokens), operations);
    }

    /// <summary>2026-12-01-bfd2a: a project's own repo — a second bare origin on 'main' holding main.cs, served for
    /// partial clones — that a transfer copies into.</summary>
    internal async Task<RepoConnection> ProductAsync()
    {
        var seed = Path.Combine(_root, "product-seed");
        Directory.CreateDirectory(seed);
        await File.WriteAllTextAsync(Path.Combine(seed, "main.cs"), "class Product {}\n");
        await GitAsync(seed, "init", "-q", "-b", "main");
        await CommitAllAsync(seed, "product");
        await GitAsync(_root, "clone", "-q", "--bare", seed, Product);
        await GitAsync(_root, "--git-dir", Product, "config", "uploadpack.allowFilter", "true");
        return new RepoConnection { Name = "product", Type = RepoType.GitHub, Url = Product, DefaultBranch = "main" };
    }

    internal string Product => Path.Combine(_root, "product.git");

    internal Task<string> ProductGitAsync(params string[] args) => GitAsync(_root, ["--git-dir", Product, .. args]);

    /// <summary>2026-12-01-bfd2a: the transfer copy over the rig's sandboxes.</summary>
    internal AgentSmith.Application.Services.Pocs.Transfer.PocTransferCopy TransferCopy()
    {
        var files = new SandboxFileReaderFactory();
        var git = new PocGit(TestGitCredentials.Resolver);
        var operations = SeriesDoubles.Git(files);
        return new(Sandbox(), new PocSparseCheckout(git, TestGitCredentials.Resolver), git, Push(git, operations), operations,
            new AgentSmith.Application.Services.Pocs.Transfer.PocTransferFiles(git, files, NullLogger<AgentSmith.Application.Services.Pocs.Transfer.PocTransferFiles>.Instance));
    }

    private static PocFolderPush Push(PocGit git, SandboxGitOperations operations, IGitTokenResolver? tokens = null) =>
        new(operations, AgentSmith.Tests.TestSupport.TestPushers.Plain(), git, tokens ?? TestGitCredentials.Resolver);

    // Each sandbox a fresh directory under the rig, optionally wrapped.
    private PocGitSandbox Sandbox()
    {
        var factory = new Mock<ISandboxFactory>();
        factory.Setup(f => f.CreateAsync(It.IsAny<SandboxSpec>(), It.IsAny<CancellationToken>())).ReturnsAsync(() =>
        {
            var dir = Path.Combine(_root, "sandbox-" + Sandboxes.Count);
            Directory.CreateDirectory(dir);
            Sandboxes.Add(dir);
            ISandbox sandbox = new InProcessSandbox("poc", dir, ownsWorkDir: false, InProcessStepEnvironment.Inherit, NullLogger.Instance);
            return Wrap?.Invoke(sandbox) ?? sandbox;
        });
        return new PocGitSandbox(factory.Object,
            new SandboxSpecBuilder(new StubSandboxResourceResolver(), Mock.Of<IAgentImageResolver>(r => r.Resolve(It.IsAny<ResolvedProject>()) == "agent:test")),
            Mock.Of<IRunContextAccessor>(r => r.CurrentRunId == "run-1"));
    }

    /// <summary>2026-12-01-d644a: files written (null: deleted) on main and pushed from a clone of its own.</summary>
    internal async Task PushMainAsync(IReadOnlyDictionary<string, string?> files, string message)
    {
        var clone = Path.Combine(_root, "main-" + Guid.NewGuid().ToString("N")[..8]);
        await GitAsync(_root, "clone", "-q", Origin, clone);
        foreach (var (path, text) in files)
        {
            var full = Path.Combine(clone, path);
            if (text is null) { File.Delete(full); continue; }
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            await File.WriteAllTextAsync(full, text);
        }
        await CommitAllAsync(clone, message);
        await GitAsync(clone, "push", "-q", "origin", "main");
    }

    /// <summary>A commit to <see cref="OtherFolder"/> pushed to the origin from a clone of its own.</summary>
    internal async Task PushOtherFolderAsync(string text)
    {
        var clone = Path.Combine(_root, "other-" + Guid.NewGuid().ToString("N")[..8]);
        await GitAsync(_root, "clone", "-q", Origin, clone);
        await File.WriteAllTextAsync(Path.Combine(clone, OtherFolder, "app.py"), text);
        await CommitAllAsync(clone, "bob's change");
        await GitAsync(clone, "push", "-q", "origin", "main");
    }

    /// <summary>2026-12-01-ebf3a: where the PoC 'todo' of poc-ann on target main commits, the pipeline file carried along.</summary>
    internal static PocSourceSpot Spot => new(Folder, Branch, Pipeline);

    /// <summary>2026-12-01-ebf3a: a commit to the pipeline file on main, as a later Install makes it.</summary>
    internal async Task PushPipelineAsync(string text)
    {
        var clone = Path.Combine(_root, "install-" + Guid.NewGuid().ToString("N")[..8]);
        await GitAsync(_root, "clone", "-q", Origin, clone);
        await File.WriteAllTextAsync(Path.Combine(clone, Pipeline), text);
        await CommitAllAsync(clone, "install");
        await GitAsync(clone, "push", "-q", "origin", "main");
    }

    /// <summary>2026-12-01-ebf3a: someone else's commit onto a PoC branch, pushed from a clone of its own.</summary>
    internal async Task PushToBranchAsync(string branch, string file, string text)
    {
        var clone = Path.Combine(_root, "branch-" + Guid.NewGuid().ToString("N")[..8]);
        await GitAsync(_root, "clone", "-q", "--branch", branch, Origin, clone);
        await File.WriteAllTextAsync(Path.Combine(clone, file), text);
        await CommitAllAsync(clone, "someone else's change");
        await GitAsync(clone, "push", "-q", "origin", branch);
    }

    internal Task<string> OriginAsync(params string[] args) => GitAsync(_root, ["--git-dir", Origin, .. args]);

    internal async Task CommitAllAsync(string dir, string message)
    {
        await GitAsync(dir, "-c", "user.email=t@example.test", "-c", "user.name=t", "add", "-A");
        await GitAsync(dir, "-c", "user.email=t@example.test", "-c", "user.name=t", "commit", "-q", "-m", message);
    }

    internal async Task<string> GitAsync(string dir, params string[] args)
    {
        await using var sandbox = new InProcessSandbox("git", _root, ownsWorkDir: false, InProcessStepEnvironment.Inherit, NullLogger.Instance);
        var result = await sandbox.RunStepAsync(new Step(Step.CurrentSchemaVersion, Guid.NewGuid(), StepKind.Run,
            Command: "git", Args: ["-C", dir, .. args], TimeoutSeconds: 60), null, CancellationToken.None);
        result.ExitCode.Should().Be(0, $"git {string.Join(' ', args)}: {result.ErrorMessage}");
        return (result.OutputContent ?? string.Empty).Trim();
    }

    public ValueTask DisposeAsync()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return ValueTask.CompletedTask;
    }
}
