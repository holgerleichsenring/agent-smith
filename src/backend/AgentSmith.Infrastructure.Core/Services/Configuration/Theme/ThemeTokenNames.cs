namespace AgentSmith.Infrastructure.Core.Services.Configuration.Theme;

/// <summary>
/// 2026-12-03-2ab4b: the token vocabulary — the dashboard's own app-* names in DESIGN.md's colors block. The dark
/// variant reads them as they are, the light variant with <see cref="LightSuffix"/> (the shape 2026-12-03-2ab4a gave
/// the repo's DESIGN.md).
/// </summary>
public static class ThemeTokenNames
{
    public const string LightSuffix = "-light";

    public const string Ground = "app-ground";
    public const string Side = "app-side";
    public const string Panel = "app-panel";
    public const string Line = "app-line";
    public const string Text = "app-text";
    public const string TextSoft = "app-text-soft";
    public const string Mute = "app-mute";
    public const string Brand = "app-brand";
    public const string OnBrand = "app-on-brand";

    public const string Raised = "app-raised";
    public const string Hover = "app-hover";
    public const string LineStrong = "app-line-strong";
    public const string Faint = "app-faint";
    public const string Bright = "app-bright";
    public const string OnBright = "app-on-bright";

    /// <summary>What a variant must carry.</summary>
    public static readonly IReadOnlyList<string> Required = [Ground, Side, Panel, Line, Text, TextSoft, Mute, Brand, OnBrand];

    /// <summary>What a variant may carry; <see cref="ThemeDerivation"/> fills each one that is absent.</summary>
    public static readonly IReadOnlyList<string> Optional = [Raised, Hover, LineStrong, Faint, Bright, OnBright];
}
