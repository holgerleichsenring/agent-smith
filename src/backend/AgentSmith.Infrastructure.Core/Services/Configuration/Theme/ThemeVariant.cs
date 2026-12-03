namespace AgentSmith.Infrastructure.Core.Services.Configuration.Theme;

/// <summary>
/// 2026-12-03-2ab4b: one resolved variant — every app-* colour the dashboard reads, keyed by its dark name (app-ground,
/// never app-ground-light): the required ones as written, the optional ones written or derived, the states and
/// app-directory from <see cref="ThemeStates"/>.
/// </summary>
public sealed record ThemeVariant(string Name, IReadOnlyDictionary<string, string> Colors)
{
    public const string Dark = "dark";
    public const string Light = "light";

    /// <summary>The key DESIGN.md spells a token by in this variant: app-text, or app-text-light.</summary>
    public string KeyOf(string token) => Name == Light ? token + ThemeTokenNames.LightSuffix : token;

    public HexColor Color(string token) => HexColor.Parse(Colors[token])!.Value;
}
