using AgentSmith.Contracts.Models;
using AgentSmith.Domain.Models;
using AgentSmith.Server.Services.Acts;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Server.Services.Theme;
using AgentSmith.Tests.TestHelpers;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Server.Theme;

/// <summary>
/// 2026-12-03-2ab4d (review): the theme-read run outlives the request that started it. <see cref="IActRun"/> is scoped
/// in the product, and the act run resolves the run lifecycle from its provider when it runs — so a run held by the
/// request's scope fails once the 202 is written and that scope is disposed. Composed through a real ServiceProvider.
/// </summary>
public sealed class ThemeReadRunScopeTests
{
    [Fact]
    public async Task Start_TheRequestScopeEndsBeforeTheRunResolves_TheRunStillRuns()
    {
        var gate = new ScopeBoundActRun.Gate();
        var dispatched = new RecordingDispatchedWork();
        await using var provider = new ServiceCollection()
            .AddSingleton(gate).AddSingleton<IDispatchedWork>(dispatched)
            .AddSingleton(TimeProvider.System).AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance)
            .AddSingleton(typeof(ILogger<>), typeof(Logger<>))
            .AddScoped<ScopeBoundActRun.Lifecycle>().AddScoped<IActRun, ScopeBoundActRun>()
            .AddTransient<ThemeReadRun>()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });

        string runId;
        await using (var request = provider.CreateAsyncScope())
            runId = request.ServiceProvider.GetRequiredService<ThemeReadRun>().Start([new DialogImage("image/png", [1, 2, 3])]);
        gate.Release.TrySetResult();
        await dispatched.SettleAsync().OrHang("the theme-read run to settle");

        gate.Ran.Task.IsCompletedSuccessfully.Should().BeTrue("the run resolves its lifecycle from a live scope");
        gate.Ran.Task.Result.Should().Be(runId);
    }

    /// <summary>Mirrors <see cref="ActRun"/>: it resolves the run lifecycle from its own provider when it runs.</summary>
    private sealed class ScopeBoundActRun(IServiceProvider services, ScopeBoundActRun.Gate gate) : IActRun
    {
        public sealed class Gate
        {
            public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
            public TaskCompletionSource<string?> Ran { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public sealed class Lifecycle;

        public async Task<CommandResult> RunAsync(
            string project, string pipeline, IReadOnlyDictionary<string, object> seeds, TicketId? shownOnTicket = null,
            string? runId = null)
        {
            await gate.Release.Task;
            services.GetRequiredService<Lifecycle>(); // throws ObjectDisposedException from a disposed scope
            gate.Ran.TrySetResult(runId);
            return CommandResult.Ok("ran");
        }
    }
}
