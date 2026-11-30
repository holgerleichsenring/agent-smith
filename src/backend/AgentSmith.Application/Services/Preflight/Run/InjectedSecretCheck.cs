using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Models.Preflight;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using AgentSmith.Application.Services.Sandbox;

namespace AgentSmith.Application.Services.Preflight.Run;

/// <summary>
/// 2026-08-28-b630: a declared credential actually arrived inside the sandbox that will use
/// it, asserted by name.
/// <para>
/// A backend that projects nothing reports NOT INJECTED rather than a failure. Only the pod
/// builder consumes the resolved secrets; the docker and in-process sandboxes carry no
/// secret handling at all, so failing there would turn every docker-tier run of a repository
/// that declares a credential red for a reason that has nothing to do with the repository.
/// </para>
/// </summary>
public sealed class InjectedSecretCheck(ISandboxSecretPresenceProbe probe) : IRunPreflightCheck
{
    private const string Lever =
        "the pod started, so the Secret resolved — check that the named key holds a value "
        + "and that the operator's Secret carries the entry sandbox.secrets names";

    public string Name => "injected-secrets";

    public bool NeedsSandbox => true;

    public async Task<RunPreflightFinding> RunAsync(
        PipelineContext pipeline, CancellationToken cancellationToken)
    {
        var sandboxes = Sandboxes(pipeline);
        var injecting = Injecting(sandboxes);
        if (injecting.Count > 0) return await ProbeAsync(injecting, Repos(pipeline), cancellationToken);

        var declared = DeclaredCount(pipeline);
        return declared == 0
            ? RunPreflightFinding.Pass(Name, "no credentials are declared — nothing to prove")
            : RunPreflightFinding.Warn(Name, NotInjected(declared, sandboxes.Count));
    }

    private async Task<RunPreflightFinding> ProbeAsync(
        IReadOnlyList<(string Key, ISandbox Sandbox, ResolvedSandboxSecrets Secrets)> injecting,
        IReadOnlyDictionary<string, string> repos, CancellationToken cancellationToken)
    {
        var (missing, unset) = (new List<string>(), new List<string>());
        foreach (var (key, sandbox, secrets) in injecting)
            foreach (var name in await probe.MissingAsync(sandbox, secrets, repos.GetValueOrDefault(key), cancellationToken))
                (IsStoredOnly(secrets, name) ? unset : missing).Add($"{key}: {name}");

        var declared = injecting.Sum(i => i.Secrets.Count);
        if (missing.Count > 0)
            return RunPreflightFinding.Fail(
                Name, "declared credential(s) did not arrive in the sandbox: " + string.Join(", ", missing), Lever);
        // 2026-11-30-9f35b: a ${NAME} variable with no value yet warns — a run may still ask for it.
        return unset.Count == 0
            ? RunPreflightFinding.Pass(Name, $"{declared} injected credential(s) present in {injecting.Count} sandbox(es)")
            : RunPreflightFinding.Warn(Name, "stored secret variable(s) have no value yet: " + string.Join(", ", unset), StoredLever);
    }

    private static bool IsStoredOnly(ResolvedSandboxSecrets secrets, string name) =>
        secrets.Stored.Any(s => s.EnvName == name) && !secrets.Env.Concat(secrets.RepoEnv).Any(k => k.EnvName == name);

    private const string StoredLever = "set the secret the ${NAME} reference names on the project's secrets tab";

    private static string NotInjected(int declared, int sandboxes) =>
        $"{declared} credential(s) are declared, and none of this run's {sandboxes} sandbox(es) "
        + "injects secrets — the credentials are NOT INJECTED on this backend rather than "
        + "missing from the repository, and a step that needs one will say so itself";

    private static IReadOnlyDictionary<string, ISandbox> Sandboxes(PipelineContext pipeline) =>
        pipeline.TryGet<IReadOnlyDictionary<string, ISandbox>>(
            ContextKeys.Sandboxes, out var sandboxes) && sandboxes is not null
            ? sandboxes
            : new Dictionary<string, ISandbox>(StringComparer.Ordinal);

    // 2026-11-25-9992d: the repository a key belongs to, so its scoped variables are tested as its commands see them.
    private static IReadOnlyDictionary<string, string> Repos(PipelineContext pipeline) =>
        pipeline.TryGet<IReadOnlyDictionary<string, string>>(ContextKeys.SandboxRepos, out var repos) && repos is not null
            ? repos
            : new Dictionary<string, string>(StringComparer.Ordinal);

    // The backend is the injecting one; the key's own sandbox (its repository's root) is what the probe runs through.
    private static IReadOnlyList<(string Key, ISandbox Sandbox, ResolvedSandboxSecrets Secrets)>
        Injecting(IReadOnlyDictionary<string, ISandbox> sandboxes) =>
        [.. sandboxes
            .Where(s => s.Value.Backend() is ISandboxSecretInjection)
            .Select(s => (s.Key, s.Value, ((ISandboxSecretInjection)s.Value.Backend()).InjectedSecrets))
            .Where(s => s.Item3.Count > 0)];

    // 2026-11-30-9f35b: only the Kubernetes declarations a pod injects; a ${NAME} reference rides on each step instead.
    private static int DeclaredCount(PipelineContext pipeline)
    {
        if (!pipeline.TryGet<ResolvedProject>(ContextKeys.ProjectConfig, out var project)) return 0;
        var secrets = project?.Sandbox?.Secrets;
        if (secrets is null) return 0;
        var stored = (secrets.Env ?? []).Values.Concat((secrets.RepoEnv ?? []).Values.SelectMany(r => (r ?? []).Values))
            .Count(value => SandboxSecretReference.TryParseStored(value, out _));
        return secrets.DeclaredCount() - stored;
    }
}
