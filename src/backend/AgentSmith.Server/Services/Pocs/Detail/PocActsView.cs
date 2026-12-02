namespace AgentSmith.Server.Services.Pocs.Detail;

/// <summary>2026-11-23-c81ed: which acts the detail page offers — PocActPlan's table for the PoC's state, all false for a
/// caller who may not act on it. 2026-12-02-765fb: Delete deletes the deployment, Remove the PoC.</summary>
internal sealed record PocActsView(bool Stop, bool Start, bool Rollback, bool Apply, bool Delete, bool Remove);
