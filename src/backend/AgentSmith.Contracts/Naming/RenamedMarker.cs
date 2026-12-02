namespace AgentSmith.Contracts.Naming;

/// <summary>
/// 2026-12-02-ab71a: a marker codeably writes into another system — a ticket, a pull request, a repository file, a
/// manifest — under its current name, and still recognises under the name it carried before the rename. The current
/// form is the only one written; both are read, for good, because tickets, pull requests and files are never migrated.
/// </summary>
public sealed record RenamedMarker(string Current, string Retired)
{
    /// <summary>Both forms, the current one first: what a reader matches.</summary>
    public IReadOnlyList<string> Forms => [Current, Retired];

    /// <summary>Whether <paramref name="text"/> carries either form.</summary>
    public bool In(string? text, StringComparison comparison = StringComparison.Ordinal) =>
        text is not null && (text.Contains(Current, comparison) || text.Contains(Retired, comparison));

    /// <summary>Whether <paramref name="text"/> starts with either form.</summary>
    public bool StartsIn(string? text, StringComparison comparison = StringComparison.Ordinal) =>
        text is not null && (text.StartsWith(Current, comparison) || text.StartsWith(Retired, comparison));

    /// <summary>The position of the earliest form in <paramref name="text"/> from <paramref name="start"/>, and its
    /// length; (-1, 0) when neither is there.</summary>
    public (int Index, int Length) IndexIn(string text, int start = 0, StringComparison comparison = StringComparison.Ordinal)
    {
        ArgumentNullException.ThrowIfNull(text);
        var current = text.IndexOf(Current, start, comparison);
        var retired = text.IndexOf(Retired, start, comparison);
        if (current < 0) return retired < 0 ? (-1, 0) : (retired, Retired.Length);
        return retired < 0 || current <= retired ? (current, Current.Length) : (retired, Retired.Length);
    }

    public override string ToString() => Current;
}
