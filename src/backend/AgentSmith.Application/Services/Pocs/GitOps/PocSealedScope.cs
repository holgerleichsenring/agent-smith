using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>2026-12-01-6f93: a template that places {sealed_variables} hands the ciphertexts to a chart that seals them
/// under a name of its own, so a strict seal — bound to poc-secrets — never opens there. Refused per target and template,
/// whether or not the PoC has a secret variable, at the deploy and as a Check template item.</summary>
public sealed class PocSealedScope
{
    public string? Refusal(PocTargetConfig target, PocPlacements placements)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(placements);
        if (!placements.HasSealed || target.Secrets.Scope != PocSecretScopes.Strict) return null;
        return $"the app template places {PocPlaceholders.SealedVariables}, which a chart seals under a name of its own; "
            + $"{PocSecretsConfig.ScopeKey} of target '{target.Name}' is {PocSecretScopes.Strict}, which binds each value to "
            + $"{PocSecretNames.Secrets}, so set it to {PocSecretScopes.NamespaceWide} or {PocSecretScopes.ClusterWide}";
    }
}
