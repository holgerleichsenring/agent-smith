using AgentSmith.Contracts.Models.Configuration;
using N = AgentSmith.Infrastructure.Core.Services.Configuration.Theme.ThemeTokenNames;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Theme;

/// <summary>
/// 2026-12-03-2ab4b: whether a variant is legible (WCAG 2.1) — text, muted text, on-brand and sidebar text at 4.5:1,
/// the brand and the four states on the ground at 3:1. With sidebar=brand the neutral sidebar is not judged: the brand
/// sidebar's text is the on-brand itself (2026-12-03-2ab4c), which the on-brand pair already checks. Each problem
/// names both keys, both colours and the ratio.
/// </summary>
public static class ThemeContrastRule
{
    private sealed record Pair(string Fore, HexColor ForeColor, string Back, HexColor BackColor, double Minimum);

    public static IReadOnlyList<string> Problems(ThemeVariant variant, string sidebar) =>
        [.. Pairs(variant, sidebar)
            .Select(pair => (pair, Ratio: WcagContrast.Ratio(pair.ForeColor, pair.BackColor)))
            .Where(check => check.Ratio < check.pair.Minimum)
            .Select(check => Sentence(variant, check.pair, check.Ratio))];

    private static IEnumerable<Pair> Pairs(ThemeVariant v, string sidebar)
    {
        Pair Of(string fore, string back, double minimum) =>
            new(v.KeyOf(fore), v.Color(fore), v.KeyOf(back), v.Color(back), minimum);
        yield return Of(N.Text, N.Ground, WcagContrast.Text);
        yield return Of(N.Mute, N.Panel, WcagContrast.Text);
        yield return Of(N.OnBrand, N.Brand, WcagContrast.Text);
        if (sidebar != ThemeConfig.SidebarBrand)
        {
            yield return Of(N.TextSoft, N.Side, WcagContrast.Text);
            yield return Of(N.Mute, N.Side, WcagContrast.Text);
        }
        yield return Of(N.Brand, N.Ground, WcagContrast.NonText);
        foreach (var state in ThemeStates.States)
            yield return Of(state, N.Ground, WcagContrast.NonText);
    }

    private static string Sentence(ThemeVariant variant, Pair pair, double ratio) =>
        $"{ThemeConfig.DesignMdKey} ({variant.Name}): {pair.Fore} {pair.ForeColor} on {pair.Back} {pair.BackColor} is "
        + $"{WcagContrast.Format(ratio)}; it needs at least {WcagContrast.Format(pair.Minimum)} (WCAG 2.1 AA)";
}
