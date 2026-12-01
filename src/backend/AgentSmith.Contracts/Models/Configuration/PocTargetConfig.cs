using System.Text.RegularExpressions;

namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-11-23-933da: one PoC target — the shared source repo every poc- project's folders live in, the folders the
/// later slices write, the host pattern, and the lifetime and per-person rules. A PoC's source folder is
/// &lt;root&gt;/&lt;project&gt;/&lt;poc&gt;/.
/// </summary>
public sealed partial class PocTargetConfig
{
    /// <summary>A DNS label: it becomes part of names on the target.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>One exact project repo ref: a repos-catalog name or connection/name. A glob is refused. 2026-12-01-ebf3a:
    /// the repo of the PoCs' code (one branch per PoC) and of the build pipeline.</summary>
    public string SourceRepo { get; set; } = string.Empty;

    /// <summary>2026-12-01-ebf3a: the repo of the app template and the deploy folders, the same ref shape as
    /// <see cref="SourceRepo"/>; empty reads the source repo.</summary>
    public string? GitopsRepo { get; set; }

    /// <summary>The source repo's folder a PoC's code lives under, &lt;root&gt;/&lt;project&gt;/&lt;poc&gt;/.</summary>
    public string Root { get; set; } = "pocs";

    /// <summary>The folder of the GitOps repo each PoC's file &lt;deploy_root&gt;/&lt;poc&gt;.yaml is written to
    /// (2026-12-01-f674); empty is the repo root. An absent key reads 'deploy'.</summary>
    public string DeployRoot { get; set; } = "deploy";

    /// <summary>Where c81eb writes the app template, in the GitOps repo.</summary>
    public string TemplatePath { get; set; } = "poc-template";

    /// <summary>A host pattern with exactly one {app}, e.g. '{app}.poc.example.internal'. No default.</summary>
    public string? DomainPattern { get; set; }

    public int LifetimeDays { get; set; } = 90;

    public List<int> ReminderDays { get; set; } = [14, 7, 1];

    /// <summary>The most live PoCs one person holds on this target; pocs.admin is not bound by it.</summary>
    public int PerPersonLimit { get; set; } = 3;

    /// <summary>2026-11-23-933de: the container registry PoC images are read from. Required.</summary>
    public PocRegistryConfig? Registry { get; set; }

    /// <summary>2026-11-23-933dg: how the PoCs' secret variables reach the target.</summary>
    public PocSecretsConfig Secrets { get; set; } = new();

    /// <summary>2026-12-01-ebf3c: the Gateway the starter template's HTTPRoute attaches to; needed only when Install writes
    /// the starter. (The ingress, auth, network, quota and container blocks are retired: they filled the old starter.)</summary>
    public PocGatewayConfig Gateway { get; set; } = new();

    /// <summary>2026-11-23-c81ec: the Argo CD that deploys its PoCs. 2026-11-30-c7d6: optional — without it no rollout is
    /// followed.</summary>
    public PocArgoConfig? Argo { get; set; }

    /// <summary>This target's value problems, one sentence each naming the key, the value and the reason. 2026-11-30-c7d6:
    /// no deploy key is required while pocs are on any more; set values are checked.</summary>
    public IEnumerable<string> Problems() =>
        [.. NameProblems(), .. new PocTargetRepoRefs(this).Problems(), .. new PocTargetFolders(this).Problems(), .. DomainProblems(),
            .. LifetimeProblems(), .. RegistryProblems(),
            .. Secrets.Problems(Name), .. Gateway.Problems(Name), .. (Argo?.Problems(Name) ?? [])];

    /// <summary>2026-12-01-f674: the PoC's deployment file in the GitOps repo — &lt;deploy_root&gt;/&lt;poc&gt;.yaml, or
    /// &lt;poc&gt;.yaml at the root when deploy_root is empty.</summary>
    public string DeployFile(string poc) => IsRootDeploy ? $"{poc}.yaml" : $"{DeployRoot.Trim().TrimEnd('/')}/{poc}.yaml";

    /// <summary>2026-12-01-f674: the PoC's folder of the folder-per-PoC model, which its next commit deletes; null when
    /// deploy_root is empty, because the root was never a deploy folder.</summary>
    public string? LegacyDeployFolder(string poc) => IsRootDeploy ? null : $"{DeployRoot.Trim().TrimEnd('/')}/{poc}";

    private bool IsRootDeploy => string.IsNullOrWhiteSpace(DeployRoot) || DeployRoot.Trim().Trim('/').Length == 0;

    /// <summary>2026-12-01-ebf3a: the GitOps repo's ref — gitops_repo, or the source repo when it is empty.</summary>
    public string GitOpsRepoRef() => string.IsNullOrWhiteSpace(GitopsRepo) ? SourceRepo : GitopsRepo.Trim();

    /// <summary>2026-12-01-ebf3a: whether the source and the GitOps repo are one ref (compared as written).</summary>
    public bool SharesOneRepo() => string.Equals(SourceRepo.Trim(), GitOpsRepoRef(), StringComparison.OrdinalIgnoreCase);

    private string Key(string field) => $"pocs.targets[].{field} of target '{Name}'";

    private IEnumerable<string> NameProblems()
    {
        if (!DnsLabel().IsMatch(Name))
            yield return $"pocs.targets[].name is '{Name}'; it must be a DNS label (lower-case letters, digits and '-', at "
                + "most 63), because it becomes part of names on the target";
    }

    private IEnumerable<string> DomainProblems()
    {
        if (string.IsNullOrWhiteSpace(DomainPattern)) yield break;
        var apps = DomainPattern.Split("{app}").Length - 1;
        if (apps != 1 || !HostName().IsMatch(DomainPattern.Replace("{app}", "app", StringComparison.Ordinal)))
            yield return $"{Key("domain_pattern")} is '{DomainPattern}'; it must be a host name with exactly one {{app}}, "
                + "because each PoC's host is made from it";
    }

    private IEnumerable<string> LifetimeProblems()
    {
        if (LifetimeDays < 1)
            yield return $"{Key("lifetime_days")} is {LifetimeDays}; it must be 1 or more, because a PoC lives that many days";
        foreach (var day in ReminderDays.Where(d => d < 1 || d >= LifetimeDays))
            yield return $"{Key("reminder_days")} holds {day}; each day must be 1 or more and below lifetime_days "
                + $"({LifetimeDays}), because a reminder is sent that many days before a PoC expires";
        if (PerPersonLimit < 1)
            yield return $"{Key("per_person_limit")} is {PerPersonLimit}; it must be 1 or more, because 0 would let nobody "
                + "but an admin import a PoC";
    }

    private IEnumerable<string> RegistryProblems() => Registry is null
        ? [$"{Key("registry")} is missing; name the container registry, because every PoC image is resolved and verified there"]
        : Registry.Problems().Select(problem => $"{problem} (target '{Name}')");

    [GeneratedRegex("^[a-z0-9]([-a-z0-9]{0,61}[a-z0-9])?$")]
    private static partial Regex DnsLabel();

    [GeneratedRegex(@"^(?=.{1,253}$)([a-z0-9]([-a-z0-9]{0,61}[a-z0-9])?)(\.[a-z0-9]([-a-z0-9]{0,61}[a-z0-9])?)+$")]
    private static partial Regex HostName();
}
