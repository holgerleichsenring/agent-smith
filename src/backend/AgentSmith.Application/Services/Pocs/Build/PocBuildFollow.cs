using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Reviews;

namespace AgentSmith.Application.Services.Pocs.Build;

/// <summary>
/// 2026-11-23-933dd: follows a build run on its host — read every few seconds until it is no longer pending, up to the
/// build's deadline (queue + build + scan + push minutes); past it the step fails naming the deadline and why. The host's
/// pipeline keeps running; a retry follows it through the stored run id. 2026-12-01-ebf3b: the timings are fixed
/// (<see cref="PocBuildDefaults"/>), and a run still pending past the queue time is asked whether it waits for an approval
/// or a permit — then the step ends at once saying where to approve it.
/// </summary>
public sealed class PocBuildFollow(TimeProvider clock)
{
    public async Task<(PipelineRunState? State, string? Problem)> FollowAsync(
        IPipelineRunner runner, string runId, PocBuildJob job, CiReadRequest bounds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(runner);
        ArgumentNullException.ThrowIfNull(job);
        var started = clock.GetUtcNow();
        var (askFrom, deadline) = (started.AddMinutes(PocBuildDefaults.QueueMinutes), started.AddMinutes(PocBuildDefaults.DeadlineMinutes));
        while (true)
        {
            var state = await runner.ReadAsync(runId, bounds, ct);
            if (state.State != CiStates.Pending) return (state, null);
            var now = clock.GetUtcNow();
            if (now >= askFrom && await runner.AwaitsApprovalAsync(runId, ct)) return (null, Waiting(state.Url));
            if (now >= deadline) return (null, Late(state.Url));
            await Task.Delay(TimeSpan.FromSeconds(PocBuildDefaults.PollSeconds), clock, ct);
        }
    }

    private static string Waiting(string url) =>
        "the run waits for an approval or a permit in Azure DevOps (a first use of the agent pool or another protected "
        + $"resource): open {url}, approve it, then deploy again";

    private static string Late(string url) =>
        $"the build did not finish within {PocBuildDefaults.DeadlineMinutes} minutes, the fixed queue, build, scan and push "
        + $"times: the host never finished the build; see {url}";
}
