using System.Security.Claims;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Pocs.Revisions;

/// <summary>
/// 2026-12-01-7adeb: a retry of a failed revision starts a run — a new poc-deploy run of the SAME revision through the run
/// gate, never a new upload or revision. Every step settles on what an earlier run recorded (an evaluated intake, a kept
/// scan verdict, a recorded source commit, a built digest), so the run re-runs from the start and does only what is left.
/// Another person's PoC answers the empty 404 (PocActAccess.MayAct, the upload's permission); a PoC that is not live or
/// whose delete is pending, and a revision <see cref="PocRetryRule"/> refuses, answer 409; a live run answers 409 naming it.
/// </summary>
internal sealed class PocRetryLauncher(
    PocRepository pocs, PocScanRepository revisions, PocRetryRule rule, PocActAccess access, PocLifetimeRunRepository runs, PocRunGate gate)
{
    public async Task<(PocRetryAnswer? Answer, PocRefusal? Refusal)> RetryAsync(
        ClaimsPrincipal user, long pocId, int revision, CancellationToken ct)
    {
        if (await pocs.FindAsync(pocId, ct) is not { } poc || !access.MayAct(user, poc)
            || await revisions.RowAsync(pocId, revision, ct) is not { } found)
            return (null, PocRefusal.NotFound);
        if (!PocStates.IsLive(poc.State)) return (null, PocImportRefusals.NotLive(poc));
        if (Acts.PocActSubjects.Map(poc).IsDeletePending) return (null, PocImportRefusals.DeletePending(poc));
        var (row, latest) = found;
        var last = poc.LastRunId is { } runId && (await runs.RunsAsync([runId], ct)).TryGetValue(runId, out var run) ? run : null;
        if (await rule.WhyNotAsync(poc, row, latest, last, ct) is { } whyNot) return (null, PocRefusal.Conflict(Sentence(whyNot)));
        var (queued, heldBy) = await gate.QueueDeployAsync(poc, row, SpecDialogOwnership.PrincipalOf(user), ct);
        return queued is null ? (null, PocImportRefusals.InProgress(poc, heldBy)) : (new PocRetryAnswer(poc.Id, row.Number, queued), null);
    }

    private static string Sentence(string whyNot) => char.ToUpperInvariant(whyNot[0]) + whyNot[1..] + ".";
}
