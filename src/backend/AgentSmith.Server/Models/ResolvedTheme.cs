using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-03-2ab4b: GET /api/theme — the installation's theme, resolved. <see cref="Variants"/> holds "dark" and/or
/// "light", whichever the theme ships. Inactive when no theme is set, or when the store could not be read. Never the
/// DESIGN.md text or the logo bytes: the logo is its own route, versioned by <see cref="Version"/>.
/// </summary>
public sealed record ResolvedTheme(
    bool Active,
    string? ProductName,
    string? Subtitle,
    string Sidebar,
    IReadOnlyDictionary<string, ResolvedThemeVariant> Variants,
    string? FontFamily,
    int? RadiusPx,
    bool HasLogo,
    string? Version)
{
    public static ResolvedTheme Inactive { get; } = new(false, null, null, ThemeConfig.SidebarNeutral,
        new Dictionary<string, ResolvedThemeVariant>(), null, null, false, null);
}
