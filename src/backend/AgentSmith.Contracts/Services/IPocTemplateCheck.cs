using AgentSmith.Contracts.Models.ConfigStudio;

namespace AgentSmith.Contracts.Services;

/// <summary>
/// 2026-12-01-ebf3c: renders a PoC target's app template, as the GitOps repo's default branch holds it, for an example
/// PoC and checks what a deploy needs from it. Read-only; never refuses.
/// </summary>
public interface IPocTemplateCheck
{
    Task<PocTemplateCheckReport> RunAsync(PocTemplateCheckRequest request, CancellationToken cancellationToken);
}
