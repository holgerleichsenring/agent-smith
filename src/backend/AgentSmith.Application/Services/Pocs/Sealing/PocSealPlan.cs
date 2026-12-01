using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Sealing;

/// <summary>2026-11-23-933dg: what one PoC's seal is made of — the provider, the namespace and its secret variables.
/// 2026-12-01-3515a: no pull secret; the cluster pulls by itself. 2026-12-01-6f93: and the target's scope.</summary>
public sealed record PocSealPlan(
    IPocSecretProvider Provider, string Namespace, string Scope, IReadOnlyDictionary<string, SecretInput> Secrets)
{
    public bool HasAnything => Secrets.Count > 0;

    public PocSealInputs Inputs(string certificateFingerprint) => new(Provider.Name, certificateFingerprint, Namespace, Scope, Secrets);
}
