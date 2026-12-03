using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Theme;

/// <summary>
/// 2026-12-03-2ab4b: one variant out of the colors block. A variant none of whose required keys is written is absent;
/// one with some of them is partial, and its problem names the missing keys. Every written theme key must be #rrggbb.
/// </summary>
public static class ThemeVariantReader
{
    public static (ThemeVariant? Variant, IReadOnlyList<string> Problems) Read(
        string name, IReadOnlyDictionary<string, string> colors)
    {
        var shape = new ThemeVariant(name, new Dictionary<string, string>());
        var present = ThemeTokenNames.Required.Where(token => colors.ContainsKey(shape.KeyOf(token))).ToList();
        if (present.Count == 0) return (null, []);
        var missing = ThemeTokenNames.Required.Except(present).Select(shape.KeyOf).ToList();
        List<string> problems = missing.Count == 0 ? [] :
            [$"{ThemeConfig.DesignMdKey}: the {name} variant is missing colors {string.Join(", ", missing)}"];
        var written = ThemeTokenNames.Required.Concat(ThemeTokenNames.Optional)
            .Where(token => colors.ContainsKey(shape.KeyOf(token)))
            .ToDictionary(token => token, token => colors[shape.KeyOf(token)], StringComparer.Ordinal);
        problems.AddRange(written.Where(pair => HexColor.Parse(pair.Value) is null).Select(pair =>
            $"{ThemeConfig.DesignMdKey}: colors {shape.KeyOf(pair.Key)} is '{pair.Value}'; a theme colour is #rrggbb"));
        return problems.Count > 0 ? (null, problems) : (Resolve(name, written), []);
    }

    private static ThemeVariant Resolve(string name, Dictionary<string, string> written)
    {
        var colors = ThemeDerivation.Complete(written.ToDictionary(
            pair => pair.Key, pair => HexColor.Parse(pair.Value)!.Value.ToString(), StringComparer.Ordinal));
        foreach (var (token, value) in name == ThemeVariant.Light ? ThemeStates.Light : ThemeStates.Dark)
            colors[token] = value;
        return new ThemeVariant(name, colors);
    }
}
