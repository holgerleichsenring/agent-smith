namespace AgentSmith.Contracts.Commands;

/// <summary>
/// 2026-08-30: the outcome beat's own table. Split out when two specs each added one
/// step and the combined map crossed the file-length rule — the rule says split the
/// responsibilities rather than raise a baseline, and the outcome beat (ship the result)
/// is the one group that reads as a subject of its own.
/// <para>
/// A METHOD, not a static field: C# gives no guarantee about the order in which static
/// field initialisers across partial files run, so a field here would sometimes be read
/// before it exists. A method is resolved when it is called.
/// </para>
/// </summary>
public static partial class CommandBeats
{
    private static Dictionary<string, RunBeat> OutcomeBeats() => new(StringComparer.Ordinal)
    {
        [CommandNames.WriteRunResult] = RunBeat.Outcome,
        [CommandNames.WriteSpecRecord] = RunBeat.Outcome,
        [CommandNames.CommitAndPR] = RunBeat.Outcome,
        [CommandNames.InitCommit] = RunBeat.Outcome,
        [CommandNames.PrCrossLink] = RunBeat.Outcome,
        [CommandNames.InitComplete] = RunBeat.Outcome,
        [CommandNames.CompletePullRequests] = RunBeat.Outcome, [CommandNames.RefreshBranchBase] = RunBeat.Outcome, [CommandNames.DeployToEnvironment] = RunBeat.Outcome, // 023fa, 023fb, 3863c
        [CommandNames.PocIntake] = RunBeat.Outcome, [CommandNames.PocCodeScan] = RunBeat.Outcome, [CommandNames.PocSourceCommit] = RunBeat.Outcome, [CommandNames.PocPipelineBuild] = RunBeat.Outcome, [CommandNames.PocTargetInstall] = RunBeat.Outcome, [CommandNames.WritePocVariables] = RunBeat.Outcome, [CommandNames.SealPocVariables] = RunBeat.Outcome, [CommandNames.GitOpsCommit] = RunBeat.Outcome, [CommandNames.PocRolloutFollow] = RunBeat.Outcome, [CommandNames.PocAct] = RunBeat.Outcome, [CommandNames.PocExtend] = RunBeat.Outcome, [CommandNames.PocTransfer] = RunBeat.Outcome, [CommandNames.PocRemove] = RunBeat.Outcome, [CommandNames.PurgePocUploads] = RunBeat.Outcome, // 933db, 933dc, 933dd, 933dg
        [CommandNames.CleanupWorkBranches] = RunBeat.Outcome, // 2026-11-17-713ec
        [CommandNames.PersistWorkBranch] = RunBeat.Outcome,
        [CommandNames.CollectSpecDialogReply] = RunBeat.Outcome,
        [CommandNames.DeliverOutput] = RunBeat.Outcome,
        [CommandNames.DeliverFindings] = RunBeat.Outcome,
        [CommandNames.PostPrComments] = RunBeat.Outcome,
        [CommandNames.SecuritySnapshotWrite] = RunBeat.Outcome,
        [CommandNames.WriteTickets] = RunBeat.Outcome,
        [CommandNames.PlanFiling] = RunBeat.Plan, // 2026-11-17-5701b: the filing run's two steps
        [CommandNames.FileTickets] = RunBeat.Outcome,
        [CommandNames.OpenSeriesRun] = RunBeat.Outcome, [CommandNames.OpenTicketSeries] = RunBeat.Ticket, // 96aea
        [CommandNames.ReadSeries] = RunBeat.Ticket, // 2026-11-17-0207a
        [CommandNames.DeliverSeries] = RunBeat.Outcome, // 2026-11-24-f9c5e
        [CommandNames.SeriesMaster] = RunBeat.Building, [CommandNames.PostSeriesStatus] = RunBeat.Outcome, [CommandNames.CompactSeriesThread] = RunBeat.Outcome, /* 433fb */ [CommandNames.VerifySeries] = RunBeat.Verify, // 0207d
        [CommandNames.CloseTicket] = RunBeat.Outcome, // 2026-11-17-e061a
        [CommandNames.ApplyConfigChanges] = RunBeat.Outcome, [CommandNames.WriteSecret] = RunBeat.Outcome, [CommandNames.WriteProjectSecrets] = RunBeat.Outcome, [CommandNames.ApplyRepair] = RunBeat.Outcome, [CommandNames.ReadThemeFromImages] = RunBeat.Outcome, // f3a8c, f3a8d, c7c2f, 2ab4d
        [CommandNames.ReopenTicket] = RunBeat.Outcome, [CommandNames.StartTicket] = RunBeat.Outcome,
        [CommandNames.AmendTicket] = RunBeat.Outcome, [CommandNames.PostTicketComments] = RunBeat.Outcome, // e061c
        [CommandNames.RetargetPullRequests] = RunBeat.Outcome, // 2026-11-17-9a39c
    };
}
