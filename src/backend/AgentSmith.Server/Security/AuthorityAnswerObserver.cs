using AgentSmith.Server.Contracts;

namespace AgentSmith.Server.Security;

/// <summary>
/// 2026-12-02-b4ac: sits in the token handler's backchannel, the client it fetches the authority's
/// discovery document and signing keys with. A success from the authority's server tells the probe the
/// authority answers, so the auth finding goes the moment sign-in works rather than on the next probe pass.
/// <para>
/// Matched on scheme, host and port, not on the authority's path: an Entra v1 authority names a tenant,
/// and its keys are served under <c>/common/discovery/keys</c>, outside that path.
/// </para>
/// </summary>
internal sealed class AuthorityAnswerObserver(IAuthorityReachability reachability, string authority) : DelegatingHandler
{
    private readonly Uri _authority = new(authority);

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);
        if (response.IsSuccessStatusCode && IsTheAuthority(request.RequestUri)) reachability.Answered();
        return response;
    }

    private bool IsTheAuthority(Uri? requested) =>
        requested is not null && Uri.Compare(requested, _authority, UriComponents.SchemeAndServer,
            UriFormat.Unescaped, StringComparison.OrdinalIgnoreCase) == 0;
}
