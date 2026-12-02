namespace AgentSmith.Contracts.Naming;

/// <summary>2026-12-02-ab71b: the path a renamed file or directory resolved to, and the one line to say about it.</summary>
public sealed record ResolvedPath(string Path, string? Warning);

/// <summary>
/// 2026-12-02-ab71b: the one rule for a file or directory codeably looks for under a new name and still finds under its
/// old one. The current name wins whenever it exists; an old one is read only when the current one is missing; neither
/// existing gives the current name, which is also what codeably creates. Nothing is moved or rewritten — the warning
/// tells the operator what to rename, and the old names are read until the first release on or after
/// <see cref="RetiredUntil"/> (2026-12-02-ab71g).
/// </summary>
public static class RenamedPath
{
    /// <summary>The date the old names stop being read: the first release on or after it drops the fallback.</summary>
    public const string RetiredUntil = "2027-03-01";

    public static ResolvedPath Resolve(string current, IReadOnlyList<string> retired, Func<string, bool> exists)
    {
        ArgumentException.ThrowIfNullOrEmpty(current);
        ArgumentNullException.ThrowIfNull(retired);
        ArgumentNullException.ThrowIfNull(exists);
        var old = retired.FirstOrDefault(exists);
        if (exists(current))
            return new ResolvedPath(current, old is null ? null
                : $"{current} is read; {old} beside it is ignored — delete it.");
        return old is null
            ? new ResolvedPath(current, null)
            : new ResolvedPath(old, $"{old} is read under its old name; rename it to {current} — the old name is read "
                + $"until the first release on or after {RetiredUntil}.");
    }

    /// <summary>The same rule for a path that is a file or a directory on this machine.</summary>
    public static ResolvedPath OnDisk(string current, params string[] retired) =>
        Resolve(current, retired, path => File.Exists(path) || Directory.Exists(path));
}
