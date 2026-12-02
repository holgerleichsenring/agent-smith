using AgentSmith.Contracts.Naming;

namespace AgentSmith.Contracts.Reviews;

/// <summary>2026-10-08-f147: the opening of every comment codeably posts on a pull request. It
/// makes a note ours only together with the token's own account.
/// <para>2026-12-02-ab71a: written as <see cref="Prefix"/>; a note opened with <see cref="RetiredPrefix"/> before the
/// rename is ours for good — pull requests are never migrated.</para></summary>
public static class OwnPrNoteMarker
{
    public const string Prefix = "<!-- codeably:";

    /// <summary>2026-12-02-ab71a: the opening written before the rename.</summary>
    public const string RetiredPrefix = "<!-- agentsmith:";

    public static RenamedMarker Opening { get; } = new(Prefix, RetiredPrefix);

    public static bool IsOurs(string? body, bool writtenByToken) => writtenByToken && StartsWithOurs(body);

    /// <summary>2026-12-02-ab71a: whether the body opens with our marker under either name, whoever wrote it.</summary>
    public static bool StartsWithOurs(string? body) => Opening.StartsIn(body);
}
