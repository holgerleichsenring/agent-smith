using AgentSmith.Contracts.Naming;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Cli;

internal static class ConfigDiscovery
{
    /// <summary>2026-12-02-ab71b: the host's own directory under the home directory — a host path, not the methodology
    /// directory; <c>~/.codeably/</c> (2026-12-02-01f0b: <c>~/.agentsmith/</c> is no longer read).</summary>
    internal const string HomeDirectory = ".codeably";

    private static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// <summary>The places looked in, in order.</summary>
    private static IReadOnlyList<string> Directories() =>
    [
        Path.Combine(Directory.GetCurrentDirectory(), ProjectMetaPaths.Root),
        Path.Combine(Directory.GetCurrentDirectory(), "config"),
        Path.Combine(Home, HomeDirectory),
    ];

    /// <summary>2026-11-02-2b26a: where a config is looked for, in order — printed when none is found.</summary>
    public static IReadOnlyList<string> Paths => [.. Directories().Select(d => Path.Combine(d, ProductConfigFile.Name))];

    public static string Resolve() => Find(File.Exists);

    /// <summary>The first of <see cref="Paths"/> that exists; nothing found: the relative default.</summary>
    internal static string Find(Func<string, bool> exists) =>
        Paths.FirstOrDefault(exists) ?? ProductConfigFile.RelativeDefault;
}
