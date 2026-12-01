using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Contracts.Providers;

/// <summary>2026-12-01-ebf3b: the pipeline definitions of a repository's host — one for Azure DevOps; null for a host
/// whose pipeline file is the pipeline (GitHub, GitLab) or that runs none.</summary>
public interface IPipelineDefinitionsFactory
{
    IPipelineDefinitions? Create(RepoConnection repo);
}
