namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-11-23-c81eb: the Poc row as the GitOps commit reads it — its names, its desired state (Revision and
/// ImageDigest null until the first commit), the seal fingerprint the branch holds and the plain variables. 2026-12-01-b518d:
/// Name is the technical key; Address is the subdomain its host is made from (PocTargetHosts.HostOf).</summary>
public sealed record PocGitOpsSubject(
    long PocId, string Name, string Project, string Target, int Replicas, int? Revision, string? ImageDigest,
    string? ReadinessPath, string? SealFingerprint, string? PlainVariablesJson, string Address)
{
    public IReadOnlyList<PocPlainVariable> Plain => PocPlainVariables.Parse(PlainVariablesJson);

    /// <summary>2026-11-23-c81ed: the PoC's state (PocStates); null where a reader does not say.</summary>
    public string? State { get; init; }

    /// <summary>2026-11-23-c81ee: what the PoC's lifetime is computed from — poc-deploy keeps an expired PoC stopped.</summary>
    public PocLifetimeFacts? Lifetime { get; init; }

    /// <summary>2026-12-01-ebf3a: the sha of the PoC's latest committed revision — the tip of its source branch as codeably
    /// left it; null when nothing was committed.</summary>
    public string? SourceSha { get; init; }

    /// <summary>2026-12-01-ebf3a: the source repo branch the PoC's code lives on — 2026-12-01-9351a: as the row stored it.</summary>
    public string Branch { get; init; } = string.Empty;

    /// <summary>2026-11-23-c81ed: a render must not reach the deploy folder — its delete commit landed and the follow has not
    /// settled (ready, stopped or failed, no revision). 2026-12-02-765fb: an undeployed PoC renders again through a rollback;
    /// a removed one has no row.</summary>
    public bool IsGone => Revision is null && State is PocStates.Ready or PocStates.Stopped or PocStates.Failed;
}
