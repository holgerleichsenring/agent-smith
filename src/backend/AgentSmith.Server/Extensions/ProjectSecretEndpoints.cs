using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Config;
using AgentSmith.Server.Services.ProjectSecrets;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-11-30-9f35a: a project's own secret values — read under secrets.read and written under secrets.write in the
/// project, held globally or through a binding of it. GET answers names, setters and times; PUT starts a project-secrets
/// run and answers its line. No answer carries a value; 404 when no such project has a config row.
/// </summary>
internal static class ProjectSecretEndpoints
{
    internal static WebApplication MapProjectSecretEndpoints(this WebApplication app)
    {
        app.MapGet("/api/projects/{name}/secrets", ReadAsync)
            .Needs(Permissions.SecretsRead).InProject(ProjectFrom.Route("name"));
        app.MapPut("/api/projects/{name}/secrets", WriteAsync)
            .Needs(Permissions.SecretsWrite).InProject(ProjectFrom.Route("name"));
        return app;
    }

    internal static async Task<IResult> ReadAsync(string name, ProjectSecretReader reader, CancellationToken cancellationToken) =>
        await reader.ReadAsync(name, cancellationToken) is { } view ? Results.Ok(view) : Results.NotFound();

    internal static async Task<IResult> WriteAsync(
        string name, ProjectSecretsRequest? request, HttpContext context, ProjectSecretEntries entries,
        ProjectSecretLauncher launcher, CancellationToken cancellationToken)
    {
        var person = ConfigStudioWriteGuard.Attribution(context).Actor;
        var (answer, refusal) = await launcher.RunAsync(name, entries.Of(request), person, cancellationToken);
        return answer is not null ? Results.Ok(answer) : refusal!.Answer();
    }
}
