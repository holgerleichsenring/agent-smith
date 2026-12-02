namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-11-23-c81ee: what the daily poc-upload-purge run deletes — stored PoC uploads older than
/// pocs.blocked_retention_days. 2026-12-02-765fb: a deleted PoC's variables and picture go with the PoC itself
/// (poc-remove), so the purge no longer looks for them.</summary>
public interface IPocUploadPurgeStore
{
    /// <summary>Deletes every stored PoC upload file created before <paramref name="olderThan"/>; how many.</summary>
    Task<int> PurgeUploadsAsync(DateTimeOffset olderThan, CancellationToken ct);
}
