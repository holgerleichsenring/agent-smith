namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-02-765fb: the last write of a poc-remove run — the PoC's own data and its row, in one transaction.</summary>
public interface IPocRemovalStore
{
    /// <summary>Deletes the PoC's own uploads (each revision's UploadSession and UploadId), its picture files, its audit
    /// entries, revisions and makers, and its row — all or nothing. A PoC already gone deletes nothing.</summary>
    Task RemoveAsync(long pocId, CancellationToken ct);
}
