using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>2026-11-23-c81eb: a default branch held in memory. 2026-12-01-d644a: behind <see cref="IPocGitOpsCheckout"/> — every
/// open is a session over these files, listing, reading and committing with deletions as a sparse clone and a push would;
/// changes that leave the files as they are commit nothing; <see cref="FailWrites"/> refuses every push as git does.</summary>
internal sealed class FakeGitOpsBranch(Dictionary<string, string>? files = null, List<IReadOnlyList<RepoFile>>? writes = null) : IPocGitOpsCheckout
{
    public Dictionary<string, string> Files { get; } = files ?? new(StringComparer.Ordinal);

    public List<IReadOnlyList<RepoFile>> Writes { get; } = writes ?? [];

    public bool FailWrites { get; set; }

    public bool TruncateListings { get; set; }

    /// <summary>2026-12-01-ebf3a: the name of every repository a session was opened on, in order.</summary>
    public List<string> Repos { get; } = [];

    /// <summary>2026-12-01-d644a: the paths each open narrowed the clone to.</summary>
    public List<IReadOnlyList<string>> Opened { get; } = [];

    /// <summary>2026-12-01-d644a: the repo (and so the credential) each push went as.</summary>
    public List<RepoConnection> PushedAs { get; } = [];

    /// <summary>2026-12-01-d644b: what a dry-run push answers (null: it may push), and the repo each one went as.</summary>
    public string? RefusePush { get; set; }

    public List<RepoConnection> DryRunAs { get; } = [];

    public IPocGitOpsTree Tree() => new Session(this);

    public Task<IPocGitOpsSession> OpenAsync(RepoConnection repo, PocTargetConfig target, IReadOnlyList<string> paths, CancellationToken ct)
    {
        Repos.Add(repo?.Name ?? string.Empty);
        Opened.Add(paths);
        return Task.FromResult<IPocGitOpsSession>(new Session(this));
    }

    private string? Commit(IReadOnlyList<RepoFile> files, RepoConnection pushTo)
    {
        var changes = files.Where(f => f.Delete ? Files.ContainsKey(f.Path) : Files.GetValueOrDefault(f.Path) != f.Content).ToList();
        if (changes.Count == 0) return null;
        if (FailWrites) throw new InvalidOperationException("git push failed (exit 1): the host refused the push");
        PushedAs.Add(pushTo);
        Writes.Add(files);
        foreach (var file in files)
            if (file.Delete) Files.Remove(file.Path);
            else Files[file.Path] = file.Content;
        return $"sha{Writes.Count}";
    }

    private sealed class Session(FakeGitOpsBranch branch) : IPocGitOpsSession
    {
        public string Branch => "main";

        public Task<RepoFileListing> ListFilesUnderAsync(string folder, int maxFiles, CancellationToken ct) =>
            Task.FromResult(RepoFileListing.Bounded(
                branch.Files.Keys.Where(k => k.StartsWith(folder + "/", StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToList(),
                maxFiles, branch.TruncateListings));

        public Task<string?> TryReadFileAsync(string path, CancellationToken ct) => Task.FromResult(branch.Files.GetValueOrDefault(path));

        public Task<string?> CommitAsync(IReadOnlyList<RepoFile> changes, string message, RepoConnection pushTo, int attempts, CancellationToken ct) =>
            Task.FromResult(branch.Commit(changes, pushTo));

        public Task<string?> PushRefusalAsync(RepoConnection pushTo, CancellationToken ct)
        {
            branch.DryRunAs.Add(pushTo);
            return Task.FromResult(branch.RefusePush);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
