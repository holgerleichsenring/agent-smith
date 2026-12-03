using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Admin.Theme;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-12-03-2ab4d: the one step of the theme-read run — the screenshots to the admin agent, its DESIGN.md through the
/// theme rule, and once more in the same conversation with the rule's problems quoted when it named any. It publishes
/// the draft and what problems are left as <see cref="ThemeDraftReadEvent"/> and saves nothing; the screenshots leave
/// the run's context as they are read, so they reach neither a checkpoint nor the record.
/// </summary>
public sealed class ReadThemeFromImagesHandler(
    ThemeDraftCall call, IThemeCheck check, IEventPublisher events, TimeProvider clock, ILogger<ReadThemeFromImagesHandler> logger)
    : ICommandHandler<ReadThemeFromImagesContext>
{
    public async Task<CommandResult> ExecuteAsync(ReadThemeFromImagesContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var pipeline = context.Pipeline;
        pipeline.TryGet<IReadOnlyList<DialogImage>>(ContextKeys.ThemeReadImages, out var images);
        pipeline.Remove(ContextKeys.ThemeReadImages);
        if (images is not { Count: > 0 }) return CommandResult.Fail("The theme read was started without screenshots.");
        if (!context.Agent.SupportsVision)
            return CommandResult.Fail("The admin agent (dialogue.admin_agent) cannot see images: its supports_vision is false.");

        var (draft, problems) = await DraftAsync(Opening(images), context, cancellationToken);
        logger.LogInformation("Theme read drafted a DESIGN.md of {Chars} chars with {Problems} problem(s)", draft.Length, problems.Count);
        await PublishAsync(pipeline, draft, problems, cancellationToken);
        return CommandResult.Ok(problems.Count == 0
            ? "A theme was drafted from the screenshots and passes the theme check."
            : $"A theme was drafted from the screenshots; the theme check still names {problems.Count} problem(s).");
    }

    private async Task<(string Draft, IReadOnlyList<string> Problems)> DraftAsync(
        List<ChatMessage> conversation, ReadThemeFromImagesContext context, CancellationToken ct)
    {
        var draft = await call.AskAsync(conversation, context.Agent, context.Pipeline, ct);
        var problems = check.Problems(draft);
        if (problems.Count == 0) return (draft, problems);
        conversation.Add(new ChatMessage(ChatRole.Assistant, draft));
        conversation.Add(new ChatMessage(ChatRole.User, ThemeReadPrompt.Retry(problems)));
        draft = await call.AskAsync(conversation, context.Agent, context.Pipeline, ct);
        return (draft, check.Problems(draft));
    }

    private static List<ChatMessage> Opening(IReadOnlyList<DialogImage> images) =>
    [
        new(ChatRole.System, ThemeReadPrompt.System),
        new(ChatRole.User, [new TextContent(ThemeReadPrompt.Request), .. images.Select(i => (AIContent)new DataContent(i.Content, i.MediaType))]),
    ];

    private async Task PublishAsync(PipelineContext pipeline, string draft, IReadOnlyList<string> problems, CancellationToken ct)
    {
        if (!pipeline.TryGet<string>(ContextKeys.RunId, out var runId) || string.IsNullOrEmpty(runId)) return;
        await events.PublishAsync(new ThemeDraftReadEvent(runId, clock.GetUtcNow(), draft, problems), ct);
    }
}
