using System.Text.Json;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Services;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Resume;

/// <summary>
/// p0327: serializes the DATA entries of a PipelineContext as
/// <c>[{k, t, v}]</c> (key, assembly-qualified runtime type, payload JSON).
/// Live objects are excluded by key (<see cref="ExcludedKeys"/>) — sandbox
/// handles, the borrowed coordinator, pricing/catalog bindings, the park markers —
/// and anything else that fails to serialize is skipped with a warning: those entries
/// are re-established on resume by the normal pipeline seeding + re-provisioning.
/// 2026-09-03-3c07: an excluded key is excluded in BOTH directions — a checkpoint
/// written before a key joined the list is read as if it had been.
/// </summary>
public sealed class PipelineContextSerializer(
    ILogger<PipelineContextSerializer> logger) : IPipelineContextSerializer
{
    // Live handles + values ExecutePipelineUseCase re-derives on every launch.
    // ContextKeys.Repos is deliberately NOT here: a ScopeRepos-narrowed list is
    // run state and must win over the standard all-repos seed on resume.
    // 2026-09-03-3c07: BOTH park markers are live state of the leg that parked. The
    // master's was captured (it is set before the checkpoint is written) and restored,
    // so the executor read the resumed run as still parked at its first command.
    private static readonly HashSet<string> ExcludedKeys = new(StringComparer.Ordinal)
    {
        ContextKeys.Sandbox, ContextKeys.Sandboxes, ContextKeys.SandboxCoordinator,
        ContextKeys.SandboxRepos, ContextKeys.SandboxDiscoveries, ContextKeys.SandboxContexts,
        ContextKeys.Repository, ContextKeys.ProjectConfig, ContextKeys.ResolvedPipeline,
        ContextKeys.CatalogResolution, ContextKeys.ConceptVocabulary, ContextKeys.ConfigDir,
        ContextKeys.SpecDialogReplySlot, ContextKeys.ActiveStep, ContextKeys.SpecDialogDesignSources,
        ContextKeys.SpecDialogProject, ContextKeys.RunTemplateScopes, ContextKeys.SpecDialogThread, // + 54beb
        ContextKeys.SubAgentTeam, // 2026-11-18-c8e2d
        ContextKeys.RemainingCommands, ContextKeys.PipelineExecutionCount,
        ContextKeys.WaitingForInput, ContextKeys.OpenQuestionsAwaitingAnswer,
        ContextKeys.ResumedDialogueAnswer, ContextKeys.ResumeCheckpoint,
        ContextKeys.DialogueHotWaitSeconds, ContextKeys.DialogueApprovalTimeoutSeconds,
        "ProjectPricing", "PipelineCostCap", "ModelPricingResolver", "PipelineCostTracker",
        ContextKeys.RecordedCalls, ContextKeys.SecretWriteRequest, ContextKeys.PocVariableWrite, ContextKeys.ProjectSecretWrite, // 2026-11-17-7c9bc; f3a8d, 933dg, 9f35a: a value never reaches a checkpoint
        ContextKeys.PocTransferReport, ContextKeys.ThemeReadImages, // bfd2a: file contents for the route; 2ab4d: screenshots are never stored
    };

    public string Serialize(PipelineContext context)
    {
        var entries = new List<SerializedEntry>();
        foreach (var (key, value) in context.Snapshot())
        {
            if (ExcludedKeys.Contains(key)) continue;
            var entry = TrySerializeEntry(key, value);
            if (entry is not null) entries.Add(entry);
        }
        return JsonSerializer.Serialize(entries);
    }

    public void Restore(string serialized, PipelineContext into)
    {
        var entries = JsonSerializer.Deserialize<List<SerializedEntry>>(serialized) ?? [];
        var restored = entries.Count(entry => TryRestoreEntry(entry, into));
        logger.LogInformation(
            "Restored {Restored}/{Total} checkpointed context entries", restored, entries.Count);
    }

    public IReadOnlyList<string> Unresolvable(string serialized) =>
        [.. (JsonSerializer.Deserialize<List<SerializedEntry>>(serialized) ?? [])
            .Where(e => !ExcludedKeys.Contains(e.K) && Type.GetType(e.T, throwOnError: false) is null)
            .Select(e => $"{e.K} ({e.T})")];

    private SerializedEntry? TrySerializeEntry(string key, object value)
    {
        try
        {
            var (type, writable) = CheckpointType.Of(value);
            return new SerializedEntry(key, type.AssemblyQualifiedName!,
                JsonSerializer.Serialize(writable, type));
        }
        catch (Exception ex) when (ex is NotSupportedException or JsonException or InvalidOperationException)
        {
            logger.LogWarning(ex,
                "Context entry '{Key}' ({Type}) is not serializable — excluded from the checkpoint",
                key, value.GetType().Name);
            return null;
        }
    }

    private bool TryRestoreEntry(SerializedEntry entry, PipelineContext into)
    {
        if (ExcludedKeys.Contains(entry.K))
        {
            logger.LogInformation("Checkpointed entry '{Key}' is live state of the leg that parked — dropped", entry.K);
            return false;
        }
        var type = Type.GetType(entry.T, throwOnError: false);
        if (type is null)
        {
            logger.LogWarning("Checkpointed entry '{Key}' has unknown type '{Type}' — skipped", entry.K, entry.T);
            return false;
        }
        try
        {
            var value = JsonSerializer.Deserialize(entry.V, type);
            if (value is null) return false;
            into.Set(entry.K, value);
            return true;
        }
        // p0478: as forgiving as TrySerializeEntry, which has always caught these three and
        // carried on. This side caught only JsonException while saying "skipped", so a single
        // unreadable entry threw out of Restore, out of ResumeRequestReader and killed the
        // run — a parked run answered by the operator, thirty-seven steps in.
        catch (Exception ex) when (ex is NotSupportedException or JsonException or InvalidOperationException)
        {
            logger.LogWarning(ex, "Checkpointed entry '{Key}' failed to deserialize — skipped", entry.K);
            return false;
        }
    }

    /// <summary>One persisted entry: key, runtime type, payload JSON.</summary>
    private sealed record SerializedEntry(string K, string T, string V);
}
