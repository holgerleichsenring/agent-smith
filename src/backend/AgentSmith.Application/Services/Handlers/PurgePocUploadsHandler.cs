using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-11-23-c81ee: the one step of the daily poc-upload-purge run on the installation — deletes the stored PoC uploads
/// older than pocs.blocked_retention_days (a revision whose upload is gone can no longer be overruled, and a blocked PoC
/// that never deployed is removed by the next lifetime pass). It says how many; a run with nothing left does nothing.
/// 2026-12-02-765fb: a deleted PoC's secret values, plain variables and picture are deleted with the PoC itself
/// (poc-remove's PocRemove step), so the purge has none left to find.
/// </summary>
public sealed class PurgePocUploadsHandler(
    IPocUploadPurgeStore store, PocsConfigSource config, TimeProvider clock, ILogger<PurgePocUploadsHandler> logger)
    : ICommandHandler<PurgePocUploadsContext>
{
    public const string Actor = "poc-upload-purge";

    public async Task<CommandResult> ExecuteAsync(PurgePocUploadsContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var days = config.Current().BlockedRetentionDays;
        var files = await store.PurgeUploadsAsync(clock.GetUtcNow().AddDays(-days), cancellationToken);
        logger.LogInformation("PoC purge: {Files} upload file(s)", files);
        return CommandResult.Ok($"{files} stored PoC upload file(s) older than {days} days ({PocsConfig.BlockedRetentionDaysKey}) deleted.");
    }
}
