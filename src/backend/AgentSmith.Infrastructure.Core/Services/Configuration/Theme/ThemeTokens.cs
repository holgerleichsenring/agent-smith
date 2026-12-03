using System.Text.RegularExpressions;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Theme;

/// <summary>
/// 2026-12-03-2ab4b: a DESIGN.md as a theme — the dark and light variants of its colors block, the font of
/// typography.body-sm and the radius of rounded.md. A theme carries at least one complete variant.
/// </summary>
public static class ThemeTokens
{
    // Font names, commas, quotes, spaces, underscores, hyphens and dots: the value is written into the page's style.
    // The single source of truth for the shape; the dashboard holds the same class in lib/installationTheme.ts FONT.
    private static readonly Regex FontShape = new(@"^[A-Za-z0-9 ,'""._-]+$", RegexOptions.CultureInvariant);
    private static readonly Regex RadiusShape = new(@"^(\d{1,3})px$", RegexOptions.CultureInvariant);

    public static ThemeTokensRead Read(string designMd)
    {
        var (source, unreadable) = ThemeFrontmatter.Read(designMd);
        if (source is null) return new ThemeTokensRead(null, null, null, null, [unreadable!]);
        var (dark, darkProblems) = ThemeVariantReader.Read(ThemeVariant.Dark, source.Colors);
        var (light, lightProblems) = ThemeVariantReader.Read(ThemeVariant.Light, source.Colors);
        List<string> problems = [.. darkProblems, .. lightProblems];
        if (problems.Count == 0 && dark is null && light is null) problems.Add(NoVariant());
        var radius = source.Radius is null ? null : RadiusShape.Match(source.Radius.Trim());
        if (source.FontFamily is not null && !FontShape.IsMatch(source.FontFamily))
            problems.Add($"{ThemeConfig.DesignMdKey}: typography body-sm fontFamily may hold font names, commas, quotes, "
                + "hyphens and dots only, because it is written into the page's style");
        if (radius is { Success: false })
            problems.Add($"{ThemeConfig.DesignMdKey}: rounded md is '{source.Radius}'; it is a length in px, such as 12px");
        return new ThemeTokensRead(dark, light, source.FontFamily,
            radius is { Success: true } ? int.Parse(radius.Groups[1].Value) : null, problems);
    }

    private static string NoVariant() =>
        $"{ThemeConfig.DesignMdKey} carries no variant: the dark one needs colors {string.Join(", ", ThemeTokenNames.Required)}, "
        + $"the light one the same keys ending in {ThemeTokenNames.LightSuffix}";
}
