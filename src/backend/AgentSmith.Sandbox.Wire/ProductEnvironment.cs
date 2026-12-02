namespace AgentSmith.Sandbox.Wire;

/// <summary>
/// 2026-12-02-ab71c: the one reader of codeably's own environment variables. Every name is <see cref="Prefix"/>-spelled;
/// while the new name is not set, the same name under <see cref="RetiredPrefix"/> is read instead, until the first
/// release on or after 2027-03-01 (2026-12-02-ab71g). A variable counts as set when it is not empty, as the shell's
/// <c>${X:-…}</c> does. Nothing is exported or rewritten: <see cref="Warning"/> is the one line startup logs.
/// <para>
/// Lives in Sandbox.Wire because the sandbox agent reads it too and references nothing above Wire; the rule takes the
/// environment as a function (Wire itself reads no variable), and <c>ProductVariables</c> in Contracts applies it to
/// this process.
/// </para>
/// </summary>
public static class ProductEnvironment
{
    public const string Prefix = "CODEABLY_";

    /// <summary>The prefix before the rename; read as fallback, never written.</summary>
    public const string RetiredPrefix = "AGENTSMITH_";

    /// <summary>
    /// The names an operator sets, which startup checks for an old spelling. A NAMED list, never a prefix scan: the
    /// carrier's own <c>AGENTSMITH_SECRET_&lt;HEX&gt;__&lt;NAME&gt;</c> and <c>AGENTSMITH_MUSL_LIB</c> are product-internal
    /// names that keep their spelling (<see cref="ScopedSecretNames"/>).
    /// </summary>
    public static IReadOnlyList<string> Catalog { get; } =
    [
        "CODEABLY_ADMIN_GRANT",
        "CODEABLY_AUTH_AUDIENCE",
        "CODEABLY_AUTH_AUTHORITY",
        "CODEABLY_AUTH_CLIENT_ID",
        "CODEABLY_AUTH_ENFORCE",
        "CODEABLY_AUTH_GROUP_CLAIM",
        "CODEABLY_AUTH_NAME_CLAIM",
        "CODEABLY_AUTH_REDIRECT_PATH",
        "CODEABLY_AUTH_ROLE_CLAIM",
        "CODEABLY_AUTH_SCOPES",
        "CODEABLY_BACKEND_URL",
        "CODEABLY_BUILD_REVISION",
        "CODEABLY_CONFIG_DIR",
        "CODEABLY_DASHBOARD_ORIGIN",
        "CODEABLY_PERSISTENCE_CONNECTION",
        "CODEABLY_PERSISTENCE_PROVIDER",
        "CODEABLY_PROMPT_OVERRIDES",
        "CODEABLY_RELEASE_VERSION",
        "CODEABLY_RUNTIME_SETTINGS_FILE",
        "CODEABLY_RUN_ID",
        "CODEABLY_SANDBOX_MAX_IDLE_CYCLES",
        "CODEABLY_SECRET_KEY_VAULT_KEY",
        "CODEABLY_SECRET_KEY_VAULT_KEY_PREVIOUS",
        "CODEABLY_SECRET_MASTER_KEY",
        "CODEABLY_SECRET_MASTER_KEY_FILE",
        "CODEABLY_SECRET_MASTER_KEY_PREVIOUS",
        "CODEABLY_SECRET_MASTER_KEY_PREVIOUS_FILE",
        "CODEABLY_SECRET_MASTER_KEY_WRAPPED",
        "CODEABLY_SECRET_MASTER_KEY_WRAPPED_FILE",
        "CODEABLY_SECRET_MASTER_KEY_WRAPPED_PREVIOUS",
        "CODEABLY_SECRET_MASTER_KEY_WRAPPED_PREVIOUS_FILE",
        "CODEABLY_SKILLS_REPOSITORY_URL",
        "CODEABLY_TRACE",
        "CODEABLY_UI_API_ENABLED",
        "CODEABLY_VALIDATE_DI",
        "CODEABLY_WORKER_CLI",
        "CODEABLY_WORKER_CLI_ARGS",
        "CODEABLY_WORKER_CWD",
        "CODEABLY_WORKER_MODEL",
    ];

    /// <summary>The value of <paramref name="name"/> in <paramref name="environment"/>, else of its old spelling.</summary>
    public static string? Get(string name, Func<string, string?> environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        var current = environment(name);
        if (!string.IsNullOrEmpty(current)) return current;
        var retired = Retired(name) is { } old ? environment(old) : null;
        return string.IsNullOrEmpty(retired) ? current : retired;
    }

    /// <summary>The old spelling of a <see cref="Prefix"/> name; null for any other name.</summary>
    public static string? Retired(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return name.StartsWith(Prefix, StringComparison.Ordinal) ? RetiredPrefix + name[Prefix.Length..] : null;
    }

    /// <summary>The <see cref="Catalog"/> names set only under their old spelling, as (old, new) pairs.</summary>
    public static IReadOnlyList<(string Retired, string Current)> RetiredInUse(Func<string, string?> environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return
        [
            .. Catalog
                .Where(name => string.IsNullOrEmpty(environment(name)) && !string.IsNullOrEmpty(environment(Retired(name)!)))
                .Select(name => (Retired(name)!, name)),
        ];
    }

    /// <summary>The one startup line naming every old spelling in use and its new name; null when there is none.</summary>
    public static string? Warning(Func<string, string?> environment)
    {
        var inUse = RetiredInUse(environment);
        return inUse.Count == 0 ? null
            : "Environment variables under their old names (read until the first release on or after 2027-03-01): "
              + string.Join(", ", inUse.Select(pair => $"{pair.Retired} -> {pair.Current}")) + ".";
    }
}
