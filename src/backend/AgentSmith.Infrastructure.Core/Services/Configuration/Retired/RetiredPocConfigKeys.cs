using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Infrastructure.Core.Services.Configuration.Retired;

/// <summary>
/// 2026-12-01-ebf3b: the retired keys of the pocs block — rows of <see cref="RetiredConfigKeys"/>, kept apart so the one
/// table stays readable as the PoC settings shrink.
/// </summary>
public static class RetiredPocConfigKeys
{
    private const string PocRegistryCredentialGone =
        "codeably holds no registry pull credential for PoCs: the cluster pulls by itself (2026-12-01-3515a). The registry "
        + "block keeps login_server and repository (and, 2026-12-01-ebf3b, the push credential for Azure DevOps); a save "
        + "drops the key.";

    private const string PocBuildFixed =
        "The PoC build's names and timings are fixed now (2026-12-01-ebf3b): the Azure DevOps pipeline is poc-build-<target>, "
        + "created by Install with the registry's push_user and push_password as secret variables; GitHub and GitLab keep "
        + "the environment poc-push and the secrets POC_REGISTRY_USER and POC_REGISTRY_PASSWORD. A save drops the block.";

    private const string PocTemplateCarries =
        "codeably no longer fills or sets it (2026-12-01-ebf3c): the app template carries it. An installed template already "
        + "holds the quota, container resources and NetworkPolicy values Install wrote; the Ingress class "
        + "(spec.ingressClassName), auth annotations (metadata.annotations), TLS (the cert-manager.io/cluster-issuer "
        + "annotation and spec.tls) and proxy variables (env HTTP_PROXY, HTTPS_PROXY, NO_PROXY) were set at every commit and "
        + "must be written into the template, or the next commit of each PoC drops them. A save drops the key.";

    private const string PocApplicationSetGone =
        "codeably writes no ApplicationSet any more (2026-12-01-f674): each PoC is one file <deploy_root>/<poc>.yaml that your "
        + "own app-of-apps Application over the deploy root deploys, and the argo block is read-only status (url, "
        + "token_secret, project, token_warn_days). Delete the old ApplicationSet and its poc-* Applications on Argo CD "
        + "with --cascade=false before the upgrade, or their finalizer prunes each PoC when its folder goes. A save drops the key.";

    private const string PocUnseenDeleteGone =
        "an expired PoC is no longer stopped first and deleted later (2026-12-02-765fc): on expiry the lifetime pass deletes "
        + "only its deployment, whether its owner saw a reminder or not, and the PoC stays until someone deletes it. A save "
        + "drops the key.";

    public static IReadOnlyList<RetiredConfigKey> All { get; } =
    [
        new("pocs.lifetime.unseen_delete_after_days", "2026-12-02", PocUnseenDeleteGone),
        new("pocs.targets.*.registry.type", "2026-12-01", PocRegistryCredentialGone),
        new("pocs.targets.*.registry.pull_user", "2026-12-01", PocRegistryCredentialGone),
        new("pocs.targets.*.registry.pull_auth", "2026-12-01", PocRegistryCredentialGone),
        new("pocs.targets.*.registry.pull_mode", "2026-12-01", PocRegistryCredentialGone),
        new("pocs.targets.*.build", "2026-12-01", PocBuildFixed),
        new("pocs.targets.*.ingress", "2026-12-01", PocTemplateCarries),
        new("pocs.targets.*.auth", "2026-12-01", PocTemplateCarries),
        new("pocs.targets.*.network", "2026-12-01", PocTemplateCarries),
        new("pocs.targets.*.quota", "2026-12-01", PocTemplateCarries),
        new("pocs.targets.*.container", "2026-12-01", PocTemplateCarries),
        new("pocs.targets.*.argo.namespace", "2026-12-01", PocApplicationSetGone),
        new("pocs.targets.*.argo.destination_server", "2026-12-01", PocApplicationSetGone),
        new("pocs.targets.*.argo.repo_url", "2026-12-01", PocApplicationSetGone),
        new("pocs.targets.*.argo.install_application_set", "2026-12-01", PocApplicationSetGone),
        new("pocs.targets.*.argo.application_set", "2026-12-01", PocApplicationSetGone),
        new("pocs.targets.*.argo.generator_requeue_seconds", "2026-12-01", PocApplicationSetGone),
    ];
}
