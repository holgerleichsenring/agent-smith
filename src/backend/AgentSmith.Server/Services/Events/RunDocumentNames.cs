namespace AgentSmith.Server.Services.Events;

/// <summary>2026-11-29-c7c2a: the names a run document is read by on GET /api/runs/{runId}/documents/{name}.</summary>
public static class RunDocumentNames
{
    public const string Result = "result";
    public const string Plan = "plan";
    public const string Spec = "spec";
    public const string Analysis = "analysis";
}
