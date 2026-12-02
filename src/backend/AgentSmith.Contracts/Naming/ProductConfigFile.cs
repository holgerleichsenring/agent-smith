namespace AgentSmith.Contracts.Naming;

/// <summary>
/// 2026-12-02-ab71b: the configuration file's name, codeably.yml, and where the server and the tools look for it.
/// 2026-12-02-01f0b: the old name agentsmith.yml is no longer read.
/// </summary>
public static class ProductConfigFile
{
    public const string Name = "codeably.yml";

    /// <summary>The variable that names the file outright; when set it is used as given.</summary>
    public const string PathVariable = "CONFIG_PATH";

    /// <summary>Where the images expect the file mounted.</summary>
    public const string ServerDirectory = "/app/config";

    public const string ServerDefault = ServerDirectory + "/" + Name;

    /// <summary>The working-directory-relative default of the CLI, the tool runner and the chat dispatcher.</summary>
    public const string RelativeDefault = "config/" + Name;

    /// <summary>The server's file: <see cref="PathVariable"/> when set, else <see cref="ServerDefault"/>.</summary>
    public static string ForServer(Func<string, string?> environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return environment(PathVariable) is { Length: > 0 } given ? given : ServerDefault;
    }

    /// <summary><see cref="ForServer(Func{string, string?})"/> against this process's environment.</summary>
    public static string ForServer() => ForServer(Environment.GetEnvironmentVariable);
}
