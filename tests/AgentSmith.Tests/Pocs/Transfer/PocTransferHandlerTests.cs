using System.Text;
using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Application.Services.Pocs.Transfer;
using AgentSmith.Application.Services.TicketActs;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using AgentSmith.Tests.Pocs.Commit;
using AgentSmith.Tests.Pocs.Lifetime;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Transfer;

/// <summary>
/// 2026-12-01-bfd2a: the PocTransfer step — refused without an order, for a deleted PoC, a revision never committed or
/// a project that is not configured; over real git it copies the ordered commit, publishes 'transferred' with the mark
/// and fills the route's slot.
/// </summary>
public sealed class PocTransferHandlerTests
{
    private readonly PocClock _clock = new(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero));
    private readonly List<PocActedEvent> _events = [];
    private readonly Mock<IPocScanStore> _store = new();

    [Fact]
    public async Task Execute_WithoutAnOrder_Fails()
    {
        var result = await Handler(null, Product("/nowhere")).ExecuteAsync(new(new PipelineContext(), Poc()), default);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("only the PoC transfer route");
    }

    [Theory]
    [InlineData(PocStates.Deleted, "sha1", "is deleted")]
    [InlineData(PocStates.Ready, null, "was never committed")]
    public async Task Execute_ADeletedPocOrAnUncommittedRevision_Fails(string state, string? sha, string said)
    {
        Subject(state, sha);

        var result = await Handler(null, Product("/nowhere")).ExecuteAsync(Context(Order()), default);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain(said);
        _events.Should().BeEmpty();
    }

    [Fact]
    public async Task Execute_AProjectNotConfigured_FailsNamingIt()
    {
        Subject(PocStates.Ready, "sha1");

        var result = await Handler(null, Product("/nowhere")).ExecuteAsync(Context(Order() with { Project = "gone" }), default);

        result.Message.Should().Contain("the project 'gone' is not configured");
    }

    [Fact]
    public async Task Execute_OverRealGit_CopiesPublishesTransferred_AndFillsTheSlot()
    {
        await using var rig = await PocGitRig.CreateAsync();
        if (rig is null) return;
        var sha = await rig.Writer().WriteAsync(Poc(), rig.Repo, PocGitRig.Spot,
            [new ReferenceSetFile("app.py", Encoding.UTF8.GetBytes("print(1)"))], "r1", default);
        Subject(PocStates.Ready, sha);
        var product = await rig.ProductAsync();
        var context = Context(Order());
        var slot = new ActSlot<PocTransferReport>();
        context.Pipeline.Set(ContextKeys.PocTransferReport, slot);

        var result = await Handler(rig, product).ExecuteAsync(context, default);

        result.IsSuccess.Should().BeTrue(result.Message);
        var acted = _events.Should().ContainSingle().Subject;
        (acted.AuditAct, acted.Act, acted.Actor, acted.CommitSha).Should().Be((PocActs.Transferred, PocActedPublisher.TransferAct, "admin-sub", sha));
        acted.Transfer.Should().Be(new PocTransferMark("shop", "product", "poc-transfer/7-todo", "poc/7-todo", sha, 1, "s-1", "d-1", "admin-sub", "Admin"));
        slot.Value!.Read.Files.Should().ContainSingle(f => f.Path == "app.py");
        slot.Value.BranchHead.Should().Be(await rig.ProductGitAsync("rev-parse", "poc-transfer/7-todo"));
    }

    private void Subject(string state, string? sha) =>
        _store.Setup(s => s.ReadAsync(7, 1, It.IsAny<CancellationToken>())).ReturnsAsync(
            new PocScanSubject(7, "todo", state, PocGitRig.Folder, 1, PocRevisionStates.Built, 1, "s", "u", null, null, null, sha)
            { Target = "main", Project = "poc-ann" });

    private static PocTransferOrder Order() => new(7, 1, "admin-sub", "shop", "product", "s-1", "d-1", "Admin");

    private static ResolvedProject Poc() => new() { Name = "poc-ann" };

    private static RepoConnection Product(string url) => new() { Name = "product", Type = RepoType.GitHub, Url = url, DefaultBranch = "main" };

    private static PocTransferContext Context(PocTransferOrder order)
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.PocTransferOrder, order);
        pipeline.Set(ContextKeys.RunId, "run-1");
        return new PocTransferContext(pipeline, Poc());
    }

    private PocTransferHandler Handler(PocGitRig? rig, RepoConnection product)
    {
        var source = rig?.Repo ?? new RepoConnection { Name = "poc-src", Type = RepoType.GitHub, Url = "/nowhere/src", DefaultBranch = "main" };
        var config = new AgentSmithConfig
        {
            Pocs = new PocsConfig { Targets = [new PocTargetConfig { Name = "main", SourceRepo = "poc-src" }] },
            Repos = new Dictionary<string, RepoConnection> { ["poc-src"] = source },
            Projects = new Dictionary<string, ResolvedProject>(StringComparer.OrdinalIgnoreCase) { ["shop"] = new() { Name = "shop", Repos = [product] } },
        };
        var loaded = new PocsConfigSource(Mock.Of<IConfigurationLoader>(l => l.LoadConfig(It.IsAny<string>()) == config), new ServerContext("c.yml"));
        var events = new Mock<IEventPublisher>();
        events.Setup(e => e.PublishAsync(It.IsAny<RunEvent>(), It.IsAny<CancellationToken>()))
            .Callback<RunEvent, CancellationToken>((e, _) => _events.Add((PocActedEvent)e)).Returns(Task.CompletedTask);
        return new PocTransferHandler(_store.Object, new PocTransferPlaces(loaded, new PocTargetRepos(Mock.Of<IConnectionRepoUrlBuilder>())),
            (rig ?? new PocGitRig()).TransferCopy(), new PocActedPublisher(events.Object, _clock), NullLogger<PocTransferHandler>.Instance);
    }
}
