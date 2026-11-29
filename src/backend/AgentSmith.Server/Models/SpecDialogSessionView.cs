namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-09-15-cb3e: the conversation bound to one dialog id — what it is grounded in and
/// what has been said so far. The transcript is served because the dialog id survives a
/// reload: a page that kept the id and lost the conversation would look like a session
/// that had never happened.
/// </summary>
/// <param name="Transcript">
/// The turns as a person reads them: an assistant turn without its draft, which the proposal
/// pane shows; an operator turn exactly as written, pasted drafts included.
/// </param>
/// <param name="Proposal">The proposal under discussion, or null when none is — nothing
/// proposed yet, or the last one rejected.</param>
/// <param name="Filing">What the latest filing attempt created. Its moment tells a filing of
/// <paramref name="Proposal"/> from a filing of an earlier proposal.</param>
/// <param name="Images">
/// 2026-09-20-3af8: the images the operator attached to this conversation, oldest first,
/// addressed rather than inlined.
/// </param>
/// <param name="Subject">
/// 2026-09-20-4b0af: what the conversation is about, minted once from its opening exchange.
/// Served here because this is the read the page issues after every message, so the heading
/// corrects itself on the very next read. 2026-09-21-f237a serves it on the conversation list
/// too — as a second way for the list-read predicate to be SATISFIED rather than a second thing
/// it requires, which is why a field that may stay null forever does not make that read a poll.
/// Null until one is minted, and for every conversation older than the mint.
/// </param>
/// <param name="References">
/// 2026-10-01-283db: the websites the operator uploaded to this conversation, oldest first — a
/// name, a file count and a size each, never the files.
/// </param>
/// <param name="UploadBytes">2026-10-08-e8b9g: what the conversation's sets and images hold together.</param>
/// <param name="UploadCapBytes">2026-10-08-e8b9g: what they may hold — the remaining room is the difference.</param>
/// <param name="SeesImages">2026-10-08-e8b9j: the conversation's model sees images attached through the Image entry.</param>
/// <param name="SeesUploadedImages">2026-10-08-e8b9j: and images inside sets, which reach it as a tool's result.</param>
/// <param name="ImageCount">2026-10-08-e8b9j: Image-entry images plus image files inside sets, counted by the server.</param>
/// <param name="Mocks">2026-10-13-8762r: the design partner's mock versions, oldest first, never their bytes; null with none.</param>
/// <param name="RatifiedMocks">2026-10-13-8762t: spec id -> the version a person ratified, read from the transcript; null with none.</param>
/// <param name="WorkPicture">2026-11-05-862ea: what the design partner said the work is; null while none is stored.</param>
/// <param name="ProposalTurn">
/// The index in <paramref name="Transcript"/> of the turn the proposal card belongs on — the
/// last assistant turn that carried a draft. Null when there is no proposal.
/// </param>
public sealed record SpecDialogSessionView(
    string SessionId,
    SpecDialogProjectView Scope,
    IReadOnlyList<SpecDialogTurnView> Transcript,
    DateTimeOffset LastActivityAt,
    IReadOnlyList<SpecDialogImageView> Images,
    string? Subject = null,
    SpecDialogProposalPush? Proposal = null,
    SpecDialogFilingPush? Filing = null,
    int? ProposalTurn = null,
    SpecDialogTicketView? Ticket = null,
    IReadOnlyList<ReferenceSetView>? References = null,
    long UploadBytes = 0,
    long UploadCapBytes = 0,
    bool SeesImages = true,
    bool SeesUploadedImages = true,
    int ImageCount = 0,
    IReadOnlyList<SpecDialogMockView>? Mocks = null,
    IReadOnlyDictionary<string, int>? RatifiedMocks = null,
    WorkPictureView? WorkPicture = null)
{
    /// <summary>2026-11-10-d854c: the run of the turn last started here — after a crash, the turn that died.</summary>
    public string? RunningRunId { get; init; }

    /// <summary>2026-11-10-d854c: that run's own proposal when no kept turn carries it — a turn that never ended.</summary>
    public SpecDialogProposalPush? RunningProposal { get; init; }

    /// <summary>2026-11-11-205ff: turns no kept turn carries beside <see cref="RunningProposal"/>, each with its last
    /// draft, oldest first; null with none. Each is still running (a live run row) or stopped before it finished. Not
    /// transcript turns — such a turn said nothing yet.</summary>
    public IReadOnlyList<SpecDialogInterruptedTurnView>? InterruptedTurns { get; init; }

    /// <summary>2026-11-29-c7c2d: who read this transcript as an admin, and when, oldest first; null when nobody did.</summary>
    public IReadOnlyList<Infrastructure.Persistence.Models.TranscriptRead>? TranscriptReads { get; init; }
}

/// <summary>2026-11-11-205ff: a turn no kept turn carries — its run, when its draft was kept, the draft. Review fix:
/// <paramref name="Running"/> when its run row is still live (another replica's turn); otherwise it stopped before it
/// finished.</summary>
public sealed record SpecDialogInterruptedTurnView(
    string RunId, DateTimeOffset At, SpecDialogProposalPush Proposal, bool Running = false);

/// <summary>2026-10-13-8762r: one mock version, addressed by its spec and number; its screenshot is a route of its own.</summary>
public sealed record SpecDialogMockView(string SpecId, int Version, string Name, DateTimeOffset At, bool HasShot);

/// <summary>
/// 2026-09-27-481bc: the ticket text this conversation was GROUNDED ON — what every turn of it is
/// seeded with, shown where a person already goes to see what the conversation may read.
/// <para>
/// It is the SEEDED copy and not a fresh read, deliberately. The conversation reasons from what it
/// was given, and a ticket that has since changed is exactly the case where the two differ — so
/// showing today's ticket would answer a different question than the one worth asking when an
/// answer looks wrong. It comes from the stored row, so opening the pane costs no tracker call.
/// </para>
/// </summary>
/// <param name="Truncated">The ticket was longer than the conversation carries: its description is
/// whole and the discussion is the most recent that fit. A turn can read the rest.</param>
public sealed record SpecDialogTicketView(
    string TicketId, string Title, string Text, DateTimeOffset ReadAt, bool Truncated);
