using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Access;
using Microsoft.AspNetCore.Mvc;
using static AgentSmith.Server.Services.Config.ConfigStudioWriteGuard;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-11-29-6a82: personal access tokens. A person lists, creates and revokes their OWN under identity.read — the
/// one permission every signed-in caller holds, so a non-admin manages their tokens on the identity page. Every token
/// is listed and revoked under access.read and access.write. The secret is in the create answer and nowhere else.
/// </summary>
internal static class PersonalTokenEndpoints
{
    internal static WebApplication MapPersonalTokenEndpoints(this WebApplication app)
    {
        app.MapGet("/api/identity/tokens", async (HttpContext ctx, [FromServices] TokenAuthorityConfig auth,
                [FromServices] OwnPersonalTokens own, CancellationToken ct) =>
            auth.IsUsable ? Results.Ok(await own.ListAsync(ctx.User, ct)) : NoAuthority())
           .Needs(Permissions.IdentityRead);
        app.MapPost("/api/identity/tokens", async ([FromBody] PersonalTokenRequest request, HttpContext ctx,
                [FromServices] PersonalTokenIssuer issuer, CancellationToken ct) =>
            {
                ctx.Response.Headers.CacheControl = "no-store"; // the one answer carrying a secret
                return Answer(await issuer.IssueAsync(ctx.User, request, ct));
            })
           .Needs(Permissions.IdentityRead);
        app.MapDelete("/api/identity/tokens/{id}", async (string id, HttpContext ctx,
                [FromServices] OwnPersonalTokens own, CancellationToken ct) =>
            own.Refusal(ctx.User) is { } refusal ? Answer(refusal)
            : await own.RevokeAsync(ctx.User, id, Attribution(ctx).Actor, ct) ? Results.NoContent() : Unknown(id))
           .Needs(Permissions.IdentityRead);
        return app.MapAccessTokenRoutes();
    }

    private static WebApplication MapAccessTokenRoutes(this WebApplication app)
    {
        app.MapGet("/api/access/tokens", async ([FromServices] TokenAuthorityConfig auth,
                [FromServices] IPersonalTokenStore store, CancellationToken ct) =>
            auth.IsUsable ? Results.Ok((await store.AllAsync(ct)).Select(PersonalTokenView.Of).ToList()) : NoAuthority())
           .Needs(Permissions.AccessRead);
        app.MapDelete("/api/access/tokens/{id}", async (string id, HttpContext ctx, [FromServices] TokenAuthorityConfig auth,
                [FromServices] IPersonalTokenStore store, [FromServices] TimeProvider clock, CancellationToken ct) =>
            !auth.IsUsable ? NoAuthority()
            : ctx.User.PersonalTokenId() is not null ? TokenCannotRevoke()
            : await store.RevokeAsync(id, Attribution(ctx).Actor, clock.GetUtcNow(), ct) ? Results.NoContent() : Unknown(id))
           .Needs(Permissions.AccessWrite);
        return app;
    }

    private static IResult Answer(PersonalTokenIssue issue) => issue.Error is { } error
        ? Results.Json(new { error }, statusCode: issue.Status)
        : Results.Json(new { token = issue.Token, record = issue.Record }, statusCode: issue.Status);

    private static IResult TokenCannotRevoke() => Results.Json(
        new { error = "A personal access token cannot revoke tokens; sign in to manage them." }, statusCode: StatusCodes.Status403Forbidden);

    private static IResult NoAuthority() => Results.Conflict(new { error = OwnPersonalTokens.NoAuthority });

    private static IResult Unknown(string id) => Results.NotFound(new { error = $"No live token here is '{id}'." });
}
