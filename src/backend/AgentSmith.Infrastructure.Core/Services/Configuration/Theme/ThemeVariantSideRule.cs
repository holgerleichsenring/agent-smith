using AgentSmith.Contracts.Models.Configuration;
using N = AgentSmith.Infrastructure.Core.Services.Configuration.Theme.ThemeTokenNames;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Theme;

/// <summary>
/// 2026-12-04-d25c: a variant is the side its name says — the dark variant's ground darker than its text, the light
/// variant's lighter. A light UI written in the dark keys (or the reverse) is named once, with the keys it belongs in;
/// the person's light/dark switch would otherwise show a white page as 'dark'.
/// </summary>
public static class ThemeVariantSideRule
{
    public static IReadOnlyList<string> Problems(ThemeVariant variant)
    {
        ArgumentNullException.ThrowIfNull(variant);
        var ground = variant.Color(N.Ground);
        var text = variant.Color(N.Text);
        var groundIsLighter = WcagContrast.Luminance(ground) > WcagContrast.Luminance(text);
        var wrongSide = variant.Name == ThemeVariant.Dark ? groundIsLighter : !groundIsLighter;
        if (!wrongSide) return [];
        var (shows, keys) = variant.Name == ThemeVariant.Dark
            ? ("a light UI", $"the keys ending in {N.LightSuffix} ({N.Ground}{N.LightSuffix}, {N.Text}{N.LightSuffix}, ...)")
            : ("a dark UI", $"the keys without {N.LightSuffix} ({N.Ground}, {N.Text}, ...)");
        return [$"{ThemeConfig.DesignMdKey} ({variant.Name}): {variant.KeyOf(N.Ground)} {ground} is "
            + $"{(groundIsLighter ? "lighter" : "darker")} than {variant.KeyOf(N.Text)} {text}, which is {shows}; write it in {keys}"];
    }
}
