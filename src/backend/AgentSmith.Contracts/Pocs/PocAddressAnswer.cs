namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-02-d5ff: what one probe of a PoC's address got — the HTTP status, or none with the reason (connection
/// error, TLS error, timeout, refused host). Any status below 500 means something serves the address.</summary>
public sealed record PocAddressAnswer(Uri Url, int? Status, string? Reason = null)
{
    public bool Answered => Status is < 500;

    /// <summary>What happened, for the step's sentence.</summary>
    public string Said => Status is { } status ? $"status {status}" : Reason ?? "no answer";
}
