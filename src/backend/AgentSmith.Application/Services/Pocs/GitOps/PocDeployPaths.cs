using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>2026-12-01-f674: where a PoC lives in the GitOps repo — its one file, and its folder of the folder-per-PoC
/// model (null with an empty deploy_root), which the next commit deletes.</summary>
public sealed record PocDeployPaths(string Poc, string File, string? LegacyFolder)
{
    public static PocDeployPaths Of(PocTargetConfig target, string poc)
    {
        ArgumentNullException.ThrowIfNull(target);
        return new(poc, target.DeployFile(poc), target.LegacyDeployFolder(poc));
    }

    /// <summary>2026-12-01-d644a: the sparse-clone paths a job on this PoC reads and writes — its file and its old folder.</summary>
    public IReadOnlyList<string> Patterns() => LegacyFolder is null ? [File] : [File, LegacyFolder + "/"];
}
