using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Theme;
using Microsoft.AspNetCore.Mvc;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-03-2ab4d: screenshots in, a theme-read run started. The admin agent is asked first, then the upload is read
/// within its bound; the route answers 202 with the run id before the run has called any model, and the page follows
/// the run's ThemeDraftRead event. Nothing is saved — the operator saves the draft through the settings PUT.
/// </summary>
internal static class ThemeReadEndpoints
{
    internal static WebApplication MapThemeReadEndpoints(this WebApplication app)
    {
        app.MapPost("/api/config/theme/read", (Delegate)ReadAsync).Needs(Permissions.ConfigWrite);
        return app;
    }

    /// <summary>The body is never bound: <see cref="ThemeReadBody"/> bounds it before it is read.</summary>
    internal static async Task<IResult> ReadAsync(
        HttpContext http, [FromServices] ThemeReadAgent agent, [FromServices] ThemeReadBody body,
        [FromServices] ThemeReadRun run, CancellationToken cancellationToken)
    {
        if (agent.Refusal() is { } noAgent) return Results.BadRequest(noAgent);
        var upload = await body.ReadAsync(http, cancellationToken);
        if (upload.Refusal is { } why) return Results.BadRequest(why);
        return Results.Json(new { runId = run.Start(upload.Images) }, statusCode: StatusCodes.Status202Accepted);
    }
}
