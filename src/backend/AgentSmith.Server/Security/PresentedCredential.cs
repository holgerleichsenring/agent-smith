using Microsoft.AspNetCore.Http;

namespace AgentSmith.Server.Security;

/// <summary>
/// 2026-11-29-6a82: the bearer this request presented, read ONCE and kept on the request. The fallback policy names
/// the policy scheme, so a request is authenticated twice; the hub's <c>access_token</c> is stripped from the query on
/// the first read, and a second read of the query would find nothing — so every later pass, the policy scheme's
/// selector and JwtBearer's message event alike, reads the kept credential instead.
/// </summary>
internal sealed record PresentedCredential(string Token, bool FromHubQuery)
{
    private const string ItemKey = "agentsmith.presented-credential";
    private const string BearerPrefix = "Bearer ";

    /// <summary>Whether this is a personal access token rather than a JWT.</summary>
    public bool IsPersonal => PersonalTokenText.Claims(Token);

    /// <summary>The kept credential, read now when nothing has read it yet; null when the request carries none.</summary>
    public static PresentedCredential? Read(HttpContext context)
    {
        if (context.Items.TryGetValue(ItemKey, out var kept)) return (kept as Kept)?.Credential;
        var credential = HubHandshakeToken.Read(context) is { } hub
            ? new PresentedCredential(hub, FromHubQuery: true)
            : Header(context);
        context.Items[ItemKey] = new Kept(credential);
        return credential;
    }

    private static PresentedCredential? Header(HttpContext context)
    {
        var header = context.Request.Headers.Authorization.ToString();
        return header.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase) && header.Length > BearerPrefix.Length
            ? new PresentedCredential(header[BearerPrefix.Length..].Trim(), FromHubQuery: false)
            : null;
    }

    // A box, so "read and found nothing" is kept as well as a credential is.
    private sealed record Kept(PresentedCredential? Credential);

    public override string ToString() => $"{nameof(PresentedCredential)} {{ FromHubQuery = {FromHubQuery} }}";
}
