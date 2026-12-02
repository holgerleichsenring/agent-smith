namespace AgentSmith.Sandbox.Wire;

/// <summary>
/// 2026-08-25-0d01: THE ONE PLACE the sandbox wire's protocol version is written down.
/// Every wire record's <c>CurrentSchemaVersion</c> reads <see cref="Current"/>, so the
/// number cannot be raised in one record and forgotten in the other two.
/// <para>
/// OWNER: whoever changes the wire contract, in the same change. This is a repository
/// constant, never configuration — an operator cannot make two builds agree by editing a
/// file, and offering them the knob would only let them declare a compatibility that is
/// not true. Raise <see cref="Current"/> when a message changes shape; raise
/// <see cref="MinimumSupported"/> only when the older shape is genuinely no longer read.
/// </para>
/// <para>
/// The window is deliberately NOT the release version. version.txt, the service config,
/// the compose default, the Kubernetes templates and the harness fixtures name five
/// different releases at any moment — skew between the server and the agent image is the
/// normal state of this product, not a fault. What has to match is the protocol, and two
/// releases that share it can talk however far apart their tags are.
/// </para>
/// </summary>
public static class WireProtocol
{
    /// <summary>The protocol version this build speaks and stamps onto every message it sends.</summary>
    /// <remarks>2026-10-08-e8b9j: 2 adds StepKind.WriteBytes with Append and RenameTo. An agent on
    /// 1 still reads every step this build sends and answers a WriteBytes as an unknown kind.
    /// 2026-11-25-9992d: 3 adds Step.SecretScope. An agent on 1 or 2 reads the step and ignores the scope, so its
    /// commands would see no repository-scoped secret; a workspace whose project scopes secrets refuses such an agent.
    /// 2026-12-02-01f0a: 4 renames the scoped variables to CODEABLY_REPO_SECRET_ (ScopedSecretNames). An agent on 3
    /// matches only the old prefix, so it would strip no scoped variable and hand every command every repository's
    /// secrets; a workspace whose project scopes secrets refuses an agent below 4.</remarks>
    public const int Current = 4;

    /// <summary>The oldest protocol version this build still understands.</summary>
    public const int MinimumSupported = 1;

    /// <summary>True when a message carrying <paramref name="schemaVersion"/> is one this build reads.</summary>
    public static bool IsSupported(int schemaVersion) =>
        schemaVersion >= MinimumSupported && schemaVersion <= Current;

    /// <summary>The window as an operator reads it, e.g. "1" or "1-3".</summary>
    public static string Window =>
        MinimumSupported == Current ? $"{Current}" : $"{MinimumSupported}-{Current}";
}
