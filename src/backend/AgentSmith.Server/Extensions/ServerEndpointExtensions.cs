using AgentSmith.Server.Hubs;
using AgentSmith.Server.Security;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// p0391a: the routing table, split into what is always there and what the dashboard
/// gate adds. Health and the webhook surface are unconditional — they are the channel
/// through which a degraded server reports itself, and nothing about them depends on a
/// database, a queue or a valid configuration.
/// <para>
/// p0506: run control is NOT one of those. cancel already 500s with the dashboard off
/// (its JobsBroadcaster lives only in AddDashboardApi), while answer and retry resolved
/// fine from the unconditional chain — so an unauthenticated caller could publish an
/// answer to a master blocked on a question and move a parked ticket back into a trigger
/// status. All three ride the dashboard gate now; that is a holding position until
/// p0503a gives each route the permission it needs.
/// </para>
/// </summary>
internal static class ServerEndpointExtensions
{
    internal static WebApplication MapServerEndpoints(this WebApplication app)
    {
        app.MapHealthEndpoints()
           .MapStartupFindingsEndpoints()
           // 2026-08-27-729e: the same surface asked calmly — what this installation runs,
           // rather than what is wrong with it.
           .MapInstallationIdentityEndpoints()
           // 2026-08-25-4530: unconditional for the findings route's reason — it explains
           // an installation whose dashboard cannot reach anything else.
           .MapAuthRequirementsEndpoints()
           .MapSlackEndpoints()
           .MapTeamsEndpoints()
           .MapWebhookEndpoints();
        return app;
    }

    internal static WebApplication MapDashboardApi(this WebApplication app)
    {
        app.UseCors(DashboardConstants.CorsPolicy);
        // 2026-11-29-6a82: a connection closes when its ticket expires — a personal token's, at the token's expiry.
        app.MapHub<JobsHub>("/hub/jobs", o => o.CloseOnAuthenticationExpiration = true).Needs(Permissions.RunsRead).InProject(ProjectFrom.Hub);
        app.MapRunControlEndpoints(); // p0506: cancel / answer
        app.MapRetryEndpoints(); // 2026-10-13-9a59n: retry after an infrastructure end
        app.MapSpecDialogEndpoints(); // 2026-09-15-9033: the dashboard's spec-dialog channel
        app.MapSpecDialogViewEndpoints(); // 2026-09-15-cb3e: what is on the dialog page
        app.MapSpecDialogSeriesEndpoints(); // 2026-11-19-1b72a: the head's Pause and Resume
        app.MapTicketConversationEndpoints(); // 8e51b: which conversation a ticket has
        app.MapSpecDialogDeletionEndpoints(); // 2026-09-18-7a05: a conversation the operator owns, gone
        app.MapSpecDialogResumeEndpoints(); // 2026-09-22-2a86: continued in the tab, by id rather than by a typed command
        app.MapSpecDialogImageEndpoints(); // 2026-09-20-3af8: what the operator is looking at
        app.MapSpecDialogReferenceEndpoints(); // 2026-10-01-283db: a website dropped into the conversation
        app.MapSpecDialogUploadDeletionEndpoints(); // 2026-10-08-e8b9g: one upload taken back out
        app.MapSpecDialogReferenceFileEndpoints(); // 2026-10-09-86e1: the files inside the uploads
        app.MapSpecDialogMockEndpoints(); // 2026-10-13-8762r: the design partner's mock versions
        app.MapRunQueryEndpoints();
        app.MapPullRequestQueryEndpoints(); // p0347: the Pull Requests page read surface
        app.MapTicketQueryEndpoints(); // 2026-10-13-9a59a: the ticket page read surface
        app.MapSeriesRunEndpoints(); // 2026-11-23-31dcb: the series list and page
        app.MapAdminHoldEndpoints(); // 2026-11-23-31dci: System → Needs attention
        app.MapAdminReadEndpoints(); // 2026-11-29-c7c2d: the admin's raw and state reads
        app.MapAdminRepairEndpoints(); // 2026-11-29-c7c2f: repairs and config changes, previewed then confirmed
        app.MapMcpEndpoints(); // 2026-11-29-c7c2b: an agent reads what the dashboard shows
        app.MapPocEndpoints(); // 2026-11-23-933da: the PoCs list behind the pocs switch
        app.MapTicketApprovalPreviewEndpoints(); // 2026-10-13-9a59l: what approving would do
        app.MapTicketDeriveSpecsEndpoints(); // 2026-10-26-bdd0e: derive a ticket's specs without an attempt
        app.MapRunDeletionEndpoints(); // p0337: dashboard run cleanup (destructive, UI-API-gated)
        app.MapCriteriaMetEndpoints();
        app.MapDeliveryEndpoints(); // 2026-10-25-0099b: a period of ticket work
        app.MapCatalogEndpoints();
        app.MapConfigQueryEndpoints();
        app.MapConfigStudioEndpoints(); // p0345: config studio CRUD + audit/revert
        app.MapThemeEndpoints(); // 2026-12-03-2ab4b: the installation theme, read before sign-in
        app.MapThemeReadEndpoints(); // 2026-12-03-2ab4d: a theme drafted from screenshots in a run
        app.MapProjectInitEndpoints(); // p0489: start init-project for a configured project
        app.MapDeploymentEndpoints(); // 2026-11-18-3863c: deploy a context to an environment
        app.MapDeploymentsPageEndpoints(); // 2026-11-23-8df6a: merged pull requests and deploy runs
        app.MapProjectBootstrapEndpoints(); // 2026-10-13-0b82c: is each repository bootstrapped
        app.MapDiagnosticsEndpoints();
        app.MapIdentityEndpoints(); // p0503d: what this caller's token carried
        app.MapPersonalTokenEndpoints(); // 2026-11-29-6a82: own tokens on the identity page, every token under Access
        app.MapAccessEndpoints(); // 2026-08-26-7a51: who may do what — people, groups, roles, claims
        app.MapDataArchiveEndpoints(); // 2026-08-28-3793: the whole database, out and back in
        app.UseSwagger(o => o.RouteTemplate = "api/openapi/{documentName}.json");
        app.MapGet("/api/openapi.json", () => Results.Redirect("/api/openapi/v1.json", permanent: false))
           .ExcludeFromDescription()
           .Anonymous("the document that describes the routes is read before a caller has a token");
        return app;
    }
}
