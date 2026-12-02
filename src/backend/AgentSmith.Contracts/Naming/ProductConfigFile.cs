namespace AgentSmith.Contracts.Naming;

/// <summary>
/// 2026-12-02-ab71b: the configuration file's name, codeably.yml, and where the server and the tools look for it. The
/// old name agentsmith.yml beside it is read by <see cref="RenamedPath"/>'s rule when the new one is missing.
/// </summary>
public static class ProductConfigFile
{
    public const string Name = "codeably.yml";

    /// <summary>The name the file carried before the rename; read, never written.</summary>
    public const string RetiredName = "agentsmith.yml";

    /// <summary>The variable that names the file outright; when set it is used as given.</summary>
    public const string PathVariable = "CONFIG_PATH";

    /// <summary>Where the images expect the file mounted.</summary>
    public const string ServerDirectory = "/app/config";

    public const string ServerDefault = ServerDirectory + "/" + Name;

    /// <summary>The working-directory-relative default of the CLI, the tool runner and the chat dispatcher.</summary>
    public const string RelativeDefault = "config/" + Name;

    /// <summary>The file in <paramref name="directory"/>: codeably.yml, else agentsmith.yml, else codeably.yml.</summary>
    public static ResolvedPath In(string directory, Func<string, bool> exists) =>
        RenamedPath.Resolve(Combine(directory, Name), [Combine(directory, RetiredName)], exists);

    /// <summary>The server's file: <see cref="PathVariable"/> when set, else the mount point under either name.</summary>
    public static ResolvedPath ForServer(Func<string, string?> environment, Func<string, bool> exists)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return environment(PathVariable) is { Length: > 0 } given
            ? new ResolvedPath(given, null)
            : In(ServerDirectory, exists);
    }

    /// <summary><see cref="ForServer"/> against this process's environment and disk.</summary>
    public static ResolvedPath ForServer() => ForServer(Environment.GetEnvironmentVariable, File.Exists);

    /// <summary>The working-directory-relative file under either name, on this machine's disk.</summary>
    public static ResolvedPath Relative() => In("config", File.Exists);

    private static string Combine(string directory, string name) =>
        directory.Length == 0 ? name : directory.TrimEnd('/') + "/" + name;
}
