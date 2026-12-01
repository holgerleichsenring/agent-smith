namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-12-01-bfd2a: the seed of a poc-transfer run — the PoC, the revision to copy, the admin (principal) the route let
/// transfer it, the project and repo it goes to, and the conversation the route opened for it.
/// </summary>
public sealed record PocTransferOrder(
    long PocId, int Revision, string Actor, string Project, string Repo, string SessionId, string DialogId, string? ActorName = null)
{
    public override string ToString() => $"PoC {PocId} r{Revision} to {Project}/{Repo} by {Actor}";
}
