using System.Text.Json;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Core.Services.Configuration.Studio;
using AgentSmith.Infrastructure.Core.Services.Configuration.Theme;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Theme;
using Microsoft.AspNetCore.Mvc;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-03-2ab4b: the installation's theme. The two reads are anonymous because the shell renders before anyone
/// signs in; they answer the resolved colours and the logo, never the DESIGN.md. Both carry the theme's version as
/// ETag with no-cache, so a repeat costs a 304. The check judges a draft by the rule a save runs, saving nothing.
/// </summary>
internal static class ThemeEndpoints
{
    internal static WebApplication MapThemeEndpoints(this WebApplication app)
    {
        app.MapGet("/api/theme", (HttpContext http, [FromServices] InstallationThemeReader reader) =>
        {
            var answer = ResolvedThemeComposer.Compose(reader.Current());
            return Revalidated(http, answer.Version, () => Results.Ok(answer));
        }).Anonymous("the shell renders the installation's look before anyone signs in");

        app.MapGet("/api/theme/logo", (HttpContext http, [FromServices] InstallationThemeReader reader) =>
        {
            var theme = reader.Current();
            if (theme is null || !theme.IsActive() || ThemeLogo.Of(theme) is not { } logo) return Results.NotFound();
            http.Response.Headers.XContentTypeOptions = "nosniff";
            http.Response.Headers.ContentSecurityPolicy = "sandbox";
            return Revalidated(http, ThemeVersion.Of(theme), () => Results.File(logo.Bytes, logo.MediaType));
        }).Anonymous("the shell shows the installation's logo before anyone signs in");

        app.MapPost("/api/config/settings/theme/check", ([FromBody] JsonElement doc) =>
        {
            ThemeConfig? draft;
            try { draft = doc.Deserialize<ThemeConfig>(new ConfigDocJson().Options); }
            catch (JsonException ex) { return Results.BadRequest(new { error = $"Invalid 'theme' draft: {ex.Message}" }); }
            return draft is null
                ? Results.BadRequest(new { error = "The 'theme' draft is empty." })
                : Results.Ok(new { problems = ThemeRule.Problems(draft) });
        }).Needs(Permissions.ConfigRead);
        return app;
    }

    private static IResult Revalidated(HttpContext http, string? version, Func<IResult> answer)
    {
        http.Response.Headers.CacheControl = "no-cache";
        if (version is null) return answer();
        var tag = $"\"{version}\"";
        http.Response.Headers.ETag = tag;
        return http.Request.Headers.IfNoneMatch.Contains(tag) ? Results.StatusCode(StatusCodes.Status304NotModified) : answer();
    }
}
