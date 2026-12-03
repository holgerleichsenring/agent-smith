using System.Globalization;
using System.Text.RegularExpressions;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Theme;

/// <summary>
/// 2026-12-03-2ab4b: one #rrggbb colour, and the srgb mix the dashboard's color-mix() computes, so a colour the server
/// derives is the colour the browser shows.
/// </summary>
public readonly record struct HexColor(byte R, byte G, byte B)
{
    private static readonly Regex Shape = new("^#[0-9a-fA-F]{6}$", RegexOptions.CultureInvariant);

    /// <summary>The colour, or null when <paramref name="text"/> is not #rrggbb.</summary>
    public static HexColor? Parse(string? text) =>
        text is not null && Shape.IsMatch(text)
            ? new HexColor(Channel(text, 1), Channel(text, 3), Channel(text, 5))
            : null;

    /// <summary>color-mix(in srgb, this <paramref name="percent"/>%, <paramref name="other"/>).</summary>
    public HexColor Mix(double percent, HexColor other)
    {
        var p = percent / 100d;
        return new HexColor(Blend(R, other.R, p), Blend(G, other.G, p), Blend(B, other.B, p));
    }

    public override string ToString() => $"#{R:x2}{G:x2}{B:x2}";

    private static byte Channel(string text, int at) =>
        byte.Parse(text.AsSpan(at, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    private static byte Blend(byte a, byte b, double p) =>
        (byte)Math.Round(a * p + b * (1 - p), MidpointRounding.AwayFromZero);
}
