namespace AgentSmith.Server.Services.Pocs.Revisions;

/// <summary>2026-12-02-765fe: what a scan stage of a revision came to. NoReport: the image was built and pushed but the
/// pipeline left no scan report; NotRun: the chain stopped before the stage, or there was no run.</summary>
internal static class PocScanStatuses
{
    public const string Passed = "passed";
    public const string Blocked = "blocked";
    public const string Overruled = "overruled";
    public const string Running = "running";
    public const string Failed = "failed";
    public const string NoReport = "no-report";
    public const string NotRun = "not-run";
}
