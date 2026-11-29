namespace AgentSmith.Application.Services.Admin.Repairs;

/// <summary>
/// 2026-11-29-c7c2f: what a repair would do on the state read now — the changes, line by line, and the state they were
/// computed from (compact lines, hashed into the digest and recorded by the run) — or the refusal saying why it does not.
/// </summary>
public sealed record RepairPlan(string? Refusal, IReadOnlyList<string> Changes, IReadOnlyList<string> State)
{
    public static RepairPlan Refused(string why) => new(why, [], []);

    public static RepairPlan Of(IReadOnlyList<string> changes, IReadOnlyList<string> state) => new(null, changes, state);
}
