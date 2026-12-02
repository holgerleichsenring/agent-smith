using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services.Pocs.Import;

namespace AgentSmith.Server.Services.Pocs.Revisions;

/// <summary>
/// 2026-12-01-7adeb: why a revision cannot be retried, or null when it can — read by the detail page's retryRevision and by
/// the retry route alike, so both say the same. A retry is a new poc-deploy run of the same revision: the PoC's latest,
/// not refused (a refused archive is uploaded again) nor blocked (a block is overruled), whose poc-deploy run is the PoC's
/// last run and finished without success. One with no source commit yet needs its upload, which the intake, the scan and
/// the commit re-read; once pocs.blocked_retention_days purged it, the lifetime pass removes a never-deployed PoC anyway.
/// </summary>
internal sealed class PocRetryRule(PocUploadStore uploads)
{
    public async Task<string?> WhyNotAsync(Poc poc, PocRevision row, int latest, PocLastRun? last, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        ArgumentNullException.ThrowIfNull(row);
        if (poc.LiveName is null) return PocImportChoice.NoAddress(poc); // 2026-12-02-765fb
        if (WhyNot(row, latest, poc.LastRunId, last, uploadKept: true) is { } why) return why;
        if (row.CommitSha is not null) return null;
        return WhyNot(row, latest, poc.LastRunId, last, await uploads.ReadAsync(row.UploadSession, row.UploadId, ct) is not null);
    }

    /// <summary>The rule on what is already read; <paramref name="uploadKept"/> says whether the revision's upload is stored.</summary>
    public static string? WhyNot(PocRevision row, int latest, string? pocLastRunId, PocLastRun? last, bool uploadKept)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (row.Number != latest) return $"revision {row.Number} is older than r{latest}";
        if (row.State == PocRevisionStates.Refused) return $"revision {row.Number} was refused: upload a fixed ZIP";
        if (row.State == PocRevisionStates.Blocked) return $"revision {row.Number} is blocked by the scan: overrule it or upload a fixed ZIP";
        if (row.RunId is null || row.RunId != pocLastRunId || last is null || last.Id != row.RunId
            || last.Pipeline != PipelinePresets.PocDeployName)
            return $"the PoC's last run is not the poc-deploy run of revision {row.Number}";
        if (!last.HasFailed) return $"the run {last.Id} of revision {row.Number} did not fail";
        return row.CommitSha is null && !uploadKept
            ? $"the upload of revision {row.Number} is gone (pocs.blocked_retention_days): upload the ZIP again"
            : null;
    }
}
