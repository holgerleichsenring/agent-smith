using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Domain.Entities;
using AgentSmith.Domain.Models;

namespace AgentSmith.Tests.TestHelpers;

/// <summary>
/// p0196: ISourceProvider stub. CheckoutAsync returns a canned Repository;
/// TryReadFileAsync serves a synthetic .codeably/contexts/default/context.yaml
/// so SandboxLanguageResolver picks a known language; CreatePullRequestAsync
/// returns a fake URL. No real git, no network.
/// </summary>
/// <param name="retiredContexts">2026-11-30-de1eb: when set, the repository declares these contexts under the retired
/// methodology directory and none under the current one — a repository init has not moved yet.</param>
internal sealed class StubSourceProvider(string? contextYaml = null, IReadOnlyList<string>? retiredContexts = null) : ISourceProvider
{
    // "Local" so CheckoutSourceHandler short-circuits the git-clone path:
    // local repos trust the sandbox bind-mount and skip the in-sandbox clone.
    public string ProviderType => "Local";

    public Task<ConnectionProbeResult> ProbeAsync(CancellationToken cancellationToken) =>
        Task.FromResult(ConnectionProbeResult.Reachable(0));

    public Task<Repository> CheckoutAsync(BranchName? branch, CancellationToken cancellationToken) =>
        Task.FromResult(new Repository(
            branch ?? new BranchName("agent-smith/stub"), "git://stub"));

    // 2026-09-13-a284: the stub remembers the base it was asked to open against, so a
    // test can assert WHICH rung reached the provider instead of only that a PR was opened.
    public BranchName? LastTarget { get; private set; }

    /// <summary>2026-10-06-8565c: the body the last pull request was opened with.</summary>
    public string? LastDescription { get; private set; }

    public Task<string> CreatePullRequestAsync(
        Repository repository, string title, string description,
        CancellationToken cancellationToken, PullRequestTicket? linkedTicket = null, bool isDraft = false,
        BranchName? targetBranch = null)
    {
        LastTarget = targetBranch;
        LastDescription = description;
        return Task.FromResult($"https://stub.test/pulls/{linkedTicket?.Id.Value ?? "1"}");
    }

    public Task<string?> ReadPullRequestBaseAsync(string prUrl, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(null);

    public Task<bool> RetargetPullRequestAsync(
        string prUrl, BranchName target, CancellationToken cancellationToken) =>
        Task.FromResult(true);

    // p0390: no PR exists on the stub, so find-or-create always falls through to create.
    public Task<string?> FindOpenPullRequestAsync(
        Repository repository, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(null);

    // 2026-10-12-6bfaa: no branch beyond the default exists here, so a read falls to the default reads.
    public Task<bool> BranchExistsAsync(BranchName branch, CancellationToken cancellationToken) =>
        Task.FromResult(false);

    public Task<string?> TryReadFileAsync(string path, BranchName branch, CancellationToken cancellationToken) =>
        Task.FromResult<string?>(null);

    public Task<IReadOnlyList<string>> ListDirectoryAsync(
        string path, BranchName branch, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<string>>([]);

    public Task<RepoFileListing> ListFilesUnderAsync(
        string path, BranchName branch, int maxFiles, CancellationToken cancellationToken) =>
        Task.FromResult(RepoFileListing.Empty);

    public Task<BranchName> GetDefaultBranchAsync(CancellationToken cancellationToken) =>
        Task.FromResult(new BranchName("main"));

    public Task<string?> TryReadFileAsync(string path, CancellationToken cancellationToken)
    {
        // 2026-11-16-f3fba: the repository is bootstrapped as the host serves it, so the run's
        // config preflight reads a complete bootstrap before any sandbox exists.
        if (path.EndsWith("/principles.md", StringComparison.Ordinal))
            return Task.FromResult<string?>("# Principles\n");
        if (path.EndsWith("context.yaml", StringComparison.Ordinal) && contextYaml is not null)
            return Task.FromResult<string?>(contextYaml);
        if (path.EndsWith("context.yaml", StringComparison.Ordinal))
        {
            // prerequisites exercises the p0202/p0202a install wiring
            // end-to-end (context.yaml -> SandboxLanguageResolver -> discovery
            // -> EnsurePrerequisitesHandler -> sandbox run). The handler is
            // language-agnostic, so the csharp/npm pairing is irrelevant — the
            // point is to prove the durable value actually reaches the sandbox
            // (the p0202 no-op slipped through precisely because no harness
            // context.yaml carried an prerequisites).
            return Task.FromResult<string?>("""
                meta:
                  workdir: .
                  project: stub
                stack:
                  lang: csharp
                prerequisites: "npm ci"
                """);
        }
        return Task.FromResult<string?>(null);
    }

    public Task<IReadOnlyList<string>> ListDirectoryAsync(string path, CancellationToken cancellationToken)
    {
        if (retiredContexts is not null)
            return Task.FromResult(path switch
            {
                ".agentsmith/contexts" => retiredContexts,
                ".agentsmith" => (IReadOnlyList<string>)["contexts"],
                _ => [],
            });
        if (path == ".codeably/contexts")
            return Task.FromResult<IReadOnlyList<string>>(new[] { "default" });
        return Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());
    }

    public Task<bool> UpdatePullRequestBodyAsync(string prUrl, string newBody, CancellationToken cancellationToken) =>
        Task.FromResult(true);

    public Task<bool> MarkPullRequestReadyAsync(string prUrl, CancellationToken cancellationToken) =>
        Task.FromResult(true);

    // p0490: the stub has no PR server; nothing refuses, so completion always succeeds.
    public Task<PullRequestCompletion> CompletePullRequestAsync(
        string prUrl, BranchName sourceBranch, CancellationToken cancellationToken) =>
        Task.FromResult(PullRequestCompletion.Merged());

    public Task<PullRequestCompletion> MergePullRequestAsync(
        string prUrl, BranchName sourceBranch, AgentSmith.Contracts.Models.Configuration.BranchProtection protection, AgentSmith.Contracts.Providers.MergeStyle style,
        CancellationToken cancellationToken) =>
        Task.FromResult(PullRequestCompletion.Merged());

    // 2026-09-22-b6ad: the stub's remote accepts the write and names a commit, which is what a
    // caller recording the pointer needs. What was written is asserted through a double of its
    // own; this one only has to be a remote that works.
    public Task<BranchWriteResult> WriteFilesToBranchAsync(
        BranchName branch, IReadOnlyList<RepoFile> files, string message,
        CancellationToken cancellationToken, BranchName? startFrom = null) =>
        Task.FromResult(BranchWriteResult.Ok("stubsha0000000000000000000000000000000"));
}

internal sealed class StubSourceProviderFactory : ISourceProviderFactory
{
    /// <summary>2026-10-06-8565c: every provider handed out, so a test can read what it was asked.</summary>
    public List<StubSourceProvider> Created { get; } = [];

    /// <summary>2026-10-12-fbbdb: the context.yaml every provider serves instead of the synthetic
    /// default — null by default, so every run reads the context it always read.</summary>
    public string? ContextYaml { get; set; }

    /// <summary>2026-11-30-de1eb: the contexts every provider serves under the retired methodology directory instead
    /// of the current one — null by default.</summary>
    public IReadOnlyList<string>? RetiredContexts { get; set; }

    public ISourceProvider Create(RepoConnection config)
    {
        var provider = new StubSourceProvider(ContextYaml, RetiredContexts);
        Created.Add(provider);
        return provider;
    }
}
