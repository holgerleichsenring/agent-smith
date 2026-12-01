namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-11-30-4b84d: the one rule for a URL a PoC target sends a token to or reads its sealing certificate from.
/// 2026-12-01-f674 (operator): an absolute http or https URL to any host — codeably may reach Argo CD or the sealing
/// controller over plain http on an internal host name when the clusters only hold self-signed certificates. The
/// trade-off is said, not refused: <see cref="IsUnencryptedOffCluster"/> names the case a check reports.
/// </summary>
public static class PocServiceUrl
{
    /// <summary>The accepted forms, for a refusal: name the value before it.</summary>
    public const string Rule = "it must be an absolute http or https URL";

    public static bool Accepts(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var url) && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp);

    /// <summary>Whether <paramref name="value"/> is plain http to a host that is not a Kubernetes service name
    /// (<c>*.svc</c>, <c>*.svc.cluster.local</c>): what it carries travels unencrypted off the cluster network.</summary>
    public static bool IsUnencryptedOffCluster(string? value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var url) && url.Scheme == Uri.UriSchemeHttp && !IsClusterService(url.Host);

    private static bool IsClusterService(string host) =>
        host.EndsWith(".svc", StringComparison.OrdinalIgnoreCase)
        || host.EndsWith(".svc.cluster.local", StringComparison.OrdinalIgnoreCase);
}
