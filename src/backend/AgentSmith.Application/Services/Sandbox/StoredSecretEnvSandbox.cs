using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using AgentSmith.Sandbox.Wire;

namespace AgentSmith.Application.Services.Sandbox;

/// <summary>
/// 2026-11-30-9f35b: stamps each Run step's environment with the stored secrets sandbox.secrets binds as <c>${NAME}</c> —
/// the project's own value, else the installation's, read when the step is sent, so a value set while the run waits
/// reaches its next command. Project-wide bindings reach every Run step, a repository's only the steps whose
/// <see cref="Step.SecretScope"/> names it. The value travels in the step, as a git token does (2026-10-02-5f89g); a
/// binding that resolves nowhere is left unset. Nothing but a Run step is touched. A variable the step already carries (a
/// git credential) is kept, a repository's binding goes before a project-wide one, and a repository's own Kubernetes
/// variable of the same name (<paramref name="kubernetes"/>) is left to the pod.
/// </summary>
public sealed class StoredSecretEnvSandbox(
    ISandbox inner, IReadOnlyList<StoredSecretBinding> bindings, string project, ISecretValues values,
    IReadOnlyList<SecretEnvBinding>? kubernetes = null) : ISandbox, ISandboxWrapper
{
    public ISandbox Inner => inner;

    public string JobId => inner.JobId;

    public Task<StepResult> RunStepAsync(Step step, IProgress<StepEvent>? progress, CancellationToken cancellationToken) =>
        inner.RunStepAsync(Stamped(step), progress, cancellationToken);

    public ValueTask DisposeAsync() => inner.DisposeAsync();

    internal Step Stamped(Step step)
    {
        if (step.Kind != StepKind.Run || bindings.Count == 0) return step;
        var env = new Dictionary<string, string>(step.Env ?? new Dictionary<string, string>(), StringComparer.Ordinal);
        foreach (var binding in Applying(step.SecretScope))
            if (!env.ContainsKey(binding.EnvName) && ValueOf(binding) is { } value)
                env[binding.EnvName] = value;
        return step with { Env = env };
    }

    // 2026-11-30-9f35d: an asked name takes the project's own value only.
    private string? ValueOf(StoredSecretBinding binding) =>
        !binding.ProjectOnly || values.SourceIn(project, binding.SecretName).Source == AgentSmith.Contracts.Models.SecretSource.Project
            ? values.ResolveIn(project, binding.SecretName) : null;

    // The step's repository's bindings first, then the project-wide ones a repository's Kubernetes variable does not override.
    private IEnumerable<StoredSecretBinding> Applying(string? scope)
    {
        var scoped = (kubernetes ?? []).Where(k => scope is not null && k.Repository == scope).Select(k => k.EnvName).ToHashSet(StringComparer.Ordinal);
        return bindings.Where(b => b.Repository is not null && string.Equals(b.Repository, scope, StringComparison.Ordinal))
            .Concat(bindings.Where(b => b.Repository is null && !scoped.Contains(b.EnvName)));
    }
}
