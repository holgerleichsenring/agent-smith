using System.Security.Claims;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Pocs.Import;

namespace AgentSmith.Server.Services.Pocs.Transfer;

/// <summary>
/// 2026-12-01-bfd2a: an admin hands a PoC over to a project — the route never copies anything itself. Only a pocs.admin
/// holder transfers, into a project it may start a conversation in (<see cref="PocTransferTargets"/>); a deleted PoC or
/// one with no committed revision cannot be handed over. The revision copied is the one the PoC runs when that was
/// committed, else its latest committed one. Then the PoC's slot is claimed through the run gate (a live run answers 409
/// naming it) and <see cref="PocTransferRun"/> carries it out. Nothing asks the maker: the hand-over is the admin's.
/// </summary>
internal sealed class PocTransferLauncher(
    PocTransferAccess access, PocTransferTargets targets, PocRepository pocs, PocRunGate gate, PocTransferRun run)
{
    public async Task<(PocTransferAnswer? Answer, PocRefusal? Refusal)> TransferAsync(
        ClaimsPrincipal user, Poc poc, PocTransferRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        ArgumentNullException.ThrowIfNull(request);
        if (!access.IsAdmin(user))
            return (null, new PocRefusal(StatusCodes.Status403Forbidden, PocTransferAccess.NotAdmin));
        var (choice, refused) = await targets.ChooseAsync(user, request.Project, request.Repo, ct);
        if (choice is null) return (null, refused);
        var title = string.IsNullOrWhiteSpace(poc.Title) ? poc.Name : poc.Title;
        if (poc.State == PocStates.Deleted) return (null, PocRefusal.Conflict($"'{title}' is deleted; there is nothing to hand over."));
        if (await CommittedAsync(poc, ct) is not { } revision)
            return (null, PocRefusal.Conflict($"'{title}' has no revision committed to its source repo yet, so there is no code to hand over."));
        var (runId, heldBy) = await gate.ClaimAsync(poc, PipelinePresets.PocTransferName, $"handing {poc.Name} to {choice.Project}", ct);
        if (runId is null) return (null, PocImportRefusals.InProgress(poc, heldBy));
        return await run.RunAsync(user, poc, revision, new PocTransferRequest(choice.Project, choice.Repos[0], request.Note), runId);
    }

    private async Task<PocRevision?> CommittedAsync(Poc poc, CancellationToken ct)
    {
        var committed = (await pocs.RevisionsAsync(poc.Id, ct)).Where(r => r.CommitSha is not null).ToList();
        return committed.FirstOrDefault(r => r.Number == poc.Revision) ?? committed.MaxBy(r => r.Number);
    }
}
