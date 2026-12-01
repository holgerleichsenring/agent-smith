using System.Globalization;
using System.Security.Claims;
using AgentSmith.Application.Services.Pocs.Transfer;
using AgentSmith.Application.Services.TicketActs;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Acts;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Pocs.Transfer;

/// <summary>
/// 2026-12-01-bfd2a: a claimed transfer, carried out on no token — the request's end must not break it off half done. The
/// conversation is opened first on a minted dialog id, so the run records where it went; the poc-transfer run copies
/// the code through IActRun with the claimed run id. A failed run deletes the still-empty conversation and answers 422
/// with its sentence. After a run that ended well the conversation is kept whatever follows: the files are attached as
/// one upload (a refusal becomes a note), and the brief is sent as its first message.
/// </summary>
internal sealed class PocTransferRun(
    IActRun runs, PocTransferConversation conversation, PocTransferAccess access, PocTransferBriefing briefing)
{
    public async Task<(PocTransferAnswer? Answer, PocRefusal? Refusal)> RunAsync(
        ClaimsPrincipal user, Poc poc, PocRevision revision, PocTransferRequest to, string runId)
    {
        var (project, owner, dialogId) = (to.Project!, SpecDialogOwnership.PrincipalOf(user), Guid.NewGuid().ToString("N"));
        var sessionId = await conversation.OpenAsync(dialogId, project, owner) ?? string.Empty;
        var slot = new ActSlot<PocTransferReport>();
        var order = new PocTransferOrder(poc.Id, revision.Number, owner, project, to.Repo!, sessionId, dialogId, DisplayName.Of(user));
        var result = await runs.RunAsync(poc.Project, PipelinePresets.PocTransferName, Seeds(order, slot), runId: runId);
        if (!result.IsSuccess || slot.Value is not { } report)
        {
            if (sessionId.Length > 0) await conversation.DeleteAsync(sessionId);
            return (null, new PocRefusal(StatusCodes.Status422UnprocessableEntity, $"{result.Message} (run {runId})"));
        }
        var notAttached = await conversation.AttachAsync(dialogId, project, user, report.Read);
        conversation.Brief(dialogId, project, owner, briefing.Compose(poc, revision, report, notAttached, to.Note),
            access.MayStartRuns(user, project), DisplayName.Of(user));
        return (Answer(order, runId, report.Mark, notAttached), null);
    }

    private static Dictionary<string, object> Seeds(PocTransferOrder order, ActSlot<PocTransferReport> slot) => new()
    {
        [ContextKeys.PocId] = order.PocId.ToString(CultureInfo.InvariantCulture), [ContextKeys.PocActor] = order.Actor,
        [ContextKeys.PocTransferOrder] = order, [ContextKeys.PocTransferReport] = slot,
    };

    private static PocTransferAnswer Answer(PocTransferOrder order, string runId, PocTransferMark mark, string? notAttached) =>
        new(order.PocId, runId, order.SessionId, order.DialogId, order.Project, mark.Repo, mark.Branch, mark.Folder,
            notAttached is null ? [] : [$"The PoC's files are not attached to the conversation: {notAttached}."]);
}
