using AgentSmith.Contracts.Services;

namespace AgentSmith.Cli;

internal static class ConfigDiscovery
{
    /// <summary>2026-11-30-de1ed: the host's own config under the home directory — a host path, not the methodology
    /// directory, so it stays <c>~/.agentsmith/</c> when the repository directory became <c>.codeably/</c> (de1eb).</summary>
    internal const string HomeConfigYaml = ".agentsmith/agentsmith.yml";

    private static readonly string[] SearchPaths =
    [
        Path.Combine(Directory.GetCurrentDirectory(), ProjectMetaPaths.ConfigYaml),
        Path.Combine(Directory.GetCurrentDirectory(), "config", "agentsmith.yml"),
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            HomeConfigYaml),
    ];

    /// <summary>2026-11-02-2b26a: where a config is looked for, in order — printed when none is found.</summary>
    public static IReadOnlyList<string> Paths => SearchPaths;

    public static string Resolve()
    {
        foreach (var path in SearchPaths)
        {
            if (File.Exists(path))
                return path;
        }

        // Fall back to legacy default (works when running from repo root)
        return "config/agentsmith.yml";
    }
}
