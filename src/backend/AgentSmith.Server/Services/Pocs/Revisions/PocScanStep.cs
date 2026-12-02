namespace AgentSmith.Server.Services.Pocs.Revisions;

/// <summary>2026-12-02-765fe: a scan stage's step in the revision's run — its last status, and whether the run ended.</summary>
internal sealed record PocScanStep(string Status, bool RunEnded)
{
    public bool IsRunning => Status == "running" && !RunEnded;

    /// <summary>It failed, or the run ended while it was still running.</summary>
    public bool IsFailed => Status is "failed" or "error" or "cancelled" || (Status == "running" && RunEnded);
}
