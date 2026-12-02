using AgentSmith.Contracts.Naming;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Cli;

internal static class ConfigDiscovery
{
    /// <summary>2026-12-02-ab71b: the host's own directory under the home directory — a host path, not the methodology
    /// directory; <c>~/.codeably/</c>, with <c>~/.agentsmith/</c> read while the new one is missing.</summary>
    internal const string HomeDirectory = ".codeably";

    /// <summary>2026-12-02-ab71b: the home directory's name before the rename.</summary>
    internal const string RetiredHomeDirectory = ".agentsmith";

    private static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// <summary>The places looked in, in order; each under its new name, its old name the fallback.</summary>
    private static IReadOnlyList<string> Directories() =>
    [
        Path.Combine(Directory.GetCurrentDirectory(), ProjectMetaPaths.Root),
        Path.Combine(Directory.GetCurrentDirectory(), "config"),
        Path.Combine(Home, HomeDirectory),
    ];

    /// <summary>2026-11-02-2b26a: where a config is looked for, in order — printed when none is found.</summary>
    public static IReadOnlyList<string> Paths => [.. Directories().Select(d => Path.Combine(d, ProductConfigFile.Name))];

    public static string Resolve() => Find(File.Exists, Console.Error.WriteLine);

    /// <summary>2026-12-02-ab71b: the first slot holding codeably.yml or, failing that, agentsmith.yml (the home slot
    /// also under ~/.agentsmith/); the warning goes to <paramref name="warn"/>. Nothing found: the relative default.</summary>
    internal static string Find(Func<string, bool> exists, Action<string> warn)
    {
        foreach (var directory in Directories())
        {
            var retired = new List<string> { Path.Combine(directory, ProductConfigFile.RetiredName) };
            if (directory.EndsWith(HomeDirectory, StringComparison.Ordinal))
                retired.Add(Path.Combine(Home, RetiredHomeDirectory, ProductConfigFile.RetiredName));
            var resolved = RenamedPath.Resolve(Path.Combine(directory, ProductConfigFile.Name), retired, exists);
            if (!exists(resolved.Path)) continue;
            if (resolved.Warning is { } warning) warn(warning);
            return resolved.Path;
        }

        // Fall back to the default (works when running from repo root)
        return ProductConfigFile.RelativeDefault;
    }
}
