using AgentSmith.Contracts.Models;

namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-11-23-933dg: everything a PoC's sealed files are made from — the provider, the certificate's
/// fingerprint, the namespace and every secret variable (2026-12-01-3515a: no registry input any more). Set times and
/// key ids are not inputs, so a re-wrap leaves the fingerprint as it was. 2026-12-01-6f93: and the
/// scope (<see cref="PocSecretScopes"/>), so a scope change re-seals.</summary>
public sealed record PocSealInputs(
    string Provider, string CertificateFingerprint, string Namespace, string Scope, IReadOnlyDictionary<string, SecretInput> Secrets);
