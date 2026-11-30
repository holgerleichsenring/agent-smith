using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Models.Preflight;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Preflight.Run;

/// <summary>
/// 2026-08-28-b630: a credential the project declares is well-formed, unambiguous and
/// distinct in its mounts — decided from the declaration alone, so it costs no cluster call
/// and cannot leak a value.
/// <para>
/// The typo is the common defect and it is invisible until the auth command inside the
/// sandbox fails an hour in, reading there as a broken build rather than as a colon nobody
/// typed. Reading the cluster to check further is refused on three independent grounds:
/// the deployment's role grants no secrets so the call would 403, the API has no
/// existence-without-content read so granting it means granting every value in the
/// namespace, and a preflight check that throws is downgraded to a warning — the check
/// would report everything fine exactly in the deployments where it cannot look.
/// </para>
/// </summary>
public sealed class DeclaredSecretCheck(ISecretValues values) : IRunPreflightCheck
{
    private const string Lever =
        "write each credential as sandbox.secrets.env.<NAME>: '<secretName>:<key>' or '${<SECRET>}' (or under "
        + "sandbox.secrets.repo_env.<repo>.<NAME> for one repository) and give "
        + "every sandbox.secrets.files entry its own absolute mount, secret and key — a Kubernetes "
        + "Secret's value stays in the cluster and is never read from here";

    // 2026-11-16-f3fba: the key the operator sets and the value it expects.
    private static readonly EndDetail Detail = new(
        "The project's declared credentials", [], "sandbox.secrets.env.<NAME>", "'<secretName>:<key>'", "/config/projects");

    public string Name => "declared-secrets";

    public bool NeedsSandbox => false;

    public Task<RunPreflightFinding> RunAsync(
        PipelineContext pipeline, CancellationToken cancellationToken)
    {
        var project = pipeline.TryGet<ResolvedProject>(ContextKeys.ProjectConfig, out var p) ? p : null;
        var declared = project?.Sandbox?.Secrets;
        var count = declared?.DeclaredCount() ?? 0;
        if (count == 0)
            return Task.FromResult(RunPreflightFinding.Pass(
                Name, "no credentials are declared — nothing to check"));

        var problems = SandboxSecretDeclarationReview.Problems(declared, [.. project!.Repos.Select(r => r.Name)]);
        if (problems.Count > 0)
            return Task.FromResult(RunPreflightFinding.Fail(Name, string.Join("; ", problems), Lever) with { Detail = Detail });
        var unresolved = Unresolved(project.Name, declared!).ToList();
        return Task.FromResult(unresolved.Count == 0
            ? RunPreflightFinding.Pass(Name, $"{count} declared credential reference(s) well-formed")
            : RunPreflightFinding.Warn(Name, string.Join("; ", unresolved), UnresolvedLever) with { Detail = Detail });
    }

    // 2026-11-30-9f35b: a ${NAME} reference with no project and no installation value, named by field — never a value.
    private const string UnresolvedLever =
        "set the secret on the project's secrets tab (or as an installation secret); a command that needs it runs without it until then";

    private IEnumerable<string> Unresolved(string project, SandboxSecrets declared) =>
        (declared.Env ?? []).Select(e => ($"env['{e.Key}']", e.Value))
            .Concat((declared.RepoEnv ?? []).SelectMany(r => (r.Value ?? []).Select(e => ($"repo_env['{r.Key}']['{e.Key}']", e.Value))))
            .Where(d => SandboxSecretReference.TryParseStored(d.Value, out var name)
                && values.SourceIn(project, name!).Source is SecretSource.Missing or SecretSource.Unreadable)
            .Select(d => $"sandbox.secrets.{d.Item1} references {d.Value}, which has no readable project or installation value");
}
