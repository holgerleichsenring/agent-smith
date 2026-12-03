using AgentSmith.Domain.Models;
using AgentSmith.Server.Services.Acts;

namespace AgentSmith.Tests.Server.Theme;

/// <summary>2026-12-03-2ab4d: an <see cref="IActRun"/> that records each start and holds it until released.</summary>
public sealed class HeldActRun : IActRun
{
    private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private readonly TaskCompletionSource<(string Pipeline, string? RunId, IReadOnlyDictionary<string, object> Seeds)> _first =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Completes with the first run started.</summary>
    public Task<(string Pipeline, string? RunId, IReadOnlyDictionary<string, object> Seeds)> FirstStarted => _first.Task;

    public void Release() => _release.TrySetResult();

    public async Task<CommandResult> RunAsync(
        string project, string pipeline, IReadOnlyDictionary<string, object> seeds, TicketId? shownOnTicket = null,
        string? runId = null)
    {
        _first.TrySetResult((pipeline, runId, seeds));
        await _release.Task;
        return CommandResult.Ok("released");
    }
}
