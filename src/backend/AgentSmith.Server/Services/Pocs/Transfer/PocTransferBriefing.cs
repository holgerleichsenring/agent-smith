using AgentSmith.Application.Services.Pocs.Transfer;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs.Transfer;

/// <summary>
/// 2026-12-01-bfd2a: gathers what a transfer's brief says — the PoC's title, key, owner and address (while it is ready),
/// the revision's scan verdicts, where the run put the code, and what became of the conversation's upload — and has
/// <see cref="PocTransferBrief"/> word it.
/// </summary>
internal sealed class PocTransferBriefing(TicketProjects projects, PocTransferBrief brief)
{
    private const int LeftOutNamed = 3; // not a limit: how many left-out paths the brief names; the count says the rest

    public string Compose(Poc poc, PocRevision revision, PocTransferReport report, string? notAttached, string? note)
    {
        ArgumentNullException.ThrowIfNull(poc);
        ArgumentNullException.ThrowIfNull(revision);
        ArgumentNullException.ThrowIfNull(report);
        var host = projects.Config().Pocs.Targets
            .FirstOrDefault(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase))?.HostOf(poc.Address);
        var url = poc.State == PocStates.Ready ? revision.LiveUrl ?? PocRunningRollout.UrlOf(host, null) : null; // 2026-12-02-d5ff
        return brief.Compose(new PocTransferFacts(string.IsNullOrWhiteSpace(poc.Title) ? poc.Name : poc.Title, poc.Name, url,
            poc.OwnerName, report.Mark, PocScanVerdict.FromJson(revision.VerdictJson), PocScanVerdict.FromJson(revision.ImageVerdictJson),
            SetLine(report.Read, notAttached), note));
    }

    private static string SetLine(PocTransferRead read, string? notAttached)
    {
        if (notAttached is not null) return $"Its files are not attached to this conversation ({notAttached}); read them on the branch.";
        var line = $"Its {read.Files.Count} text files are attached to this conversation as an upload, so you can read them here";
        if (read.LeftOut.Count == 0) return line + ".";
        return line + $"; {read.LeftOut.Count} binary or unreadable files are only on the branch, such as "
            + string.Join(", ", read.LeftOut.Take(LeftOutNamed)) + ".";
    }
}
