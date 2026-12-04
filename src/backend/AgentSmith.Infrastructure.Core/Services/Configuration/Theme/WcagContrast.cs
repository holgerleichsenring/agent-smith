using System.Globalization;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Theme;

/// <summary>
/// 2026-12-03-2ab4b: the WCAG 2.1 contrast ratio of two colours, and the standard's two thresholds. These are the
/// accessibility standard's numbers, not operational limits: text needs 4.5:1, large marks and non-text 3:1.
/// </summary>
public static class WcagContrast
{
    public const double Text = 4.5; // not a limit: WCAG 2.1 AA for body text
    public const double NonText = 3.0; // not a limit: WCAG 2.1 AA for non-text and large marks

    public static double Ratio(HexColor a, HexColor b)
    {
        var (la, lb) = (Luminance(a), Luminance(b));
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    /// <summary>The ratio as people read it, e.g. "4.48:1".</summary>
    public static string Format(double ratio) =>
        Math.Round(ratio, 2, MidpointRounding.AwayFromZero).ToString("0.##", CultureInfo.InvariantCulture) + ":1";

    /// <summary>The WCAG relative luminance, 0 (black) to 1 (white).</summary>
    public static double Luminance(HexColor c) =>
        0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);

    private static double Linear(byte channel)
    {
        var s = channel / 255d;
        return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
    }
}
