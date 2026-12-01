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

    public static IReadOnlyList<RetiredConfigKey> All { get; } =
    [
        new("pocs.targets.*.registry.type", "2026-12-01", PocRegistryCredentialGone),
        new("pocs.targets.*.registry.pull_user", "2026-12-01", PocRegistryCredentialGone),
        new("pocs.targets.*.registry.pull_auth", "2026-12-01", PocRegistryCredentialGone),
        new("pocs.targets.*.registry.pull_mode", "2026-12-01", PocRegistryCredentialGone),
        new("pocs.targets.*.build", "2026-12-01", PocBuildFixed),
    ];
}
