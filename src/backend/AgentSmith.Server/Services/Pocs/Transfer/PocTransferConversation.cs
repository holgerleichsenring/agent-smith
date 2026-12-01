using System.Security.Claims;
using AgentSmith.Application.Services.Pocs.Transfer;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.References;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Pocs.Transfer;

/// <summary>
/// 2026-12-01-bfd2a: the Work it out conversation a transfer starts, through the paths a person's own would take — opened
/// on a dialog id in the project for the admin (<see cref="SpecDialogConversationResolver"/>), deleted again while still
/// empty when the run failed, given the PoC's files as one upload (<see cref="ReferenceSetUpload.KeepAsync"/>), and sent
/// its brief as the first message through <see cref="DashboardDialogDispatcher"/> on a fresh scope, off the request, as
/// the message route sends a typed one.
/// </summary>
internal sealed class PocTransferConversation(
    SpecDialogConversationResolver conversations, ISpecDialogConversationDeleter deleter, ReferenceSetUpload uploads,
    IServiceScopeFactory scopes, ILogger<PocTransferConversation> logger, IDispatchedWork? observed = null)
{
    /// <summary>The opened conversation's session id; null when none could be opened — the run then refuses and ends, so
    /// the PoC's claimed slot is released by a finished run rather than left to go stale.</summary>
    public async Task<string?> OpenAsync(string dialogId, string project, string owner)
    {
        try
        {
            return (await conversations.ResolveOrOpenAsync(dialogId, project, owner, CancellationToken.None)).SessionId;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "No conversation could be opened in {Project} for a PoC transfer on dialog {DialogId}", project, dialogId);
            return null;
        }
    }

    public Task DeleteAsync(string sessionId) => deleter.DeleteAsync(sessionId, CancellationToken.None);

    /// <summary>Keeps the files as one upload of the conversation; answers why not when they could not be kept.</summary>
    public async Task<string?> AttachAsync(string dialogId, string project, ClaimsPrincipal user, PocTransferRead read)
    {
        ArgumentNullException.ThrowIfNull(read);
        if (read.NotRead is { } why) return why;
        if (read.Files.Count == 0) return "the folder holds no text file to attach";
        var kept = await uploads.KeepAsync(dialogId, project, user,
            [.. read.Files.Select(f => new ReferenceUploadPart(f.Path, f.Content))], CancellationToken.None);
        return kept.Refusal;
    }

    /// <summary>Sends the brief as the conversation's first message, routed as a typed one would be.</summary>
    public void Brief(string dialogId, string project, string owner, string text, bool mayStartRuns, string? author)
    {
        using (ExecutionContext.SuppressFlow())
        {
            var work = Task.Run(() => RouteAsync(dialogId, project, owner, text, mayStartRuns, author), CancellationToken.None);
            observed?.Started(work);
        }
    }

    private async Task RouteAsync(string dialogId, string project, string owner, string text, bool mayStartRuns, string? author)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<DashboardDialogDispatcher>().DispatchAsync(
                dialogId, text, owner, mayStartRuns, project, CancellationToken.None, author: author);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "The brief of a PoC transfer could not be sent to the conversation on dialog {DialogId}", dialogId);
        }
    }
}
