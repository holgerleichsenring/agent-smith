namespace AgentSmith.Contracts.Tickets;

/// <summary>
/// Stable anchor strings the comment template emits and PlanAnswerParser
/// detects. The markdown variant uses HTML comments (invisible in renderers
/// that strip them); the plain-text variant uses visible bracket anchors so
/// Jira-style endpoints that don't preserve HTML comments still round-trip.
/// </summary>
public static class OpenQuestionsCommentMarkers
{
    /// <summary>HTML-comment leading marker for markdown bodies (GitHub/GitLab/AzDO).</summary>
    public const string MarkdownLeadingMarker = "<!--codeably:open-questions-->";

    /// <summary>2026-12-02-ab71a: the HTML-comment marker written before the rename; read for good.</summary>
    public const string RetiredMarkdownLeadingMarker = "<!--agent-smith:open-questions-->";

    /// <summary>Visible leading marker for plain-text bodies (Jira).</summary>
    public const string PlainTextLeadingMarker = "[codeably open questions]";

    /// <summary>2026-11-30-de1ee: the plain-text marker written before the rename. Comments on a board are never
    /// migrated, so it is read for good.</summary>
    public const string RetiredPlainTextLeadingMarker = "[agent-smith open questions]";

    /// <summary>HTML-comment per-question anchor pattern: <c>&lt;!--Q{id}--&gt;</c>.</summary>
    public static string MarkdownQuestionAnchor(string id) => $"<!--Q{id}-->";

    /// <summary>Plain-text per-question anchor pattern: <c>[Q{id}]</c>.</summary>
    public static string PlainTextQuestionAnchor(string id) => $"[Q{id}]";

    /// <summary>Detects whether a comment body identifies as the framework's open-questions comment.</summary>
    public static bool IsOpenQuestionsComment(string commentBody)
        => commentBody.Contains(MarkdownLeadingMarker, StringComparison.Ordinal)
        || commentBody.Contains(RetiredMarkdownLeadingMarker, StringComparison.Ordinal)
        || commentBody.Contains(PlainTextLeadingMarker, StringComparison.Ordinal)
        || commentBody.Contains(RetiredPlainTextLeadingMarker, StringComparison.Ordinal);
}
