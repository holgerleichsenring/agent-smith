using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Application.Services.Persistence;
using AgentSmith.Application.Services.Scope;
using AgentSmith.Application.Services.SpecDialog;
using AgentSmith.Application.Services.Specs;
using AgentSmith.Application.Services.Tickets;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Specs;
using AgentSmith.Server.Services.SpecDialog;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using AgentSmith.Application.Services.Filing;

namespace AgentSmith.Tests.TestSupport;

/// <summary>
/// 2026-09-17-0e79a: the approved-record collaborators over an EMPTY in-memory store — what
/// every pre-existing test wants, because a ticket nobody approved must behave exactly as it
/// did. A test that needs a record seeds its own store and passes it in.
/// </summary>
internal static class ApprovedSetDoubles
{
    internal static ISpecApprovalStore Store() => new InMemorySpecApprovalStore();

    /// <summary>2026-11-22-a720b: the approved revision's ticket text rewrite over <paramref name="trackers"/>.</summary>
    internal static ApprovedTicketText TicketText(
        AgentSmith.Contracts.Providers.ITicketProviderFactory? trackers = null, AgentSmith.Contracts.Events.IEventPublisher? events = null)
    {
        var factory = trackers ?? Moq.Mock.Of<AgentSmith.Contracts.Providers.ITicketProviderFactory>();
        return new ApprovedTicketText(
            new AgentSmith.Application.Services.TicketActs.ApprovedSetRegion(new SeriesTicketRegion(new SpecTicketRenderer())),
            new AgentSmith.Application.Services.TicketActs.TicketDescriptionRewrite(
                factory, NullLogger<AgentSmith.Application.Services.TicketActs.TicketDescriptionRewrite>.Instance),
            factory, events ?? Moq.Mock.Of<AgentSmith.Contracts.Events.IEventPublisher>(), NullLogger<ApprovedTicketText>.Instance);
    }

    /// <summary>2026-10-06-03c7c: the series minting a filing and an amendment use.</summary>
    internal static SeriesIdFactory SeriesIds() => new(TimeProvider.System);

    /// <summary>2026-10-06-03c7c: the re-id of approved drafts onto their series.</summary>
    internal static SeriesDraftIds DraftIds() => new(new SpecDraftIdRewriter());

    /// <summary>2026-10-06-03c7c: what a filing and an amendment make their series with.</summary>
    internal static FiledSeriesFactory SeriesFiling() =>
        new(SeriesIds(), DraftIds(), SeriesSettingsDoubles.Reader(), Microsoft.Extensions.Logging.Abstractions.NullLogger<FiledSeriesFactory>.Instance);

    /// <summary>2026-10-06-03c7c: a filed series of the given drafts under a fixed base.</summary>
    internal static FiledSeries Series(params SpecDraft[] drafts) => new("2026-10-06-0a0a", drafts);

    internal static ApprovedSpecSetCarrier Carrier(ISpecApprovalStore? store = null) =>
        new(store ?? Store(), NullLogger<ApprovedSpecSetCarrier>.Instance);

    internal static ApprovedSpecSetResolver Resolver(ISpecApprovalStore? store = null) =>
        new(store ?? Store(), NullLogger<ApprovedSpecSetResolver>.Instance);

    internal static ApprovedRepoScope Scope(ISpecApprovalStore? store = null) =>
        new(Resolver(store), NullLogger<ApprovedRepoScope>.Instance);

    /// <summary>2026-09-17-0e79b: the kept-set notice over doubles that record nothing — what a
    /// test wants when nothing was approved, so no notice can be posted at all.</summary>
    internal static ApprovedSetKeptNotice KeptNotice() => new(
        new RecordingTicketComments().Factory(), new RecordingRunDecisions(),
        NullLogger<ApprovedSetKeptNotice>.Instance);

    /// <summary>
    /// 2026-09-22-b3d7: the ONE path a filed series is stored and written through. 2026-11-17-5701b: it no longer
    /// creates or starts — the 'file' run's steps do (<see cref="FilingDoubles"/>).
    /// </summary>
    internal static ApprovedSetTicketFiler SetFiler(
        ISpecApprovalStore? store = null, RecordingBranchSources? sources = null, ISpecSetPointerStore? pointers = null,
        AgentSmith.Contracts.Sandbox.IConversationMockReader? mocks = null,
        AgentSmith.Contracts.Sandbox.IReferenceSetReader? references = null) =>
        new(Recorder(store, references),
            new FiledSpecBranchWrite(
                Branch(sources, pointers, mocks), NullLogger<FiledSpecBranchWrite>.Instance),
            NullLogger<ApprovedSetTicketFiler>.Instance);

    /// <summary>2026-09-22-b6ad: the real branch write over a remote that records what it was
    /// handed — what filing does between storing the record and starting the ticket.</summary>
    /// <param name="contexts">2026-11-30-de1eb: the host listing the guard asks; by default every repository is on the
    /// current methodology directory.</param>
    internal static FiledSpecBranch Branch(
        RecordingBranchSources? sources = null, ISpecSetPointerStore? pointers = null,
        AgentSmith.Contracts.Sandbox.IConversationMockReader? mocks = null,
        ISandboxLanguageResolver? contexts = null)
    {
        var store = pointers ?? new InMemorySpecSetPointerStore();
        return new(new FiledSeriesWrite(sources ?? new RecordingBranchSources(), new SeriesFiles()),
            store, new SeriesRepos(),
            new SpecSetPointerRecorder(store, NullLogger<SpecSetPointerRecorder>.Instance),
            new MetaRootGuard(contexts ?? CurrentRootContexts(), NullLogger<MetaRootGuard>.Instance),
            NullLogger<FiledSpecBranch>.Instance, mocks);
    }

    private static ISandboxLanguageResolver CurrentRootContexts()
    {
        var contexts = new Mock<ISandboxLanguageResolver>();
        contexts.Setup(c => c.ListContextsAsync(It.IsAny<RepoConnection>(),
                It.IsAny<AgentSmith.Application.Models.ContextReadBranches>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(AgentSmith.Contracts.Sandbox.RemoteContextListing.None);
        return contexts.Object;
    }

    /// <summary>2026-10-13-9a59l: the run's merge of an approval given in a ticket's own conversation.</summary>
    internal static ApprovedContinuation Continuation() =>
        new(new ContinuationMerge(new SpecDraftIdRewriter()), SeriesSettingsDoubles.Reader(), NullLogger<ApprovedContinuation>.Instance);

    /// <param name="references">2026-10-14-dbcel: the uploads the approval cites; none by default.</param>
    internal static ApprovedSpecSetRecorder Recorder(
        ISpecApprovalStore? store = null, AgentSmith.Contracts.Sandbox.IReferenceSetReader? references = null) =>
        new(store ?? Store(), references ?? new NoReferenceSetReader(), new SeriesRepos(), TimeProvider.System, NullLogger<ApprovedSpecSetRecorder>.Instance);

    /// <summary>2026-09-18-b4f0: the real resolver — a tracker that configures no kinds
    /// resolves none, which is what every test that does not set one expects.</summary>
    internal static TicketKindResolver Kinds(ILogger<TicketKindResolver>? logger = null) =>
        new(logger ?? NullLogger<TicketKindResolver>.Instance);
}
