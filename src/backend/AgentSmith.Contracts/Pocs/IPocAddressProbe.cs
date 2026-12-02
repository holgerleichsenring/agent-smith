namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-02-d5ff: one GET of a PoC's public address from the server, redirects not followed, within
/// <c>timeout</c>. Never throws for the address's own failures: a connection error, a TLS error, a timeout or a refused
/// host is an answer without a status.</summary>
public interface IPocAddressProbe
{
    Task<PocAddressAnswer> ProbeAsync(Uri url, TimeSpan timeout, CancellationToken ct);
}
