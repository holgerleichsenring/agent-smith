using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Core.Services.Configuration.Theme;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.Theme;

/// <summary>
/// 2026-12-03-2ab4b: a stored theme as the dashboard applies it. A theme whose DESIGN.md yields no variant — one that
/// predates a rule, or came from a file the store never judged — is inactive rather than half applied.
/// </summary>
public static class ResolvedThemeComposer
{
    public static ResolvedTheme Compose(ThemeConfig? theme)
    {
        if (theme is null || !theme.IsActive()) return ResolvedTheme.Inactive;
        var read = ThemeTokens.Read(theme.DesignMd);
        if (read.Problems.Count > 0 || !read.Variants.Any()) return ResolvedTheme.Inactive;
        var brand = theme.Sidebar == ThemeConfig.SidebarBrand;
        var variants = read.Variants.ToDictionary(variant => variant.Name,
            variant => new ResolvedThemeVariant(variant.Colors, brand ? BrandSidebar.Of(variant) : null));
        return new ResolvedTheme(true, theme.ProductName, theme.Subtitle, theme.Sidebar, variants,
            read.FontFamily, read.RadiusPx, ThemeLogo.Of(theme) is not null, ThemeVersion.Of(theme));
    }
}
