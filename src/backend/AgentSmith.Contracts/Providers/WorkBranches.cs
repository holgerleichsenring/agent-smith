namespace AgentSmith.Contracts.Providers;

/// <summary>
/// 2026-11-17-713eb: the branches the framework owns — every run's work branch and the init
/// branch live under one prefix. A source provider deletes such a branch once its pull request
/// merges, and only such a branch; a person's branch is never deleted.
/// <para>
/// 2026-11-30-de1ed: every new branch is composed under <see cref="Prefix"/>; a branch under
/// <see cref="RetiredPrefix"/> is still the framework's — a pull request opened before the upgrade and a
/// series' stored integration branch carry it.
/// </para>
/// </summary>
public static class WorkBranches
{
    public const string Prefix = "codeably";

    /// <summary>2026-11-30-de1ed: the prefix every branch was composed under before; recognised, never composed.</summary>
    public const string RetiredPrefix = "agent-smith";

    /// <summary>Both prefixes, current first: what a reader and a host listing accept.</summary>
    public static IReadOnlyList<string> Prefixes { get; } = [Prefix, RetiredPrefix];

    /// <summary>The segment that makes a branch under either prefix a series branch.</summary>
    private const string SeriesSegment = "/series/";

    /// <summary>2026-11-24-f9c5c: the prefix of every new series branch (codeably/series/&lt;id&gt;).</summary>
    public const string SeriesPrefix = Prefix + SeriesSegment;

    /// <summary>2026-11-24-f9c5c: whether a branch is a series branch, under either prefix; a <c>refs/heads/</c> prefix is ignored.</summary>
    public static bool IsSeries(string? branch)
    {
        if (ShortName(branch) is not { } name) return false;
        return Prefixes.Any(p => name.Length > p.Length + SeriesSegment.Length
            && name.StartsWith(p + SeriesSegment, StringComparison.Ordinal));
    }

    /// <summary>True for a branch name under <c>codeably/</c> or <c>agent-smith/</c>; a <c>refs/heads/</c> prefix is ignored.</summary>
    public static bool Owns(string? branch) => OwnerPrefixOf(branch) is not null;

    /// <summary>2026-11-30-de1ed: the prefix a framework branch lives under, or null for a branch that is not ours;
    /// a <c>refs/heads/</c> prefix is ignored.</summary>
    public static string? OwnerPrefixOf(string? branch)
    {
        if (ShortName(branch) is not { } name) return null;
        return Prefixes.FirstOrDefault(p => name.Length > p.Length + 1 && name.StartsWith(p + "/", StringComparison.Ordinal));
    }

    private static string? ShortName(string? branch)
    {
        if (string.IsNullOrWhiteSpace(branch)) return null;
        const string heads = "refs/heads/";
        return branch.StartsWith(heads, StringComparison.Ordinal) ? branch[heads.Length..] : branch;
    }
}
