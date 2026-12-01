using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>2026-11-23-c81ed: one delete commit of a PoC — the run, the row, the GitOps repo, where the PoC lives in it
/// (2026-12-01-f674: its file and old folder), the pocs.gitops bounds, who asked and (2026-12-01-d644a) the target.</summary>
public sealed record PocGitOpsDeleteJob(
    PipelineContext Pipeline, PocGitOpsSubject Poc, RepoConnection Repo, PocDeployPaths Paths, PocGitOpsConfig Bounds, string? Actor,
    PocTargetConfig Target);
