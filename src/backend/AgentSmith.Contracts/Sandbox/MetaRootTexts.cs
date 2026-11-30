using AgentSmith.Contracts.Services;

namespace AgentSmith.Contracts.Sandbox;

/// <summary>
/// 2026-11-30-de1eb: what a repository still on the retired methodology directory is told — one wording for the run
/// preflight, the dashboard, a PR command, a filing and init's own move.
/// </summary>
public static class MetaRootTexts
{
    /// <summary>A repository that carries only the retired directory.</summary>
    public const string RetiredOnly =
        "This repository still uses " + ProjectMetaPaths.RetiredRoot + "/ — re-run init to move it to "
        + ProjectMetaPaths.Root + "/.";

    /// <summary>A repository that carries both directories.</summary>
    public static string Both(string repo) =>
        $"{repo} carries both {ProjectMetaPaths.RetiredRoot}/ and {ProjectMetaPaths.Root}/ — keep one, delete the other, "
        + "then re-run init.";

    /// <summary>The refusal for <paramref name="presence"/>, or null when the repository is on the current directory.</summary>
    public static string? For(MetaRootPresence presence, string repo) => presence switch
    {
        MetaRootPresence.RetiredOnly => RetiredOnly,
        MetaRootPresence.Both => Both(repo),
        _ => null,
    };
}
