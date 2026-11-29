using System.Security.Claims;
using AgentSmith.Contracts.Models.Access;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;

namespace AgentSmith.Server.Services.Access;

/// <summary>
/// 2026-11-29-6a82: issues a personal access token to the signed-in person asking. The owner's role, group and
/// permission claim values are snapshotted from THIS bearer — the server cannot ask the directory later — which is
/// why expiry is required and bounded by <c>role_mapping.personal_token_max_days</c>. A token never mints a token.
/// </summary>
internal sealed class PersonalTokenIssuer(
    IPersonalTokenStore store, RoleMappingSource mapping, OwnPersonalTokens own, TimeProvider clock)
{
    private const int LabelLength = 191; // not a limit: the stored column's width (PersistenceLimits.IndexedString)

    public async Task<PersonalTokenIssue> IssueAsync(ClaimsPrincipal caller, PersonalTokenRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var current = mapping.Current();
        if (own.Refusal(caller) is { } refusal) return refusal;
        if (store.Unavailable is { } unavailable) return PersonalTokenIssue.Refused(StatusCodes.Status409Conflict, unavailable);
        if (Invalid(request, current.Mapping.PersonalTokenMaxDays) is { } invalid)
            return PersonalTokenIssue.Refused(StatusCodes.Status400BadRequest, invalid);
        var text = PersonalTokenText.Mint();
        var record = Snapshot(caller, current, text.Id, request);
        await store.AddAsync(record, text.Secret, ct);
        return new PersonalTokenIssue(text.Reveal(), PersonalTokenView.Of(record), StatusCodes.Status201Created, null);
    }

    private static string? Invalid(PersonalTokenRequest request, int maxDays)
    {
        if (string.IsNullOrWhiteSpace(request.Label)) return "A token needs a label, so its list says what it is for.";
        if (request.Label.Any(char.IsControl)) return "A label is one line of text, without control characters.";
        if (request.Label.Trim().Length > LabelLength) return $"A label is at most {LabelLength} characters, the width it is stored in.";
        if (request.Scope is null || !PersonalTokenScopes.All.ContainsKey(request.Scope))
            return $"A token's scope is one of {string.Join(", ", PersonalTokenScopes.All.Keys)}.";
        return request.Days >= 1 && request.Days <= maxDays ? null
            : $"A token lives 1 to {maxDays} days, and {request.Days} is outside that. role_mapping.personal_token_max_days "
              + "sets the bound, because a token carries its owner's directory groups as they were at creation, so a group "
              + "removal reaches it only when it expires or is revoked.";
    }

    private PersonalTokenRecord Snapshot(ClaimsPrincipal caller, ResolvedRoleMapping current, string id, PersonalTokenRequest request)
    {
        var now = clock.GetUtcNow();
        var subject = OwnPersonalTokens.SubjectOf(caller)!;
        return new PersonalTokenRecord(
            id, subject, caller.Identity?.Name ?? subject, request.Label!.Trim(), request.Scope!,
            current.Reader.RoleClaimValues(caller), current.Reader.GroupClaimValues(caller),
            [.. caller.FindAll(PermissionClaims.Type).Select(c => c.Value)],
            now, now.AddDays(request.Days), null, null, null, string.Empty);
    }
}
