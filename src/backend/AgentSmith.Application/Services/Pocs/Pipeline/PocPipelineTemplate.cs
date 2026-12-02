using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Naming;

namespace AgentSmith.Application.Services.Pocs.Pipeline;

/// <summary>
/// 2026-11-23-933dd: the build pipeline definition for the host of a target's source repo — GitHub, Azure DevOps or
/// GitLab; any other host runs no pipeline and answers a problem. Every definition starts with <see cref="Marker"/>, so
/// an install recognises its own file and refuses to overwrite one it did not write.
/// </summary>
public sealed class PocPipelineTemplate(GitHubPocWorkflow github, AzurePocPipeline azure, GitLabPocCi gitlab)
{
    public const string Marker = "# codeably: poc-build";

    /// <summary>2026-12-02-ab71a: the marker under either name; a file installed before the rename is still ours.</summary>
    public static RenamedMarker Markers { get; } = new(Marker, "# agent-smith: poc-build");

    public (PocPipelineFile? File, string? Problem) Render(RepoType host, PocPipelineValues values)
    {
        ArgumentNullException.ThrowIfNull(values);
        try
        {
            return host switch
            {
                RepoType.GitHub => (github.Render(values), null),
                RepoType.AzureDevOps => (azure.Render(values), null),
                RepoType.GitLab => (gitlab.Render(values), null),
                _ => (null, $"a {host} repository's host runs no pipeline, so it cannot build PoC images"),
            };
        }
        catch (ArgumentException refused)
        {
            return (null, refused.Message);
        }
    }

    /// <summary>2026-12-01-ebf3a: where the install writes the pipeline in the source repo of <paramref name="host"/> — the file
    /// every PoC branch carries; null for a host that runs none.</summary>
    public static string? PathOf(RepoType host, string root) => host switch
    {
        RepoType.GitHub => GitHubPocWorkflow.Path,
        RepoType.AzureDevOps => $"{root.TrimEnd('/')}/{AzurePocPipeline.FileName}",
        RepoType.GitLab => GitLabPocCi.Path,
        _ => null,
    };

    /// <summary>Whether <paramref name="content"/> is a definition an install wrote.</summary>
    public static bool IsOurs(string content) => Markers.StartsIn(content);
}
