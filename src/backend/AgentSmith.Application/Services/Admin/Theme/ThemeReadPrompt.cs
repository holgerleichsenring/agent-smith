namespace AgentSmith.Application.Services.Admin.Theme;

/// <summary>
/// 2026-12-03-2ab4d: what the theme read asks the admin agent — the frontmatter keys of an installation theme
/// (2026-12-03-2ab4b) and the shape of the answer, a whole DESIGN.md. The retry quotes the theme rule's problems.
/// </summary>
public static class ThemeReadPrompt
{
    public const string System = """
        You read screenshots of a user interface and write the DESIGN.md that themes a dashboard to look like it.
        Answer with the file only: a YAML frontmatter between two '---' lines, then a short prose of what you saw. No code fence.

        The frontmatter's `colors:` block holds the dashboard's tokens as "#rrggbb" strings:
        - required: app-ground (page background), app-side (sidebar background), app-panel (cards and panels),
          app-line (borders), app-text (body text), app-text-soft (secondary text), app-mute (muted text, labels),
          app-brand (the accent: primary buttons, active items), app-on-brand (text on app-brand);
        - optional: app-raised, app-hover, app-line-strong, app-faint, app-bright, app-on-bright.
        First judge the page background: light (white, pale grey) or dark. Write the variant the screenshots show: the
        keys as named for a dark UI, the same keys with the suffix -light (app-ground-light, app-brand-light, ...) for a
        light UI — a white page is written only in the -light keys. Screenshots that show both may fill both variants.
        Optional: `typography: { body-sm: { fontFamily: "<font stack>" } }` naming the font family the UI uses, and
        `rounded: { md: "<n>px" }` for the corner radius of cards and buttons.

        Pick colours from the screenshots, then keep them legible (WCAG 2.1): app-text on app-ground, app-mute on
        app-panel, app-on-brand on app-brand, app-text-soft and app-mute on app-side at 4.5:1 or more; app-brand on
        app-ground at 3:1 or more. Where a sampled colour misses its ratio, move it the least that reaches it.
        """;

    public const string Request = "Write the theme DESIGN.md for the UI in these screenshots.";

    /// <summary>The second ask, in the same conversation: the theme rule's problems, quoted one per line.</summary>
    public static string Retry(IReadOnlyList<string> problems) =>
        "The theme check refused that DESIGN.md:\n"
        + string.Join("\n", problems.Select(p => $"> {p}"))
        + "\nAnswer with the whole corrected DESIGN.md, the file only.";
}
