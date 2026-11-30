using System.Text.Json;
using AgentSmith.Application.Services.Secrets;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Server.Services.Dialogue;

/// <summary>
/// 2026-11-30-9f35d: the answer inbox where every answer to a parked run meets — the answer route, Slack, Teams, a ticket
/// comment, the master's tell_ticket and the deadline default all write here first. An answer to a checkpoint whose
/// question names a project secret is replaced by <see cref="SecretAnswer"/>'s fixed text, or refused (nothing stored)
/// while the project holds no value — so what a person typed, a pasted value included, is never stored or streamed.
/// </summary>
public sealed class SecretAnswerInbox(IDialogueAnswerInbox inner, IRunCheckpointStore checkpoints, SecretAnswer rule)
    : IDialogueAnswerInbox
{
    public async Task<bool> TryDeliverAsync(string dialogueJobId, DialogAnswer answer, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(answer);
        if (await SecretQuestionAsync(dialogueJobId, answer.QuestionId, cancellationToken) is not { } asked)
            return await inner.TryDeliverAsync(dialogueJobId, answer, cancellationToken);
        if (await rule.FixedTextAsync(asked.Project, asked.SecretName, asked.AskedAt, cancellationToken) is not { } text) return false;
        return await inner.TryDeliverAsync(dialogueJobId, answer with { Answer = text, Comment = null }, cancellationToken);
    }

    public Task<DialogAnswer?> GetAsync(string dialogueJobId, string questionId, CancellationToken cancellationToken) =>
        inner.GetAsync(dialogueJobId, questionId, cancellationToken);

    private async Task<(string Project, string SecretName, DateTimeOffset AskedAt)?> SecretQuestionAsync(
        string jobId, string questionId, CancellationToken ct)
    {
        var checkpoint = (await checkpoints.ListPendingAsync(ct))
            .FirstOrDefault(c => c.DialogueJobId == jobId && c.QuestionId == questionId);
        return checkpoint is not null && SecretNameOf(checkpoint) is { } name ? (checkpoint.Project, name, checkpoint.AskedAt) : null;
    }

    /// <summary>The project secret a checkpoint's question asks for; null for any other question or an unreadable one.</summary>
    public static string? SecretNameOf(RunCheckpointRecord checkpoint)
    {
        ArgumentNullException.ThrowIfNull(checkpoint);
        try { return JsonSerializer.Deserialize<DialogQuestion>(checkpoint.QuestionJson)?.SecretName; }
        catch (JsonException) { return null; }
    }
}
