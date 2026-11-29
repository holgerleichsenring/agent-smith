namespace AgentSmith.Contracts.Repairs;

/// <summary>
/// 2026-11-29-c7c2f: how a repair ended. Acted: the line says what was done. Not acted with a preview: the state moved
/// since the digest was taken, and the preview is the new one to confirm. Not acted without one: the repair is refused
/// on this state, and the line says why and what to do instead.
/// </summary>
public sealed record RepairReport(bool Acted, string Line, RepairPreview? Preview = null)
{
    public bool IsStale => !Acted && Preview is not null;
}
