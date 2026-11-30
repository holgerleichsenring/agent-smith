using AgentSmith.Application.Services.Secrets;
using AgentSmith.Application.Services.TicketActs;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Services.Acts;

namespace AgentSmith.Server.Services.ProjectSecrets;

/// <summary>
/// 2026-11-30-9f35a: a project secret write starts a project-secrets run — the route never writes a value itself. The
/// project's config row, the rules, the store's master key and that the configuration resolves the project are checked
/// before anything runs; then the run goes through IActRun on the project itself, in memory, never queued — a value is
/// in its seed. A failed run answers 422 with its line.
/// </summary>
internal sealed class ProjectSecretLauncher(
    IActRun runs, ProjectSecretRules rules, ISecretVault vault, IProjectConfigRows rows, ProjectSpelling spelling,
    IStartupFindings findings)
{
    public async Task<(ProjectSecretsAnswer? Answer, ProjectSecretRefusal? Refusal)> RunAsync(
        string name, IReadOnlyList<ProjectSecretEntry> entries, string person, CancellationToken ct)
    {
        var project = spelling.Of(name);
        if (await rows.IdOfAsync(project, ct) is not { } id) return (null, ProjectSecretRefusal.NotFound);
        if (await CheckAsync(project, id, entries, ct) is { } refusal) return (null, refusal);
        var slot = new ActSlot<ProjectSecretWriteReport>();
        var result = await runs.RunAsync(project, PipelinePresets.ProjectSecretsName, new Dictionary<string, object>
        {
            [ContextKeys.ProjectSecretWrite] = new ProjectSecretWrite(id, entries, person), [ContextKeys.ProjectSecretReport] = slot,
        });
        var (runId, line) = slot.IsSet ? (slot.Value!.RunId, slot.Value.Line) : (string.Empty, result.Message);
        return result.IsSuccess
            ? (new ProjectSecretsAnswer(runId, line), null)
            : (null, new ProjectSecretRefusal(StatusCodes.Status422UnprocessableEntity, runId.Length > 0 ? $"{line} (run {runId})" : line));
    }

    private async Task<ProjectSecretRefusal?> CheckAsync(
        string project, long id, IReadOnlyList<ProjectSecretEntry> entries, CancellationToken ct)
    {
        var held = (await vault.StatesAsync(SecretScope.Project(id), ct)).Select(s => s.Name);
        if (rules.Problems(entries, held) is { Count: > 0 } problems)
            return new ProjectSecretRefusal(StatusCodes.Status400BadRequest, string.Join(" ", problems));
        if (vault.Unavailable is { } unavailable)
            return new ProjectSecretRefusal(StatusCodes.Status503ServiceUnavailable, $"A project secret cannot be stored now: {unavailable}");
        return spelling.IsConfigured(project) ? null
            : new ProjectSecretRefusal(StatusCodes.Status409Conflict, Unresolved(project));
    }

    private string Unresolved(string project)
    {
        var blocking = findings.All.Where(f => f.IsBlocking && ConfigNames.AreSame(f.Project, project)).Select(f => f.Reason).ToList();
        return $"The configuration does not resolve project '{project}', so no run of it can start: "
            + (blocking.Count > 0 ? string.Join(" ", blocking) : "it has no usable configuration block.");
    }
}
