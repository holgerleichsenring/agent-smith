namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-11-23-c81ec: how a revision's latest rollout follow ended — PocRevisions.RolloutState. 2026-12-02-d5ff:
/// <see cref="Unfollowed"/> (Argo CD not connected) and <see cref="Refused"/> (Argo CD refused to be read) — committed to
/// the GitOps repo, but not followed.</summary>
public static class PocRolloutStates
{
    public const string Healthy = "healthy";
    public const string Failed = "failed";
    public const string Unfollowed = "unfollowed";
    public const string Refused = "refused";

    /// <summary>2026-12-02-d5ff: committed and not failed — confirmed by Argo CD or not followed.</summary>
    public static bool IsDeployed(string? state) => state is Healthy or Unfollowed or Refused;

    /// <summary>2026-12-02-d5ff: committed, but no Argo CD reading confirmed it.</summary>
    public static bool IsNotFollowed(string? state) => state is Unfollowed or Refused;
}
