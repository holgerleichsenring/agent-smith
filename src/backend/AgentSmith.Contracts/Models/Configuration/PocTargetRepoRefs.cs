namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-11-23-933da: the problems of a PoC target's repository refs — source_repo names one repository exactly. 2026-12-01-ebf3a:
/// so does a set gitops_repo; whether either names a configured repository is a load finding (PocTargetReferences).
/// </summary>
public sealed class PocTargetRepoRefs(PocTargetConfig target)
{
    public IEnumerable<string> Problems()
    {
        if (string.IsNullOrWhiteSpace(target.SourceRepo))
            yield return $"{Key("source_repo")} is empty; name the repository PoC sources are committed to";
        else if (target.SourceRepo.Contains('*'))
            yield return $"{Key("source_repo")} is '{target.SourceRepo}'; it must name one repository exactly, because a glob "
                + "would bind every poc- project to many repositories";
        if (target.GitopsRepo is { } gitops && gitops.Contains('*'))
            yield return $"{Key("gitops_repo")} is '{gitops}'; it must name one repository exactly, because every PoC's "
                + "manifests are committed to it";
    }

    private string Key(string field) => $"pocs.targets[].{field} of target '{target.Name}'";
}
