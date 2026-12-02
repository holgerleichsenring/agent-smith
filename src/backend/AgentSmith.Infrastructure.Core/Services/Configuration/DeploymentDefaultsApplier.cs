using AgentSmith.Contracts.Constants;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Infrastructure.Core.Services.Configuration;

/// <summary>
/// p0281c: applies the single top-level <c>deployment:</c> pin (registry + version) as the
/// base for the sandbox agent image. Fills the sandbox-agent image fields only where the
/// operator left them unset, so the sandbox block still wins when present and a
/// deployment-only config drives the image from one knob. Runs on the raw config before
/// catalog resolution, so the image resolver reads the filled globals unchanged.
/// </summary>
public sealed class DeploymentDefaultsApplier
{
    public void Apply(RawAgentSmithConfig raw)
    {
        var deployment = raw.Deployment;
        if (string.IsNullOrWhiteSpace(deployment.Registry) && string.IsNullOrWhiteSpace(deployment.Version)) return;

        ApplySandbox(raw.Sandbox, deployment);
    }

    private static void ApplySandbox(SandboxGlobalConfig sandbox, DeploymentConfig deployment)
    {
        if (IsUnsetRegistry(sandbox.AgentRegistry) && !string.IsNullOrWhiteSpace(deployment.Registry))
            sandbox.AgentRegistry = deployment.Registry.Trim();
        if (string.IsNullOrWhiteSpace(sandbox.AgentVersion) && !string.IsNullOrWhiteSpace(deployment.Version))
            sandbox.AgentVersion = deployment.Version.Trim();
    }

    // The sandbox agent registry carries a non-empty built-in default, so "unset" means
    // blank OR still equal to that default — deployment.registry then takes authority.
    private static bool IsUnsetRegistry(string registry) =>
        AgentImageDefaults.Registry(registry) == AgentImageDefaults.DefaultRegistry;
}
