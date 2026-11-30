namespace AgentSmith.Application.Services.Prompts;

/// <summary>
/// 2026-11-30-de1ee: the comments head themselves "codeably —" (the completed-run summary "codeably - "). The name is
/// also the word people type — the comment command, the assignee, the product in a sentence — so it counts only where
/// our heading stands: at the start of a line or right after its markup ('#', '*', a tag's '>', an entity's ';').
/// "/codeably — rework this", "@codeably — please" and "thanks codeably - the export" are a person's.
/// </summary>
internal static class OwnCommentHeading
{
    private static readonly string[] Headings = ["codeably —", "codeably &#8212;", "codeably - "];

    public static bool IsIn(string? body) => body is not null && Headings.Any(heading => Heads(body, heading));

    private static bool Heads(string body, string heading)
    {
        for (var at = body.IndexOf(heading, StringComparison.OrdinalIgnoreCase); at >= 0;
             at = body.IndexOf(heading, at + 1, StringComparison.OrdinalIgnoreCase))
            if (OpensALine(body, at)) return true;
        return false;
    }

    private static bool OpensALine(string body, int at)
    {
        var before = at - 1;
        while (before >= 0 && body[before] is ' ' or '\t') before--;
        return before < 0 || body[before] is '\n' or '\r' or '#' or '*' or '>' or ';';
    }
}
