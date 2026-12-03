namespace AgentSmith.Infrastructure.Core.Services.Configuration.Theme;

/// <summary>
/// 2026-12-03-2ab4b: the colours a theme cannot set — the four states (a state reads the same on every installation)
/// and app-directory, a categorical hue. Copied from the repo's DESIGN.md, dark and light (2026-12-03-2ab4a);
/// ThemeStatesTests holds this copy equal to it.
/// </summary>
public static class ThemeStates
{
    public const string Needs = "app-needs";
    public const string Proven = "app-proven";
    public const string Stopped = "app-stopped";
    public const string Person = "app-person";
    public const string Directory = "app-directory";

    /// <summary>The four state colours, each checked at 3:1 on the variant's ground.</summary>
    public static readonly IReadOnlyList<string> States = [Needs, Proven, Stopped, Person];

    public static readonly IReadOnlyDictionary<string, string> Dark = new Dictionary<string, string>
    {
        [Needs] = "#e5b450", [Person] = "#7ab8ff", [Proven] = "#5fbf8a", [Stopped] = "#ef7b6c", [Directory] = "#b4a5f5",
    };

    public static readonly IReadOnlyDictionary<string, string> Light = new Dictionary<string, string>
    {
        [Needs] = "#946200", [Person] = "#1f5fbf", [Proven] = "#18773a", [Stopped] = "#bf3020", [Directory] = "#6e52cc",
    };
}
