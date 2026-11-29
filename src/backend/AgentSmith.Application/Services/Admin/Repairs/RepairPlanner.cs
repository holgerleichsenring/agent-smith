using AgentSmith.Contracts.Repairs;

namespace AgentSmith.Application.Services.Admin.Repairs;

/// <summary>
/// 2026-11-29-c7c2f: previews a repair and applies a confirmed one. The route previews (a read) and the repair run's step
/// applies: the plan is read again there, its digest compared with the confirmed one, and only a match acts — a stale
/// digest acts on nothing and answers the new preview.
/// </summary>
public sealed class RepairPlanner(IEnumerable<IRepairKind> kinds)
{
    /// <summary>The preview of the repair on the state now (not acted), or its refusal.</summary>
    public async Task<RepairReport> PreviewAsync(string kind, RepairTarget target, CancellationToken ct)
    {
        if (Find(kind) is not { } repair) return Unknown(kind);
        var plan = await repair.PlanAsync(target, ct);
        return plan.Refusal is { } refused ? new RepairReport(false, refused) : Preview(kind, target, plan, "Confirm with the digest to act.");
    }

    public async Task<RepairReport> ApplyAsync(RepairRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (Find(request.Kind) is not { } repair) return Unknown(request.Kind);
        var plan = await repair.PlanAsync(request.Target, ct);
        if (plan.Refusal is { } refused) return new RepairReport(false, refused);
        if (!string.Equals(RepairDigest.Of(request.Kind, request.Target, plan.State), request.Digest, StringComparison.Ordinal))
            return Preview(request.Kind, request.Target, plan, "The state moved since the digest was taken; nothing was acted on. This is the new preview.");
        if (await repair.ActAsync(request, plan, ct) is not { } done)
            return await MovedAsync(repair, request, ct);
        return new RepairReport(true, $"{done} Acted on: {string.Join("; ", plan.State)}.");
    }

    private async Task<RepairReport> MovedAsync(IRepairKind repair, RepairRequest request, CancellationToken ct)
    {
        var plan = await repair.PlanAsync(request.Target, ct);
        return plan.Refusal is { } refused
            ? new RepairReport(false, refused)
            : Preview(request.Kind, request.Target, plan, "The state moved while acting; nothing was acted on. This is the new preview.");
    }

    private IRepairKind? Find(string kind) => kinds.FirstOrDefault(k => string.Equals(k.Kind, kind, StringComparison.Ordinal));

    private static RepairReport Preview(string kind, RepairTarget target, RepairPlan plan, string line) =>
        new(false, line, new RepairPreview(kind, plan.Changes, RepairDigest.Of(kind, target, plan.State)));

    private static RepairReport Unknown(string kind) =>
        new(false, $"'{kind}' is no repair; the repairs are {string.Join(", ", RepairKinds.All)}.");
}
