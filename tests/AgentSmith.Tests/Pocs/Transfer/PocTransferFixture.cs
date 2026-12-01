using System.Collections.Concurrent;
using System.Text;
using AgentSmith.Application.Services.Pocs.Transfer;
using AgentSmith.Application.Services.TicketActs;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Domain.Models;
using AgentSmith.Server.Services.Acts;
using AgentSmith.Server.Services.SpecDialog;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace AgentSmith.Tests.Pocs.Transfer;

/// <summary>
/// 2026-12-01-bfd2a: the PoCs server with two projects a PoC can be handed to — 'shop' with one repo, 'duo' with two — and
/// the poc-transfer run played by <see cref="Runs"/>: it answers as the step does (the slot filled from the order) or
/// fails, as a case sets. A design turn is recorded instead of run; the brief's routing is awaited through
/// <see cref="Briefs"/>.
/// </summary>
public sealed class PocTransferFixture : PocImportFixture
{
    internal TransferRuns Runs { get; } = new();

    internal BriefWork Briefs { get; } = new();

    internal ConcurrentBag<string> TurnsOn { get; } = [];

    protected override Action<IServiceCollection>? Services => services =>
    {
        base.Services!(services);
        services.RemoveAll<AgentSmith.Contracts.Services.IConfigurationLoader>();
        var projects = new[] { "poc-ann", "poc-bob" }.ToDictionary(name => name, name => Project(name, "poc-src"), StringComparer.OrdinalIgnoreCase);
        projects["shop"] = Project("shop", "product");
        projects["duo"] = Project("duo", "api", "web");
        services.AddSingleton<AgentSmith.Contracts.Services.IConfigurationLoader>(
            new AgentSmith.Tests.Server.Auth.ProjectScopeUnderTest.FixedLoader(new AgentSmithConfig { Pocs = Pocs, Projects = projects }));
        services.RemoveAll<IActRun>();
        services.AddSingleton<IActRun>(Runs);
        services.AddSingleton<IDispatchedWork>(Briefs);
        var turns = new Mock<ISpecDialogTurnRunner>();
        turns.Setup(t => t.RunTurnAsync(It.IsAny<AgentSmith.Server.Models.ConversationState>(), It.IsAny<AgentSmith.Server.Models.TurnPoster>(), It.IsAny<CancellationToken>()))
            .Callback((AgentSmith.Server.Models.ConversationState state, AgentSmith.Server.Models.TurnPoster _, CancellationToken _) => TurnsOn.Add(state.JobId))
            .ReturnsAsync((AgentSmith.Server.Models.SpecDialogTurnResult?)null);
        services.RemoveAll<ISpecDialogTurnRunner>();
        services.AddSingleton(turns.Object);
    };

    private static ResolvedProject Project(string name, params string[] repos) =>
        new() { Name = name, Repos = [.. repos.Select(r => new RepoConnection { Name = r })] };

    /// <summary>The poc-transfer run as a case wants it: the step's answer from the order, or a failure.</summary>
    internal sealed class TransferRuns : IActRun
    {
        internal string? Failure { get; set; }

        internal ConcurrentBag<PocTransferOrder> Orders { get; } = [];

        public Task<CommandResult> RunAsync(
            string project, string pipeline, IReadOnlyDictionary<string, object> seeds, AgentSmith.Domain.Models.TicketId? shownOnTicket = null,
            string? runId = null)
        {
            if (pipeline != PipelinePresets.PocTransferName || seeds[ContextKeys.PocTransferOrder] is not PocTransferOrder order)
                return Task.FromResult(CommandResult.Fail($"unexpected run {pipeline}"));
            Orders.Add(order);
            if (Failure is { } failure) return Task.FromResult(CommandResult.Fail(failure));
            var mark = new PocTransferMark(order.Project, order.Repo, $"poc-transfer/{order.PocId}", $"poc/{order.PocId}", "abc123",
                order.Revision, order.SessionId, order.DialogId, order.Actor, order.ActorName);
            var read = new PocTransferRead([new ReferenceSetFile("app.py", Encoding.UTF8.GetBytes("print(1)\n"))], ["logo.png"], null);
            ((ActSlot<PocTransferReport>)seeds[ContextKeys.PocTransferReport]).Set(new PocTransferReport(mark, "def456", read));
            return Task.FromResult(CommandResult.Ok("copied"));
        }
    }

    /// <summary>The brief's routing, which the route starts and does not await.</summary>
    internal sealed class BriefWork : IDispatchedWork
    {
        private readonly ConcurrentBag<Task> _started = [];

        public void Started(Task work) => _started.Add(work);

        internal Task AllAsync() => Task.WhenAll(_started);
    }
}
