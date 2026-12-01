using AgentSmith.Contracts.Providers;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>2026-11-23-c81eb: one plan of a PoC at the branch head — the app template read, rendered and planned. The
/// commit asks it again from the new head when another commit landed first. 2026-11-30-c7d6: it says whether the render
/// placed the variables checksum. 2026-12-01-f674: planned as the PoC's one file (<see cref="PocDeployFilePlan"/>).</summary>
/// <remarks>2026-12-01-6f93: a placed {sealed_variables} under a strict scope is refused here (<see cref="PocSealedScope"/>).</remarks>
public sealed class PocGitOpsPlanner(PocTemplateRead template, PocAppRender render, PocDeployFilePlan files, PocSealedScope scope)
{
    public async Task<(PocDeployChanges? Plan, IReadOnlyList<string> Skipped, bool ChecksumPlaced, string? Refusal)> PlanAsync(
        ISourceProvider provider, BranchName branch, PocRenderInput input, PocDeployPaths paths, int maxFiles, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        var (read, unread) = await template.ReadAsync(provider, branch, input.Target, maxFiles, ct);
        if (read is null) return (null, [], false, unread);
        var (rendered, refused) = render.Render(read, input);
        if (rendered is null) return (null, read.Skipped, false, refused);
        if (scope.Refusal(input.Target, rendered.Placements) is { } strict) return (null, read.Skipped, false, strict);
        var (plan, unplanned) = await files.PlanAsync(provider, branch, paths, rendered, input.Seal, maxFiles, ct);
        return (plan, read.Skipped, rendered.ChecksumPlaced, unplanned);
    }
}
