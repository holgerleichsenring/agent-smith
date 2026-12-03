using N = AgentSmith.Infrastructure.Core.Services.Configuration.Theme.ThemeTokenNames;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Theme;

/// <summary>
/// 2026-12-03-2ab4b: the sidebar of a theme with sidebar=brand — the brand colour as its ground, the on-brand colour
/// as all of its text, and mixes of the on-brand into the brand as its lines and hover. Keyed by the role inside the
/// sidebar. 2026-12-03-2ab4c: text-soft, mute and faint are the on-brand itself, the hierarchy is weight and size —
/// an on-brand just above 4.5:1 on the brand (#ffffff on #c84a12 is 4.73) falls below it with any mix toward the brand.
/// </summary>
public static class BrandSidebar
{
    public const string Side = "side";
    public const string Text = "text";
    public const string TextSoft = "text-soft";
    public const string Mute = "mute";
    public const string Faint = "faint";
    public const string Hover = "hover";
    public const string Line = "line";
    public const string Focus = "focus";

    public static IReadOnlyDictionary<string, string> Of(ThemeVariant variant)
    {
        var (brand, on) = (variant.Color(N.Brand), variant.Color(N.OnBrand));
        string Into(double percent) => on.Mix(percent, brand).ToString();
        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [Side] = brand.ToString(), [Text] = on.ToString(), [TextSoft] = on.ToString(), [Mute] = on.ToString(),
            [Faint] = on.ToString(), [Hover] = Into(14), [Line] = Into(22), [Focus] = on.ToString(),
        };
    }
}
