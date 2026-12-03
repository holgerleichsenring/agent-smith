using System.Text;
using System.Text.RegularExpressions;
using AgentSmith.Tests.Architecture;

namespace AgentSmith.Tests.Configuration.Theme;

/// <summary>2026-12-03-2ab4b: DESIGN.md texts for the theme tests — the repo's own, and ones built from colour maps.</summary>
internal static class ThemeSamples
{
    /// <summary>The nine required dark tokens, legible: the repo's own dark values.</summary>
    public static Dictionary<string, string> Dark() => new()
    {
        ["app-ground"] = "#0f0f10", ["app-side"] = "#131314", ["app-panel"] = "#161618", ["app-line"] = "#222225",
        ["app-text"] = "#ececec", ["app-text-soft"] = "#b4b4b8", ["app-mute"] = "#8c8c93", ["app-brand"] = "#ff7a3d",
        ["app-on-brand"] = "#090c12",
    };

    /// <summary>The nine required light tokens, legible, keyed by their dark names: the repo's own light values.</summary>
    public static Dictionary<string, string> Light() => new()
    {
        ["app-ground"] = "#fbfaf8", ["app-side"] = "#f3f2ee", ["app-panel"] = "#ffffff", ["app-line"] = "#e2dfd8",
        ["app-text"] = "#1c1b19", ["app-text-soft"] = "#47453f", ["app-mute"] = "#646159", ["app-brand"] = "#c84a12",
        ["app-on-brand"] = "#ffffff",
    };

    /// <summary>A DESIGN.md whose colors block holds <paramref name="dark"/> as written and <paramref name="light"/> with -light keys.</summary>
    public static string Design(IReadOnlyDictionary<string, string>? dark = null, IReadOnlyDictionary<string, string>? light = null)
    {
        var text = new StringBuilder("---\nname: sample\ncolors:\n  primary: \"#22c55e\"\n");
        foreach (var (key, value) in dark ?? new Dictionary<string, string>()) text.Append($"  {key}: \"{value}\"\n");
        foreach (var (key, value) in light ?? new Dictionary<string, string>()) text.Append($"  {key}-light: \"{value}\"\n");
        return text.Append("---\n\n# Sample\n\nProse the theme ignores.\n").ToString();
    }

    public static string RepoDesignMd() => File.ReadAllText(Path.Combine(ArchitectureSources.RepositoryRoot, "DESIGN.md"));

    /// <summary>globals.css's app-* colours of one variant: the @theme block (dark) or the light block.</summary>
    public static Dictionary<string, string> GlobalsCss(string variant)
    {
        var css = File.ReadAllText(Path.Combine(ArchitectureSources.RepositoryRoot, "src", "dashboard", "src", "app", "globals.css"));
        var start = css.IndexOf(variant == "dark" ? "@theme static" : ":root[data-appearance=\"light\"]", StringComparison.Ordinal);
        var open = css.IndexOf('{', start);
        var body = css[(open + 1)..css.IndexOf("\n}", open, StringComparison.Ordinal)];
        return Regex.Matches(body, @"--color-(app-[a-z-]+):\s*(#[0-9a-f]{6});")
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
    }
}
