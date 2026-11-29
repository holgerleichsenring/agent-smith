using System.Security.Claims;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;

namespace AgentSmith.Server.Services.Access;

/// <summary>
/// 2026-11-29-6a82: a person's own tokens — listed and revoked by their owner subject, the real <c>sub</c>. Creating
/// and revoking need a signed-in bearer: a token that could mint or manage tokens would outlive its own expiry.
/// </summary>
internal sealed class OwnPersonalTokens(TokenAuthorityConfig auth, IPersonalTokenStore store, TimeProvider clock)
{
    private const string SubjectClaim = "sub";

    /// <summary>Who owns tokens: the real sub, else the name claim's value; null for an anonymous caller.</summary>
    internal static string? SubjectOf(ClaimsPrincipal caller) =>
        caller.Identity?.IsAuthenticated == true ? caller.FindFirst(SubjectClaim)?.Value ?? caller.Identity.Name : null;

    /// <summary>Why this caller may not manage personal tokens, or null when they may.</summary>
    public PersonalTokenIssue? Refusal(ClaimsPrincipal caller)
    {
        if (!auth.IsUsable) return PersonalTokenIssue.Refused(StatusCodes.Status409Conflict, NoAuthority);
        if (SubjectOf(caller) is null)
            return PersonalTokenIssue.Refused(StatusCodes.Status401Unauthorized, "Sign in: a token is issued to a signed-in person.");
        return caller.PersonalTokenId() is null ? null : PersonalTokenIssue.Refused(StatusCodes.Status403Forbidden,
            "A personal access token cannot create or revoke tokens; sign in to manage them.");
    }

    public async Task<IReadOnlyList<PersonalTokenView>> ListAsync(ClaimsPrincipal caller, CancellationToken ct)
    {
        var subject = SubjectOf(caller);
        return [.. (await store.AllAsync(ct)).Where(t => t.OwnerSubject == subject).Select(PersonalTokenView.Of)];
    }

    /// <summary>Revokes one of the caller's own tokens; false when none of theirs carries the id.</summary>
    public async Task<bool> RevokeAsync(ClaimsPrincipal caller, string id, string by, CancellationToken ct) =>
        await store.FindAsync(id, ct) is { } record && record.OwnerSubject == SubjectOf(caller)
        && await store.RevokeAsync(id, by, clock.GetUtcNow(), ct);

    internal const string NoAuthority = "This server has no token authority configured, so nothing signs in and no route "
        + "refuses: every route answers without a token, and a client connects with no header. A personal token would "
        + "have no owner to stand for.";
}
