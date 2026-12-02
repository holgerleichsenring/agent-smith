using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;

namespace AgentSmith.Server.Services.Pocs.Revisions;

/// <summary>
/// 2026-12-02-765fe: what each scan stage of a revision came to, from what is recorded — never guessed. A stage whose step
/// runs in the revision's run is running (an overrule's rescan included: its ids are stored before it scans), one blocked
/// at that stage is blocked, then overruled when an overrule lifted its ids, passed with a verdict. Code without a verdict:
/// its step failed, or it did not run. Image: no report when built without a verdict; a build that failed before an
/// image existed did not run the scan.
/// </summary>
internal sealed class PocScanFactRule
{
    public PocScanFacts Of(PocRevision row, PocScanStep? codeStep, PocScanStep? buildStep)
    {
        ArgumentNullException.ThrowIfNull(row);
        var lifted = PocOverruledIds.FromJson(row.OverruledIdsJson);
        var code = PocScanVerdict.FromJson(row.VerdictJson);
        var image = PocScanVerdict.FromJson(row.ImageVerdictJson);
        return new PocScanFacts(
            Fact(CodeStatus(row, code, lifted.Of(PocScanStages.Code).Count, codeStep), code, Ticks(row.CodeScannedAtTicks),
                row.CodeScanMs is { } ms ? (int)Math.Round(ms / 1000.0) : null, lifted.Of(PocScanStages.Code).Count),
            Fact(ImageStatus(row, image, lifted.Of(PocScanStages.Image).Count, buildStep), image, Ticks(row.ImageScannedAtTicks), null,
                lifted.Of(PocScanStages.Image).Count));
    }

    private static string CodeStatus(PocRevision row, PocScanVerdict? verdict, int lifted, PocScanStep? step)
    {
        if (Recorded(row, PocScanStages.Code, lifted, step) is { } recorded) return recorded;
        if (verdict is not null) return PocScanStatuses.Passed;
        return step is { IsFailed: true } ? PocScanStatuses.Failed : PocScanStatuses.NotRun;
    }

    private static string ImageStatus(PocRevision row, PocScanVerdict? verdict, int lifted, PocScanStep? step)
    {
        if (Recorded(row, PocScanStages.Image, lifted, step) is { } recorded) return recorded;
        if (row.Digest is not null) return verdict is not null ? PocScanStatuses.Passed : PocScanStatuses.NoReport;
        return PocScanStatuses.NotRun;
    }

    // Running, blocked at this stage, or overruled — in that order — or null.
    private static string? Recorded(PocRevision row, string stage, int lifted, PocScanStep? step)
    {
        if (step is { IsRunning: true }) return PocScanStatuses.Running;
        if (row.State == PocRevisionStates.Blocked && row.BlockedStage == stage) return PocScanStatuses.Blocked;
        return lifted > 0 ? PocScanStatuses.Overruled : null;
    }

    private static PocScanFact Fact(string status, PocScanVerdict? verdict, DateTimeOffset? at, int? seconds, int lifted) =>
        new(status, at, seconds, verdict?.Blocks.Count ?? 0, verdict?.Notes.Count ?? 0, lifted);

    private static DateTimeOffset? Ticks(long? ticks) => ticks is { } at ? new DateTimeOffset(at, TimeSpan.Zero) : null;
}
