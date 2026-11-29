using System.Text.RegularExpressions;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Domain.Models;

namespace AgentSmith.Server.Services.Admin.Read;

/// <summary>
/// 2026-11-29-c7c2d: whether a URL is a pull request of one configured repository — the repository's scheme, host and
/// port, its path, then the shape its provider builds (GitHub /pull/N, GitLab /-/merge_requests/N, Azure Repos
/// /pullrequest/N) and nothing after it. Compared as written, escaped and without dot segments, so the URL that is
/// checked is the URL the host is asked about. The live read asks before it calls the host, so the installation's
/// credentials reach only that repository.
/// </summary>
public sealed partial class PullRequestOfRepository
{
    public bool Matches(RepoConnection repo, string pullRequestUrl)
    {
        ArgumentNullException.ThrowIfNull(repo);
        if (!Uri.TryCreate(repo.Url, UriKind.Absolute, out var home)
            || !Uri.TryCreate(pullRequestUrl?.Trim(), UriKind.Absolute, out var pr)) return false;
        if (pr.UserInfo.Length > 0 || pr.Query.Length > 0 || pr.Fragment.Length > 0) return false;
        if (!SameOrigin(home, pr) || !AsWritten(pullRequestUrl!.Trim())) return false;
        var repoPath = RepoKey.WithoutGitSuffix(home.AbsolutePath).TrimEnd('/').ToLowerInvariant();
        var prPath = pr.AbsolutePath.TrimEnd('/').ToLowerInvariant();
        return prPath.StartsWith(repoPath + "/", StringComparison.Ordinal) && Shape(repo.Type).IsMatch(prPath[repoPath.Length..]);
    }

    private static bool SameOrigin(Uri repo, Uri pr) =>
        string.Equals(repo.Scheme, pr.Scheme, StringComparison.OrdinalIgnoreCase)
        && string.Equals(repo.Host, pr.Host, StringComparison.OrdinalIgnoreCase) && repo.Port == pr.Port;

    // A URL whose dot segments or backslashes the parser rewrote is not the URL a provider would read its number from.
    private static bool AsWritten(string written) =>
        !written.Contains('\\') && !written.Contains("/./", StringComparison.Ordinal) && !written.Contains("/../", StringComparison.Ordinal)
        && !written.EndsWith("/..", StringComparison.Ordinal) && !written.EndsWith("/.", StringComparison.Ordinal);

    private static Regex Shape(RepoType type) => type switch
    {
        RepoType.GitHub => GitHub(),
        RepoType.GitLab => GitLab(),
        RepoType.AzureDevOps => Azure(),
        _ => Nothing(),
    };

    [GeneratedRegex(@"^/pull/\d+$")]
    private static partial Regex GitHub();

    [GeneratedRegex(@"^/(?:-/)?merge_requests/\d+$")]
    private static partial Regex GitLab();

    [GeneratedRegex(@"^/pullrequest/\d+$")]
    private static partial Regex Azure();

    [GeneratedRegex(@"^(?!)$")]
    private static partial Regex Nothing();
}
