using System.Security.Claims;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Admin.Read;
using AgentSmith.Server.Services.SpecDialog;
using static AgentSmith.Server.Extensions.AdminReadEndpoints;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-11-29-c7c2d: the admin's reads of the installation's state — the leases, the capacity queue, a series run's
/// stored record, any conversation's transcript (each read recorded first) and a pull request's live host state. All
/// need admin.assistant; the live read calls the host with the installation's credentials, so it needs
/// diagnostics.probe as well.
/// </summary>
internal static class AdminStateEndpoints
{
    internal static WebApplication MapAdminStateEndpoints(this WebApplication app)
    {
        app.MapGet("/api/admin/active-runs", ReadLeasesAsync).Needs(Permissions.AdminAssistant);
        app.MapGet("/api/admin/capacity-queue", ReadQueueAsync).Needs(Permissions.AdminAssistant);
        app.MapGet("/api/admin/series-runs/{id}/record", ReadSeriesRecordAsync).Needs(Permissions.AdminAssistant);
        app.MapGet("/api/admin/conversations/{sessionId}/transcript", ReadTranscriptAsync).Needs(Permissions.AdminAssistant);
        app.MapGet("/api/admin/pull-requests/live", ReadLivePullRequestAsync)
           .Needs(Permissions.AdminAssistant, Permissions.DiagnosticsProbe);
        return app;
    }

    internal static async Task<IResult> ReadLeasesAsync(
        AdminLeaseReader leases, AdminReadMask mask, CancellationToken cancellationToken) =>
        Answer(mask, await leases.ReadAsync(cancellationToken), string.Empty);

    internal static async Task<IResult> ReadQueueAsync(
        AdminQueueReader queue, AdminReadMask mask, CancellationToken cancellationToken) =>
        Answer(mask, await queue.ReadAsync(cancellationToken), string.Empty);

    internal static async Task<IResult> ReadSeriesRecordAsync(
        string id, AdminSeriesRecordReader records, AdminReadMask mask, CancellationToken cancellationToken) =>
        Answer(mask, await records.ReadAsync(id, cancellationToken), $"No series run with id '{id}'.");

    // The read is recorded under the reader's principal and name before the transcript is answered; a failed record refuses it.
    internal static async Task<IResult> ReadTranscriptAsync(
        string sessionId, ClaimsPrincipal user, AdminTranscriptReader transcripts, AdminReadMask mask,
        CancellationToken cancellationToken)
    {
        var read = await transcripts.ReadAsync(sessionId, SpecDialogOwnership.PrincipalOf(user), DisplayName.Of(user), cancellationToken);
        return Answer(mask, read, $"No conversation with session id '{sessionId}'.");
    }

    internal static async Task<IResult> ReadLivePullRequestAsync(
        string project, string repo, string url, LivePullRequestReader live, AdminReadMask mask,
        CancellationToken cancellationToken)
    {
        var answer = await live.ReadAsync(project, repo, url, cancellationToken);
        return answer.View is { } view
            ? Answer(mask, view, string.Empty)
            : Results.Text(mask.Apply(answer.Reason ?? string.Empty), "text/plain", statusCode: answer.Status);
    }
}
