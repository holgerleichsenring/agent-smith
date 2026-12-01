using System.Text;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Server.Services.Pocs.Transfer;

/// <summary>
/// 2026-12-01-bfd2a: the first message of a transfer's conversation, in plain English — what the prototype is and where
/// its code is, what the conversation is asked to do (describe it, name what it lacks to become a product, propose the
/// work as usual, starting by bringing the code in from its branch), the revision's scan summary, and the admin's note.
/// </summary>
internal sealed class PocTransferBrief
{
    private const int FindingsNamed = 5; // not a limit: how many findings of a scan the brief names; the count says the rest

    public string Compose(PocTransferFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        var mark = facts.Mark;
        var text = new StringBuilder()
            .AppendLine($"This is a working prototype from the PoC platform: \"{facts.Title}\" (key {facts.Key}), built by {facts.OwnerName}"
                + $"{(facts.Url is null ? "" : $" and running at {facts.Url}")}. It is now handed over to this project.")
            .AppendLine()
            .AppendLine($"Its code (revision {mark.Revision}) was copied to the folder {mark.Folder}/ on the branch {mark.Branch} of the "
                + $"repo {mark.Repo} (commit {mark.CommitSha} of the PoC's source). The branch is not merged, so the default branch you "
                + "read does not hold it yet. " + facts.SetLine)
            .AppendLine()
            .AppendLine(Asks(mark.Branch))
            .AppendLine()
            .AppendLine("What the platform's scans of this revision found:")
            .AppendLine(Scan("Code scan (secrets and dependencies)", facts.CodeScan))
            .AppendLine(Scan("Image scan", facts.ImageScan));
        if (!string.IsNullOrWhiteSpace(facts.Note)) text.AppendLine().AppendLine($"A note from the admin who handed it over: {facts.Note.Trim()}");
        return text.ToString().TrimEnd();
    }

    private static string Asks(string branch) => string.Join(Environment.NewLine,
        "Please:",
        "1. Describe what the prototype does and how it is built.",
        "2. List what it lacks to become a product of this project: tests, authentication and authorisation, persistence, "
            + "configuration and secrets, operations (build, deploy, logging, monitoring), dependency licences and known "
            + "vulnerabilities. The platform does not check licences.",
        $"3. Propose the specs and tickets as you normally would. The first one brings the code in from {branch}.");

    private static string Scan(string name, PocScanVerdict? verdict)
    {
        if (verdict is null) return $"- {name}: no result recorded.";
        var findings = verdict.Blocks.Concat(verdict.Notes).ToList();
        if (findings.Count == 0) return $"- {name}: nothing found.";
        var named = string.Join("; ", findings.Take(FindingsNamed).Select(f => $"{f.Title} ({f.Kind}, {f.File})"));
        var more = findings.Count > FindingsNamed ? $"; and {findings.Count - FindingsNamed} more" : string.Empty;
        return $"- {name}: {verdict.Blocks.Count} blocking, {verdict.Notes.Count} notes — {named}{more}.";
    }
}
