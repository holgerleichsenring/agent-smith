using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Runs;

namespace AgentSmith.Application.Services.Secrets;

/// <summary>
/// 2026-11-23-933dg: opens a run's mask frame at its start with the secret variables of the PoCs its project holds, so
/// the run's trace and model calls — written on the run's flow through the one SecretMasker — replace them; a run of
/// any other project opens an empty frame. PoC values are read when the run starts. <see cref="Begin"/> is synchronous
/// on purpose: an AsyncLocal set inside an async method would end with that method instead of reaching the run.
/// 2026-11-30-9f35a: the one frame also names the run's project, whose own stored values the masker reads live.
/// </summary>
public sealed class RunMasking(RunMaskFrame frame, IPocMaskValues values)
{
    public Task<IReadOnlyList<string>> ValuesAsync(string project, CancellationToken ct) => values.ForProjectAsync(project, ct);

    public IDisposable Begin(string project, IReadOnlyList<string> pocValues) => frame.Begin(pocValues, project);
}
