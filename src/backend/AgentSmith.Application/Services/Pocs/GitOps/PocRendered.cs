namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>2026-11-30-c7d6: one render of a PoC's deploy folder — the files, and whether the variables checksum
/// reached them (by the Deployment 'app' setter or a {variables_checksum} placeholder), so the follow knows whether a
/// variable change restarts the pods.</summary>
public sealed record PocRendered(IReadOnlyList<PocRenderedFile> Files, bool ChecksumPlaced);
