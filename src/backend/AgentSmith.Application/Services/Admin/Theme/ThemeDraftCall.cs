using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using Microsoft.Extensions.AI;

namespace AgentSmith.Application.Services.Admin.Theme;

/// <summary>
/// 2026-12-03-2ab4d: one ask of the theme read — the conversation so far to the admin agent, in a call scope of its
/// own, its cost tracked on the run. It answers the DESIGN.md the model wrote, without a code fence around it.
/// </summary>
public sealed class ThemeDraftCall(IChatClientFactory chatClientFactory, IRunContextAccessor runContext)
{
    public const string Role = "theme-read";

    public async Task<string> AskAsync(
        IReadOnlyList<ChatMessage> conversation, AgentConfig agent, PipelineContext pipeline, CancellationToken ct)
    {
        var chat = chatClientFactory.Create(agent, TaskType.Planning);
        var maxTokens = chatClientFactory.GetMaxOutputTokens(agent, TaskType.Planning);
        using var _scope = runContext.BeginCallScope(Role, SkillExecutionPhase.Plan.ToString());
        var response = await chat.GetResponseAsync(conversation, new ChatOptions { MaxOutputTokens = maxTokens }, ct);
        PipelineCostTracker.GetOrCreate(pipeline).Track(response);
        return Unfenced(response.Text);
    }

    // A model asked for the file only still wraps it in a fence now and then; the fence is no part of the file, and a
    // text file ends with its newline.
    private static string Unfenced(string? text)
    {
        var trimmed = (text ?? string.Empty).Trim();
        var firstLineEnd = trimmed.IndexOf('\n');
        var fenced = trimmed.StartsWith("```", StringComparison.Ordinal) && trimmed.EndsWith("```", StringComparison.Ordinal)
            && firstLineEnd > 0 && firstLineEnd < trimmed.Length - 3;
        return (fenced ? trimmed[(firstLineEnd + 1)..^3].Trim() : trimmed) + "\n";
    }
}
