namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-02-d5ff: what one probe of a PoC's address got — the HTTP status, or none with the reason (connection
/// error, TLS error, timeout, refused host). Any status below 500 means something serves the address.
/// 2026-12-02-ceb4: an answer is not a confirmation — see <see cref="Confirms"/>; <see cref="Location"/> is a redirect's
/// target, when it named one.</summary>
public sealed record PocAddressAnswer(Uri Url, int? Status, string? Reason = null, Uri? Location = null)
{
    public bool Answered => Status is < 500;

    /// <summary>2026-12-02-ceb4: whether the answer confirms that the PoC itself serves the address — a 2xx or 3xx, or a
    /// 401/403 on '/' (an auth proxy or the app refused an anonymous caller). On a readiness path only 2xx/3xx confirm.
    /// A 404 does not (a gateway answers it for a host with no route), nor does an http redirect to https on the same
    /// host (a listener that upgrades every host says nothing about a route).</summary>
    public bool Confirms => Status switch
    {
        >= 200 and < 300 => true,
        >= 300 and < 400 => !IsSchemeUpgrade,
        401 or 403 => Url.AbsolutePath == "/",
        _ => false,
    };

    /// <summary>What happened, for the step's sentence.</summary>
    public string Said => Status switch
    {
        404 => "status 404: nothing is routed there yet",
        { } status when IsSchemeUpgrade => $"status {status}: a redirect to {Location}",
        { } status => $"status {status}",
        _ => Reason ?? "no answer",
    };

    private bool IsSchemeUpgrade => Status is >= 300 and < 400 && Url.Scheme == Uri.UriSchemeHttp
        && Location is { IsAbsoluteUri: true } to && to.Scheme == Uri.UriSchemeHttps
        && string.Equals(to.Host, Url.Host, StringComparison.OrdinalIgnoreCase);
}
