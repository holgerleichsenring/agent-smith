namespace AgentSmith.Application.Services.Pocs.Commit;

/// <summary>2026-12-01-ebf3a: where a PoC's source commit lands — its folder &lt;root&gt;/&lt;project&gt;/&lt;poc&gt;, its branch, and
/// the build pipeline file carried onto that branch from the default branch (null for a host that runs none).</summary>
public sealed record PocSourceSpot(string Folder, string Branch, string? PipelinePath);
