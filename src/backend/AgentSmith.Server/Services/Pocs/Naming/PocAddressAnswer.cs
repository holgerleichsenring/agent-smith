namespace AgentSmith.Server.Services.Pocs.Naming;

/// <summary>2026-12-01-b518d: PUT /api/pocs/{pocId}/address — the address now held, the host made from it, and the
/// poc-apply run that commits it (null for a PoC not deployed yet: its first deploy takes it).</summary>
internal sealed record PocAddressAnswer(string Address, string? Host, string? ApplyRunId);
