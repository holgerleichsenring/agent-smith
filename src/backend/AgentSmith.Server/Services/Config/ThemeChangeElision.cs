namespace AgentSmith.Server.Services.Config;

/// <summary>
/// 2026-12-03-2ab4b: a theme change in the Changes view without its payload — the logo as its size, DESIGN.md as line
/// counts. A logo is kilobytes of base64 and a DESIGN.md hundreds of lines; neither belongs in an audit row.
/// </summary>
public static class ThemeChangeElision
{
    public static ConfigChangeFieldView Elide(ConfigChangeFieldView field)
    {
        var (before, after) = (Present(field.Before), Present(field.After));
        return field.Field.ToLowerInvariant() switch
        {
            "logo" => field with { Before = Size(before), After = after is null ? null : $"changed ({Size(after)})" },
            "designmd" => field with { Before = Lines(before), After = after is null ? null : Changed(before, after) },
            _ => field,
        };
    }

    // The diff renders a JSON null as the text "null".
    private static string? Present(string? value) => value is null or "null" or "" ? null : value;

    private static string? Size(string? base64) =>
        string.IsNullOrEmpty(base64) ? null : $"{(base64.Length * 3 / 4 + 1023) / 1024} KB";

    private static string? Lines(string? text) =>
        string.IsNullOrEmpty(text) ? null : $"{Split(text).Length} lines";

    private static string Changed(string? before, string after)
    {
        var (old, now) = (Split(before ?? string.Empty).ToList(), Split(after).ToList());
        var common = Common(old, now);
        return $"changed (+{now.Count - common} -{old.Count - common} lines, {now.Count} lines)";
    }

    // The lines both sides share, counted as a multiset: a moved line is neither added nor removed.
    private static int Common(List<string> old, List<string> now)
    {
        var pool = old.GroupBy(line => line).ToDictionary(group => group.Key, group => group.Count());
        return now.Count(line => pool.TryGetValue(line, out var left) && left > 0 && (pool[line] = left - 1) >= 0);
    }

    private static string[] Split(string text) => text.Length == 0 ? [] : text.Replace("\r\n", "\n").Split('\n');
}
