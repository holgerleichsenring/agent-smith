namespace AgentSmith.Server.Services.Pocs.Naming;

/// <summary>2026-12-01-b518d: GET /api/pocs/address-check — whether the address is free for the caller, and if not the
/// sentence why (the label rule, or 'taken' / 'can't be used', which reveals nothing else), and the host it would give.</summary>
internal sealed record PocAddressCheckAnswer(bool Available, string? Reason, string? Host);
