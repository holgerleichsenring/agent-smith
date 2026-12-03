namespace AgentSmith.Contracts.Events;

/// <summary>
/// 2026-12-03-2ab4d: a theme-read run drafted a theme DESIGN.md from screenshots. <paramref name="Problems"/> are what the
/// theme rule still names after the one retry — empty when the draft passes. Nothing is saved: the Appearance page takes
/// the draft into its form, and the operator saves it.
/// </summary>
public sealed record ThemeDraftReadEvent(string RunId, DateTimeOffset Timestamp, string DesignMd, IReadOnlyList<string> Problems)
    : RunEvent(RunId, EventType.ThemeDraftRead, Timestamp);
