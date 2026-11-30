using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Admin;
using AgentSmith.Application.Services.Secrets;
using AgentSmith.Application.Services.TicketActs;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-11-30-9f35a: the project-secrets run's one step. The seed leaves the context as soon as it is read, so no later
/// step, checkpoint or failure report holds a value; a config row that is not the run's project's is refused; the rules
/// are checked again against what the project holds; then each name is written through SecretWrite in the project's
/// scope (no catalog entry is added), and a write reloads the configuration and tells the other replicas, as the
/// installation's secret run does. Who may write was decided by the route that started the run. Names only.
/// </summary>
public sealed class WriteProjectSecretsHandler(
    SecretWrite write, ISecretVault vault, IProjectConfigRows rows, ProjectSecretRules rules, IConfigStore store,
    ConfigChangedSignal signal) : ICommandHandler<WriteProjectSecretsContext>
{
    public async Task<CommandResult> ExecuteAsync(WriteProjectSecretsContext context, CancellationToken cancellationToken)
    {
        var pipeline = context.Pipeline;
        if (!pipeline.TryGet<ProjectSecretWrite>(ContextKeys.ProjectSecretWrite, out var seed) || seed is null)
            return CommandResult.Fail("A project-secrets run has no write — only the project secrets route starts one.");
        pipeline.Remove(ContextKeys.ProjectSecretWrite);
        var runId = pipeline.TryGet<string>(ContextKeys.RunId, out var id) ? id ?? string.Empty : string.Empty;
        if (await rows.IdOfAsync(context.Project.Name, cancellationToken) != seed.ProjectEntityId)
            return Report(pipeline, runId, CommandResult.Fail($"Config row {seed.ProjectEntityId} is not project '{context.Project.Name}'s; nothing was written."));
        var scope = SecretScope.Project(seed.ProjectEntityId);
        var held = (await vault.StatesAsync(scope, cancellationToken)).Select(s => s.Name);
        if (rules.Problems(seed.Entries, held) is { Count: > 0 } problems)
            return Report(pipeline, runId, CommandResult.Fail(string.Join(" ", problems)));
        var (written, failure) = await WriteAsync(seed, scope, runId, cancellationToken);
        if (written > 0) await ReloadAsync(seed.Person);
        return Report(pipeline, runId, failure is null
            ? CommandResult.Ok($"The secrets of project '{context.Project.Name}' were written by {seed.Person} in run {runId}: "
                + $"{string.Join(", ", seed.Entries)}.")
            : CommandResult.Fail(written > 0 ? $"{failure} The names before it were written." : failure));
    }

    private async Task<(int Written, string? Failure)> WriteAsync(
        ProjectSecretWrite seed, SecretScope scope, string runId, CancellationToken ct)
    {
        var written = 0;
        foreach (var entry in seed.Entries)
        {
            var operation = entry.IsDelete ? SecretWriteRequest.Delete : SecretWriteRequest.Set;
            var report = await write.RunAsync(new SecretWriteRequest(entry.Name, operation, entry.Value, seed.Person, scope), runId, ct);
            if (!report.Written) return (written, report.Line);
            written++;
        }
        return (written, null);
    }

    // As the installation's secret run: this replica's runs and masker read the new values, and the others are told.
    private async Task ReloadAsync(string person)
    {
        store.Load();
        await signal.SignalAsync("secret-store", person);
    }

    private static CommandResult Report(PipelineContext pipeline, string runId, CommandResult result)
    {
        if (pipeline.TryGet<ActSlot<ProjectSecretWriteReport>>(ContextKeys.ProjectSecretReport, out var slot))
            slot?.Set(new ProjectSecretWriteReport(runId, result.Message));
        return result;
    }
}
