namespace AgentSmith.Server.Services.Events;

/// <summary>
/// 2026-11-29-c7c2a: picks the reader of one named run document — result, plan, spec or analysis. A name that
/// is none of the four reads nothing, the same answer as a run that has no such document.
/// </summary>
public sealed class RunDocumentReader(
    ResultMarkdownReader result, PlanMarkdownReader plan, SpecMarkdownReader spec, AnalyzeMarkdownReader analysis)
{
    public Task<string?> ReadAsync(string runId, string name, CancellationToken ct) => name switch
    {
        RunDocumentNames.Result => result.ReadAsync(runId, ct),
        RunDocumentNames.Plan => plan.ReadAsync(runId, ct),
        RunDocumentNames.Spec => spec.ReadAsync(runId, ct),
        RunDocumentNames.Analysis => analysis.ReadAsync(runId, ct),
        _ => Task.FromResult<string?>(null),
    };
}
