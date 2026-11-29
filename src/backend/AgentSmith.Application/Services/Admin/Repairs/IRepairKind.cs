using AgentSmith.Contracts.Repairs;

namespace AgentSmith.Application.Services.Admin.Repairs;

/// <summary>
/// 2026-11-29-c7c2f: one kind of repair — the plan it reads off the state it would act on (what would change, or why it
/// is refused) and the act itself, taken only once the confirmed digest matched that plan.
/// </summary>
public interface IRepairKind
{
    string Kind { get; }

    Task<RepairPlan> PlanAsync(RepairTarget target, CancellationToken ct);

    /// <summary>Acts on the planned state and says what was done; null when the state moved under the act, so nothing was.</summary>
    Task<string?> ActAsync(RepairRequest request, RepairPlan plan, CancellationToken ct);
}
