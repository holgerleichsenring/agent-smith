using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Sandbox;

/// <inheritdoc />
public sealed class SandboxSecretsResolver : ISandboxSecretsResolver
{
    public ResolvedSandboxSecrets Resolve(SandboxConfig? sandbox)
    {
        var secrets = sandbox?.Secrets;
        if (secrets is null) return ResolvedSandboxSecrets.Empty;

        // 2026-11-30-9f35b: a ${NAME} value is a stored secret, split off — the pod spec never carries it.
        var declared = (secrets.Env ?? []).Select(e => (Var: e.Key, e.Value, Repo: (string?)null, Field: $"env['{e.Key}']"))
            .Concat((secrets.RepoEnv ?? []).SelectMany(repo => (repo.Value ?? [])
                .Select(e => (Var: e.Key, e.Value, Repo: (string?)repo.Key, Field: $"repo_env['{repo.Key}']['{e.Key}']"))))
            .ToList();
        var kubernetes = declared.Where(d => !SandboxSecretReference.TryParseStored(d.Value, out _))
            .Select(d => new SecretEnvBinding(d.Var, ParseRef(d.Value, d.Field), d.Repo)).ToList();
        var files = (secrets.Files ?? []).Select(ToFileMount).ToList();
        return new ResolvedSandboxSecrets([.. kubernetes.Where(b => b.Repository is null)], files,
            [.. kubernetes.Where(b => b.Repository is not null)]) { Stored = Stored(declared) };
    }

    private static List<StoredSecretBinding> Stored(IEnumerable<(string Var, string Value, string? Repo, string Field)> declared) =>
        [.. declared.Select(d => SandboxSecretReference.TryParseStored(d.Value, out var name) ? new StoredSecretBinding(d.Var, name!, d.Repo) : null)
            .OfType<StoredSecretBinding>()];

    private static SecretFileMount ToFileMount(SandboxSecretFile file) =>
        new(file.Mount, new SecretRef(file.Secret, file.Key));

    // The env reference is "secretName:key" — a single colon splits the two. Anything else
    // is an operator typo we refuse loudly rather than guess around; the reading itself
    // lives in SandboxSecretReference so the preflight check and this call site cannot
    // disagree about which reference is well-formed. 2026-08-28-b630: the message names the
    // VARIABLE and not what was written into it — a field an operator mistyped may hold the
    // value they meant to reference.
    private static SecretRef ParseRef(string value, string field)
    {
        if (!SandboxSecretReference.TryParse(value, out var parsed))
            throw new ArgumentException(
                $"sandbox.secrets.{field} must be 'secretName:key' or '${{NAME}}'.", nameof(value));
        return parsed!;
    }
}
