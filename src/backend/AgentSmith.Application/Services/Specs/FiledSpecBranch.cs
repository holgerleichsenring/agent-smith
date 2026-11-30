using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Specs;
using AgentSmith.Domain.Entities;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Specs;

/// <summary>
/// 2026-09-22-b6ad: puts an APPROVED set on the ticket branch at FILING time, so the
/// specification exists before any run does — something to open, review and edit between the
/// approval and the first claim, where today there is only a database row.
/// <para>
/// No sandbox, no clone and no pipeline: the source provider writes the files on the branch
/// directly, and the branch is created at the default branch's head when it is not there.
/// </para>
/// <para>
/// REVISION 1 IS MINTED HERE. The stored record deliberately carries no revisions — numbering
/// was the run's bookkeeping — but a set's current revision is the last element of that list, so
/// an empty one throws on read, and an index written with none reads back as revision 1 "initial
/// derivation", which is the one thing this set is not. The cause names the approval and the
/// conversation it was given in, spelled by the same <see cref="ApprovedSetHandoff"/> the run's own
/// approved arm composes it with.
/// </para>
/// <para>
/// THE POINTER IS RECORDED WITH IT. A spec-path commit whose sha is not the one this system
/// recorded is read as a REVIEWER'S EDIT, and an absent pointer reads the same way.
/// </para>
/// <para>
/// 2026-10-12-f5f7d: each spec goes to the repository it names (<see cref="SeriesRepos"/>), every
/// member its own sub-series with one stamp; a spec naming none belongs to the pointer's carrying
/// repository, else the approval's. What already ran is read BY ID — a series over several
/// repositories has no leading count — so an amendment never writes an executed spec back.
/// </para>
/// <para>The ratified mock of each spec is read from the conversation (<see cref="RatifiedMockFiles"/>) and
/// written beside it; the reader is optional because the CLI composes this class with no conversation store.</para>
/// </summary>
public sealed class FiledSpecBranch(
    FiledSeriesWrite writes,
    ISpecSetPointerStore stored,
    SeriesRepos placer,
    SpecSetPointerRecorder pointers, MetaRootGuard metaRoot, // 2026-11-30-de1eb
    ILogger<FiledSpecBranch> logger,
    IConversationMockReader? mocks = null)
{
    /// <param name="ticket">The ticket as the TRACKER stored it, which is what the set is
    /// fingerprinted from, minus the label note as a run's fetch strips it (2026-11-17-b6e4a) — never the body we rendered.</param>
    /// <param name="sources">Filed id to the proposal's spec id, through which a ratified mock is read.</param>
    /// <param name="startFrom">2026-11-24-f9c5b: where a missing ticket branch is created instead of the default branch.</param>
    public async Task<BranchWriteResult> WriteAsync(
        ResolvedProject project, SpecApprovalRecord record, TicketId ticketId, Ticket? ticket,
        CancellationToken cancellationToken, IReadOnlyDictionary<string, string>? sources = null, BranchName? startFrom = null)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(record);
        // A set whose fingerprint is null can never acquire one: the refresh fires when the model
        // ran, when there was no previous set, or when an edit was seen — and this write makes
        // "no previous set" false from the first run onward, while an approved set never runs the
        // model and seeing an edit needs a fingerprint to compare against. Writing the branch
        // without one would silence the kept-edit notice for this ticket permanently, without a
        // failure anywhere, so the branch is not written at all.
        if (ticket is null)
            return BranchWriteResult.Failed(
                "the ticket could not be read back, so the set would carry no ticket fingerprint");
        var pointer = await stored.GetAsync(project.Name, record.Set.Key, cancellationToken);
        var placement = placer.Place(Published(record, ticket, pointer?.ExecutedIdsOf(record.Set.Specs) ?? []),
            new SeriesScope(project.Repos, SeriesScope.LegacyOf(pointer, record.CarryingRepo, project.Repos), [],
                pointer?.CarryingRepo));
        if ((placement.Refusal ?? await metaRoot.RefusalAsync(placement.Members, cancellationToken)) is { } refused)
            return BranchWriteResult.Failed(refused); // 2026-11-30-de1eb: and never .codeably/ beside .agentsmith/
        try
        {
            var ratified = await new RatifiedMockFiles(mocks).ReadAsync(record, sources, cancellationToken);
            return await WriteAsync(project, placement, ticketId, ratified, cancellationToken, startFrom);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Writing the approved set {Key} to the ticket branch failed", record.Set.Key);
            return BranchWriteResult.Failed(ex.Message.Split('\n', 2)[0].Trim());
        }
    }

    private async Task<BranchWriteResult> WriteAsync(
        ResolvedProject project, SeriesPlacement placement, TicketId ticketId, RatifiedMockSet ratified, CancellationToken ct,
        BranchName? startFrom)
    {
        var set = placement.Set;
        var written = await writes.WriteAsync(placement, TicketBranchNamer.Compose(ticketId), ct, ratified.BySpec, startFrom);
        if (!written.Written)
        {
            logger.LogWarning("The approved set {Key} was not written to the ticket branch of {Repos}: {Error}",
                set.Key, string.Join(", ", placement.Names), written.Error);
            return BranchWriteResult.Failed(written.Error ?? "the write named no commit");
        }
        await pointers.RecordAsync(project.Name, placement.Carrier?.Name, set, written.Shas, ct);
        logger.LogInformation(
            "The approved set {Key} ({Specs} spec(s)) was written to the ticket branch of {Repos} as {Shas}",
            set.Key, set.Specs.Count, string.Join(", ", placement.Names), string.Join(", ", written.Shas.Values));
        // 2026-11-28-db88a: a set with nothing planned anywhere (every spec ran) commits nothing; it is stored all the same,
        // and the branch's last sha is the one the pointer already names.
        var sha = !string.IsNullOrWhiteSpace(written.CommitSha) ? written.CommitSha!
            : (await stored.GetAsync(project.Name, set.Key, ct))?.RevisionSha is { Length: > 0 } kept ? kept : "unchanged";
        return BranchWriteResult.Ok(sha) with { Notes = ratified.Notes.Count > 0 ? ratified.Notes : null };
    }

    // 2026-10-06-03c7f: the manifest's goal and approval are the stored row's, carried on its set
    // unchanged — the approval instant exactly as the record holds it.
    // 2026-10-12-f5f7d: the specs the record step moved to done/ are executed by id, so an amendment
    // renders only the others into planned/.
    private static SpecSet Published(SpecApprovalRecord record, Ticket ticket, IReadOnlyList<string> executed) =>
        record.Set with
        {
            Revisions = [new SpecRevision(1, ApprovedSetHandoff.CauseOf(record), DateTimeOffset.UtcNow)],
            TicketFingerprint = TicketTextFingerprint.Of(TicketLabelNoteStripper.Strip(ticket)), // 2026-11-17-b6e4a: as FetchTicket reads it
            Executed = [.. executed],
        };
}
