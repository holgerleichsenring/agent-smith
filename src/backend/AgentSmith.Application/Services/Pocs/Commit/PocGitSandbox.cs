using AgentSmith.Application.Services.Builders;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Commit;

/// <summary>
/// 2026-12-01-d644a (was inline in 933dc's PocFolderWrite): the sandbox a PoC git write or read works in — fresh, of the
/// project's generic image, no project secrets and no package caches, stamped with the current run (none outside a run).
/// </summary>
public sealed class PocGitSandbox(ISandboxFactory factory, SandboxSpecBuilder specs, IRunContextAccessor runContext)
{
    public Task<ISandbox> OpenAsync(ResolvedProject project, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(project);
        var spec = specs.Build(project, language: null, pipelineName: null) with
        {
            Secrets = ResolvedSandboxSecrets.Empty, NoPackageCaches = true, RunId = runContext.CurrentRunId,
        };
        return factory.CreateAsync(spec, ct);
    }
}
