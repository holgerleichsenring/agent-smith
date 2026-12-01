namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-11-23-c81ea: how a PoC's manifests are committed to the GitOps repository, from the <c>pocs.gitops</c> block.
/// Absent values read their defaults.
/// </summary>
public sealed class PocGitOpsConfig
{
    /// <summary>How many times one commit is written before the run gives up on a branch other commits keep moving.
    /// 2026-12-01-d644a: a write is a plain git push, each retry rebased onto the new head.</summary>
    public int CommitAttempts { get; set; } = 3;

    /// <summary>The most files the app template, or a PoC's deploy folder of the folder-per-PoC model, may hold before it is
    /// refused. 2026-12-01-f674: a PoC is one file now; the bound stays for the template listing and for the listing of the
    /// old folder the next commit deletes.</summary>
    public int MaxFolderFiles { get; set; } = 500;

    /// <summary>What is wrong with these values, one sentence each naming the key, the value and the reason; empty when
    /// nothing is. The load and the settings store refuse what this names, never clamping it.</summary>
    public IReadOnlyList<string> Problems()
    {
        var problems = new List<string>();
        if (CommitAttempts < 1)
            problems.Add($"pocs.gitops.commit_attempts is {CommitAttempts}; it must be 1 or more, because it counts the "
                + "writes of one commit, and a commit nobody writes deploys nothing");
        if (MaxFolderFiles < 1)
            problems.Add($"pocs.gitops.max_folder_files is {MaxFolderFiles}; it must be 1 or more, because the app "
                + "template and a PoC's old deploy folder hold a handful of manifests; more means files someone else put "
                + "there, and planning their deletion would send every path in one commit request");
        return problems;
    }
}
