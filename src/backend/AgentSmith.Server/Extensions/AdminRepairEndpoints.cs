using System.Security.Claims;
using AgentSmith.Application.Services.Admin.Repairs;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Repairs;
using AgentSmith.Domain.Exceptions;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Admin.Config;
using AgentSmith.Server.Services.Admin.Repairs;
using Microsoft.AspNetCore.Mvc;
using static AgentSmith.Server.Services.Config.ConfigStudioWriteGuard;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-11-29-c7c2f: an admin's repairs and configuration changes. The first call answers 409 with the preview — what
/// would change — and the digest of the state it read; the same call carrying that digest starts the run, which reads
/// the state again and acts only when the digest still matches. The route previews and starts runs; it writes nothing.
/// </summary>
internal static class AdminRepairEndpoints
{
    internal sealed record RepairBody(
        string? Project, string? TicketId, string? SeriesId, string? SessionId, IReadOnlyList<int>? Entries,
        string? Reason, string? Digest);

    internal sealed record ConfigChangesBody(IReadOnlyList<ConfigChangeItem>? Changes, string? Digest);

    internal static WebApplication MapAdminRepairEndpoints(this WebApplication app)
    {
        app.MapPost("/api/admin/repairs/{kind}", (Delegate)RepairAsync).Needs(Permissions.AdminRepair);
        app.MapPost("/api/admin/config-changes", (Delegate)ChangeConfigAsync).Needs(Permissions.AdminRepair, Permissions.ConfigWrite);
        return app;
    }

    internal static async Task<IResult> RepairAsync(
        string kind, [FromBody] RepairBody body, HttpContext ctx, [FromServices] RepairPlanner planner,
        [FromServices] IRepairRun runs, CancellationToken cancellationToken)
    {
        if (!RepairKinds.All.Contains(kind, StringComparer.Ordinal))
            return Results.NotFound(new { error = $"'{kind}' is no repair; the repairs are {string.Join(", ", RepairKinds.All)}." });
        if (string.IsNullOrWhiteSpace(body.Reason))
            return Results.BadRequest(new { error = "A repair names its reason; the run records it." });
        var target = new RepairTarget(body.Project, body.TicketId, body.SeriesId, body.SessionId, body.Entries);
        if (string.IsNullOrWhiteSpace(body.Digest)) return Answer(await planner.PreviewAsync(kind, target, cancellationToken), null);
        var answer = await runs.RunAsync(new RepairRequest(kind, target, body.Reason.Trim(), Attribution(ctx).Actor, body.Digest.Trim()));
        return Answer(answer.Report, answer.RunId);
    }

    internal static async Task<IResult> ChangeConfigAsync(
        [FromBody] ConfigChangesBody body, ClaimsPrincipal user, HttpContext ctx, [FromServices] ConfigChangePreview preview,
        [FromServices] IConfigApplyRun apply, [FromServices] DialogMessageScope scope, CancellationToken cancellationToken)
    {
        if (body.Changes is not { Count: > 0 } changes)
            return Results.BadRequest(new { error = "A configuration change names its changes." });
        var mayWriteSecrets = scope.MayWriteSecrets(user);
        if (ConfigChangePreview.TouchesSecrets(changes) && !mayWriteSecrets)
            return Results.Json(new { error = $"A change touching a secret needs {Permissions.SecretsWrite} as well." },
                statusCode: StatusCodes.Status403Forbidden);
        IReadOnlyList<ConfigChangeItem> items;
        RepairPreview read;
        try { (items, read) = await preview.ReadAsync(changes, cancellationToken); }
        catch (Exception ex) when (ex is ConfigurationException or System.Text.Json.JsonException)
        {
            return Results.BadRequest(new { error = ex.Message });
        }
        if (!string.Equals(body.Digest?.Trim(), read.Digest, StringComparison.Ordinal))
            return Conflict(string.IsNullOrWhiteSpace(body.Digest)
                ? "Confirm with the digest to apply." : "The configuration moved since the digest was taken; nothing was applied. This is the new preview.", read, null);
        var report = await apply.RunAsync(new ConfigChangeOutcome(items), Attribution(ctx).Actor, mayWriteSecrets);
        return report.Applied ? Results.Ok(new { line = report.Line }) : Results.UnprocessableEntity(new { error = report.Line });
    }

    private static IResult Answer(RepairReport report, string? runId) => report switch
    {
        { Acted: true } => Results.Ok(new { line = report.Line, runId }),
        { Preview: { } preview } => Conflict(report.Line, preview, runId),
        _ => Results.UnprocessableEntity(new { error = report.Line, runId }),
    };

    private static IResult Conflict(string line, RepairPreview preview, string? runId) =>
        Results.Conflict(new { line, preview = new { preview.Kind, preview.Changes, preview.Digest }, runId });
}
