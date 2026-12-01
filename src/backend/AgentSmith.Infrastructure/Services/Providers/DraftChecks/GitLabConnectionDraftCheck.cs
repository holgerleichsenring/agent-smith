using System.Runtime.CompilerServices;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Infrastructure.Services.Providers.DraftChecks;

/// <summary>
/// 2026-10-02-5f89b: a GitLab connection draft — who the token is (/api/v4/user), the group, then
/// one page of the projects discovery would list (same subgroup and sharing filters). 2026-12-01-d644a: a 403 on /user
/// is a token without API scope, said as such (<see cref="NoApiScope"/>), not as a refused token.
/// </summary>
public sealed class GitLabConnectionDraftCheck(IDraftCheckHttp http) : IConnectionDraftCheck
{
    public RepoType Type => RepoType.GitLab;

    public async IAsyncEnumerable<DraftCheckStep> RunAsync(
        ResolvedConnection connection, string token, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var api = $"{(string.IsNullOrWhiteSpace(connection.Host) ? "https://gitlab.com" : connection.Host.TrimEnd('/'))}/api/v4";
        var auth = DraftCheckAuth.GitLab(token);
        var me = await http.GetAsync($"{api}/user", auth, cancellationToken);
        yield return me.HostStep();
        if (me.Status == 403)
        {
            yield return DraftCheckStep.Fail(DraftCheckStep.Identity, NoApiScope);
            yield break;
        }
        yield return me.IdentityStep(j => j.Text("username"));

        if (string.IsNullOrWhiteSpace(connection.Group))
        {
            yield return DraftCheckStep.Fail(DraftCheckStep.Scope, "The connection names no group.");
            yield break;
        }
        var group = $"{api}/groups/{Uri.EscapeDataString(connection.Group)}";
        yield return (await http.GetAsync(group, auth, cancellationToken)).ScopeStep($"Group '{connection.Group}'");

        var projects = await http.GetAsync(
            $"{group}/projects?include_subgroups=true&with_shared=false&per_page={DraftCheckJson.PageSize}",
            auth, cancellationToken);
        yield return projects.CountStep(DraftCheckStep.Repos, "repositories visible", j => j.Page());
    }

    /// <summary>2026-12-01-d644a: GitLab answers 403 (not 401) on /user for a valid token without an API scope.</summary>
    internal const string NoApiScope = "HTTP 403: GitLab accepted the token but it lacks the api/read_api scope, so this "
        + "connection cannot list the group's repositories. A token that only serves a PoC target's GitOps repo needs no API "
        + "scope — read_repository to read the template, write_repository to push — and the target's Check template proves it.";
}
