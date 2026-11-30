namespace AgentSmith.Contracts.Runs;

/// <summary>
/// 2026-11-23-933dg: the values one run masks beside the installation's — a PoC project's secret variables — on an
/// <see cref="AsyncLocal{T}"/>, exactly as MaterializingSecrets holds a materialization's secrets: a frame begun on a
/// run's flow is seen by that flow only, so a run of another project, on any thread, sees an empty frame. Nothing shared
/// is mutated; ending a frame restores the enclosing one. 2026-11-30-9f35a: the frame also names the run's project, so
/// the masker reads that project's own stored values live at each call — a value written while the run waits is masked
/// from its next call on, and no other project's value is.
/// </summary>
public sealed class RunMaskFrame
{
    private readonly AsyncLocal<Frame?> _current = new();

    /// <summary>This flow's values, longest first; empty outside a frame.</summary>
    public IReadOnlyList<string> Current => _current.Value?.Values ?? [];

    /// <summary>2026-11-30-9f35a: the project whose run this flow is; null outside a run's frame.</summary>
    public string? Project => _current.Value?.Project;

    public IDisposable Begin(IEnumerable<string> values, string? project = null)
    {
        ArgumentNullException.ThrowIfNull(values);
        var previous = _current.Value;
        _current.Value = new Frame(SecretMasker.Order(values), project);
        return new Scope(() => _current.Value = previous);
    }

    private sealed record Frame(IReadOnlyList<string> Values, string? Project);

    private sealed class Scope(Action end) : IDisposable
    {
        public void Dispose() => end();
    }
}
