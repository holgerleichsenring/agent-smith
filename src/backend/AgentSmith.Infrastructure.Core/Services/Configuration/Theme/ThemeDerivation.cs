using N = AgentSmith.Infrastructure.Core.Services.Configuration.Theme.ThemeTokenNames;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Theme;

/// <summary>
/// 2026-12-03-2ab4b: the optional tokens a theme left out, derived from the ones it wrote — the same mixes the
/// dashboard's own palette is built of, so a theme of the nine required colours still reaches every surface.
/// </summary>
public static class ThemeDerivation
{
    /// <summary>Fills every absent optional token of <paramref name="colors"/>, which holds every required one.</summary>
    public static Dictionary<string, string> Complete(IReadOnlyDictionary<string, string> colors)
    {
        var all = new Dictionary<string, string>(colors, StringComparer.Ordinal);
        HexColor Of(string token) => HexColor.Parse(all[token])!.Value;
        all.TryAdd(N.Raised, Of(N.Text).Mix(3, Of(N.Panel)).ToString());
        all.TryAdd(N.Hover, Of(N.Text).Mix(8, Of(N.Panel)).ToString());
        all.TryAdd(N.LineStrong, Of(N.Text).Mix(10, Of(N.Line)).ToString());
        all.TryAdd(N.Faint, all[N.Mute]);
        all.TryAdd(N.Bright, all[N.Text]);
        all.TryAdd(N.OnBright, all[N.Ground]);
        return all;
    }
}
