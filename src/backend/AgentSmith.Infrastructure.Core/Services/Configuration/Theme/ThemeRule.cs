using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Theme;

/// <summary>
/// 2026-12-03-2ab4b: what is wrong with a theme, one sentence each naming the key; empty when nothing is. The ONE rule:
/// a settings save, a YAML import (both through SettingsBlockRule) and the Appearance page's check all run it.
/// An empty design_md is no theme, so only its logo settings are judged.
/// </summary>
public static class ThemeRule
{
    public static IReadOnlyList<string> Problems(ThemeConfig theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        List<string> problems = [.. ThemeLogo.Problems(theme)];
        if (theme.Sidebar is not (ThemeConfig.SidebarNeutral or ThemeConfig.SidebarBrand))
            problems.Add($"{ThemeConfig.SidebarKey} is '{theme.Sidebar}'; it is {ThemeConfig.SidebarNeutral} or {ThemeConfig.SidebarBrand}");
        if (theme.IsActive()) problems.AddRange(DesignProblems(theme.DesignMd, theme.Sidebar));
        return problems;
    }

    /// <summary>The DESIGN.md's own problems: its tokens, then each complete variant's side (2026-12-04-d25c) and contrast.</summary>
    public static IReadOnlyList<string> DesignProblems(string designMd, string sidebar)
    {
        var read = ThemeTokens.Read(designMd);
        return [.. read.Problems, .. read.Variants.SelectMany(variant => ThemeVariantSideRule.Problems(variant)),
            .. read.Variants.SelectMany(variant => ThemeContrastRule.Problems(variant, sidebar))];
    }
}
