using AgentSmith.Application.Services;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Services.Acts;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Theme;

/// <summary>
/// 2026-12-03-2ab4d: starts a theme-read run on the installation through <see cref="IActRun"/> and answers its run id
/// without awaiting it — a vision call and a retry outlive the dashboard's proxy, so the page follows the run's events.
/// The run is off the request: no caller's token reaches it and no ambient context flows into it; how it ended is
/// logged, and the started task is handed to <see cref="IDispatchedWork"/> where one is registered.
/// </summary>
public sealed class ThemeReadRun(
    IActRun runs, TimeProvider clock, ILogger<ThemeReadRun> logger, IDispatchedWork? observed = null)
{
    public string Start(IReadOnlyList<DialogImage> images)
    {
        ArgumentNullException.ThrowIfNull(images);
        var runId = RunIdGenerator.Generate(clock.GetUtcNow());
        using (ExecutionContext.SuppressFlow())
        {
            var work = Task.Run(() => RunAsync(runId, images), CancellationToken.None);
            observed?.Started(work);
        }
        return runId;
    }

    private async Task RunAsync(string runId, IReadOnlyList<DialogImage> images)
    {
        try
        {
            var result = await runs.RunAsync(InstallationScope.Name, PipelinePresets.ThemeReadName,
                new Dictionary<string, object> { [ContextKeys.ThemeReadImages] = images }, runId: runId);
            logger.LogInformation("Theme-read run {RunId} ended: {Success} {Message}", runId, result.IsSuccess, result.Message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Theme-read run {RunId} could not be run", runId);
        }
    }
}
