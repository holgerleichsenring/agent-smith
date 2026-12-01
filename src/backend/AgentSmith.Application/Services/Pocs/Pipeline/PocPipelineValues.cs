using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Pocs.Pipeline;

/// <summary>2026-11-23-933dd: what a target's build pipeline is rendered from — its code folder (2026-12-01-ebf3a: the
/// Azure DevOps file lies there, in the source repo), the Trivy image, where the
/// image is pushed (&lt;login_server&gt;/&lt;repository&gt;, the poc and the sha appended by the push job) and the build
/// block's names and job timeouts. 2026-12-01-86a1: the agent pool every job runs on, null for the host's own
/// ubuntu-latest.</summary>
public sealed record PocPipelineValues(
    string Root, string TrivyImage, string RegistryHost, string ImageRepository, string? AgentPool = null)
{
    public static PocPipelineValues Of(PocTargetConfig target, PocScanConfig scan)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(scan);
        var registry = target.Registry ?? new PocRegistryConfig();
        return new PocPipelineValues(target.Root, scan.TrivyImageInUse(), registry.LoginServer,
            $"{registry.LoginServer}/{registry.Repository}", target.AgentPoolInUse());
    }
}
