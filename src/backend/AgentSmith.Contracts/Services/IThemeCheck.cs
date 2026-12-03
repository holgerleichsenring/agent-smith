namespace AgentSmith.Contracts.Services;

/// <summary>
/// 2026-12-03-2ab4b: what is wrong with a DESIGN.md as an installation theme — unreadable frontmatter, a missing or
/// non-hex token, an illegible pair — one sentence each, the same rule a theme save runs. Logo and sidebar are not
/// judged: a drafted DESIGN.md (2026-12-03-2ab4d) has neither.
/// </summary>
public interface IThemeCheck
{
    IReadOnlyList<string> Problems(string designMd);
}
