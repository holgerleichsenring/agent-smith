using AgentSmith.Contracts.Commands;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>2026-12-02-765fe: the code scan and build steps of many runs in ONE query — the last row per run and command,
/// with its status — so a PoC's revisions route reads its scan facts without a query per revision.</summary>
public sealed class PocScanStepRepository(IUnitOfWork unitOfWork)
{
    private static readonly string[] ScanCommands = [CommandNames.PocCodeScan, CommandNames.PocPipelineBuild];

    public async Task<IReadOnlyDictionary<(string RunId, string Command), string>> StatusesAsync(IReadOnlyList<string> runIds, CancellationToken ct)
    {
        if (runIds.Count == 0) return new Dictionary<(string, string), string>();
        var rows = await unitOfWork.Set<RunStep>().AsNoTracking()
            .Where(s => runIds.Contains(s.RunId) && s.CommandName != null && ScanCommands.Contains(s.CommandName))
            .Select(s => new { s.Id, s.RunId, s.CommandName, s.Status }).ToListAsync(ct);
        return rows.GroupBy(r => (r.RunId, r.CommandName!)).ToDictionary(g => g.Key, g => g.MaxBy(r => r.Id)!.Status);
    }
}
