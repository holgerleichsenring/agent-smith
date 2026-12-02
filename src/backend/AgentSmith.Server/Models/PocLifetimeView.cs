namespace AgentSmith.Server.Models;

/// <summary>2026-11-23-c81ee: a PoC's lifetime as its card and its detail page show it — when it expires, the whole days
/// left, whether the reminder window is open (and it has not expired yet), whether it expired (2026-12-02-765fc: its
/// deployment is then deleted, the PoC stays), its extensions, the owner's
/// allowance (pocs.lifetime.max_owner_extensions) and whether the caller may extend it now.</summary>
public sealed record PocLifetimeView(
    DateTimeOffset ExpiresAt, int DaysLeft, bool WindowOpen, bool Expired, int Extensions, int OwnerAllowance,
    bool MayExtend);
