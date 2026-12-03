namespace AgentSmith.Infrastructure.Core.Services.Configuration.Theme;

/// <summary>
/// 2026-12-03-2ab4b: what a theme reads out of DESIGN.md's frontmatter — the colors block as written (a value YAML
/// could not read as text is empty), typography.body-sm.fontFamily and rounded.md. Everything else is ignored.
/// </summary>
public sealed record ThemeSource(IReadOnlyDictionary<string, string> Colors, string? FontFamily, string? Radius);
