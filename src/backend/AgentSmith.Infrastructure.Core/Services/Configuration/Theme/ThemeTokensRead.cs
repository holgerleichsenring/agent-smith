namespace AgentSmith.Infrastructure.Core.Services.Configuration.Theme;

/// <summary>2026-12-03-2ab4b: a DESIGN.md read as a theme — its variants, font and radius, or what is wrong with it.</summary>
public sealed record ThemeTokensRead(
    ThemeVariant? Dark, ThemeVariant? Light, string? FontFamily, int? RadiusPx, IReadOnlyList<string> Problems)
{
    public IEnumerable<ThemeVariant> Variants => new[] { Dark, Light }.OfType<ThemeVariant>();
}
