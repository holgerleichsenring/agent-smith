using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Events;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-11-29-c7c2a: a run's rendered documents — result, plan, spec and analysis — read over one route the
/// dashboard and the MCP servers share. Each name reads through the reader the hub used before, so what comes
/// back and how long the store keeps it are unchanged. No document, or a name that is none of the four, is a 404.
/// </summary>
internal static class RunDocumentEndpoints
{
    private const string MarkdownContentType = "text/markdown; charset=utf-8";

    internal static WebApplication MapRunDocumentEndpoints(this WebApplication app)
    {
        app.MapGet("/api/runs/{runId}/documents/{name}", GetDocumentAsync)
           .Needs(Permissions.RunsRead).InProject(ProjectFrom.Run);
        return app;
    }

    private static async Task<IResult> GetDocumentAsync(
        string runId, string name, RunDocumentReader documents, CancellationToken cancellationToken) =>
        await documents.ReadAsync(runId, name, cancellationToken) is { } markdown
            ? Results.Text(markdown, MarkdownContentType)
            : Results.NotFound();
}
