using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Admin.Read;
using Microsoft.AspNetCore.Mvc;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-11-29-c7c2d: the admin's raw reads over HTTP — runs, their model calls and events, and this replica's health —
/// over the admin assistant's own readers, paged by the same parameters. admin.assistant is global-only, so no route
/// declares a project. Every answer is masked by <see cref="AdminReadMask"/> and never cut: a page is bounded by its
/// limit, under dialogue.admin_read_limit. The state reads are <see cref="AdminStateEndpoints"/>.
/// </summary>
internal static class AdminReadEndpoints
{
    private const string JsonType = "application/json";

    internal static WebApplication MapAdminReadEndpoints(this WebApplication app)
    {
        app.MapGet("/api/admin/runs", ListRunsAsync).Needs(Permissions.AdminAssistant);
        app.MapGet("/api/admin/runs/{runId}", ReadRunAsync).Needs(Permissions.AdminAssistant);
        app.MapGet("/api/admin/runs/{runId}/calls", ReadCallsAsync).Needs(Permissions.AdminAssistant);
        app.MapGet("/api/admin/runs/{runId}/events", ReadEventsAsync).Needs(Permissions.AdminAssistant);
        app.MapGet("/api/admin/health", ReadHealth).Needs(Permissions.AdminAssistant);
        return app.MapAdminStateEndpoints();
    }

    /// <summary>A masked JSON answer, or a 404 naming what was not found.</summary>
    internal static IResult Answer(AdminReadMask mask, object? value, string missing) =>
        value is null
            ? Results.Text(missing, "text/plain", statusCode: StatusCodes.Status404NotFound)
            : Results.Text(mask.Json(value), JsonType);

    internal static async Task<IResult> ListRunsAsync(
        string? project, string? status, [FromQuery(Name = "before_id")] string? beforeId, int? limit,
        AdminRunTools runs, AdminReadMask mask, CancellationToken cancellationToken) =>
        Answer(mask, await runs.ListAsync(project, status, beforeId, limit, cancellationToken), string.Empty);

    internal static async Task<IResult> ReadRunAsync(
        string runId, AdminRunTools runs, AdminReadMask mask, CancellationToken cancellationToken) =>
        Answer(mask, await runs.ReadAsync(runId, cancellationToken), NoRun(runId));

    internal static async Task<IResult> ReadCallsAsync(
        string runId, [FromQuery(Name = "after_id")] long? afterId, int? limit,
        AdminRunTools runs, AdminCallTools calls, AdminReadMask mask, CancellationToken cancellationToken)
    {
        if (!await runs.ExistsAsync(runId, cancellationToken)) return Answer(mask, null, NoRun(runId));
        return Answer(mask, await calls.ReadAsync(runId, afterId, limit, cancellationToken), NoRun(runId));
    }

    internal static async Task<IResult> ReadEventsAsync(
        string runId, string? type, int? step, [FromQuery(Name = "after_seq")] long? afterSeq, int? limit,
        AdminRunTools runs, AdminEventTools events, AdminReadMask mask, CancellationToken cancellationToken)
    {
        if (!await runs.ExistsAsync(runId, cancellationToken)) return Answer(mask, null, NoRun(runId));
        return Answer(mask, await events.ReadAsync(runId, type, step, afterSeq, limit, cancellationToken), NoRun(runId));
    }

    internal static IResult ReadHealth(AdminHealthTools health, AdminReadMask mask) => Answer(mask, health.Read(), string.Empty);

    private static string NoRun(string runId) => $"No run with id '{runId}'.";
}
