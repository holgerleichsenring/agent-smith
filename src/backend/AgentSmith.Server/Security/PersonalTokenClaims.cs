using System.Security.Claims;

namespace AgentSmith.Server.Security;

/// <summary>
/// 2026-11-29-6a82: how a principal says it came from a personal access token. Read only off an identity whose
/// authentication type is the token scheme's, which only <see cref="PersonalTokenHandler"/> builds — a JWT carrying
/// claims of these names is still a JWT.
/// </summary>
internal static class PersonalTokenClaims
{
    /// <summary>The scheme the handler is registered under and the authentication type of its identities.</summary>
    internal const string Scheme = "PersonalAccessToken";

    internal const string TokenId = "agentsmith_token_id";
    internal const string Label = "agentsmith_token_label";
    internal const string Scope = "agentsmith_token_scope";

    /// <summary>The token's id when this principal authenticated with a personal token, otherwise null.</summary>
    internal static string? PersonalTokenId(this ClaimsPrincipal principal) => Value(principal, TokenId);

    /// <summary>The token's label when this principal authenticated with a personal token, otherwise null.</summary>
    internal static string? PersonalTokenLabel(this ClaimsPrincipal principal) => Value(principal, Label);

    /// <summary>The token's scope when this principal authenticated with a personal token, otherwise null.</summary>
    internal static string? PersonalTokenScope(this ClaimsPrincipal principal) => Value(principal, Scope);

    private static string? Value(ClaimsPrincipal principal, string type) =>
        principal.Identities
            .Where(i => i.IsAuthenticated && string.Equals(i.AuthenticationType, Scheme, StringComparison.Ordinal))
            .Select(i => i.FindFirst(type)?.Value)
            .FirstOrDefault(v => v is not null);
}
