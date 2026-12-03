namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-03-2ab4b: one variant of the installation's theme as the dashboard applies it — every app-* colour by its
/// name (app-ground, the four states and app-directory included), and with sidebar=brand the brand sidebar's block
/// (side, text, text-soft, mute, faint, hover, line, focus); null with the neutral sidebar.
/// </summary>
public sealed record ResolvedThemeVariant(
    IReadOnlyDictionary<string, string> Colors, IReadOnlyDictionary<string, string>? BrandSidebar);
