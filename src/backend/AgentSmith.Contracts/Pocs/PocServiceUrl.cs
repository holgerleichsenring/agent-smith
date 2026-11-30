namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-11-30-4b84d: the one rule for a URL a PoC target sends a token to or reads its sealing certificate from — https,
/// or plain http to a Kubernetes service name (<c>*.svc</c> or <c>*.svc.cluster.local</c>), traffic that stays on the
/// cluster network where TLS is often off.
/// </summary>
public static class PocServiceUrl
{
    /// <summary>The accepted forms, for a refusal: name the value before it.</summary>
    public const string Rule = "it must be https, or http to a cluster service (<name>.<namespace>.svc)";

    public static bool Accepts(string? value)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var url)) return false;
        if (url.Scheme == Uri.UriSchemeHttps) return true;
        return url.Scheme == Uri.UriSchemeHttp && IsClusterService(url.Host);
    }

    private static bool IsClusterService(string host) =>
        host.EndsWith(".svc", StringComparison.OrdinalIgnoreCase)
        || host.EndsWith(".svc.cluster.local", StringComparison.OrdinalIgnoreCase);
}
