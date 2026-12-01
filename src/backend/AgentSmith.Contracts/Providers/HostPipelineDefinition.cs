namespace AgentSmith.Contracts.Providers;

/// <summary>2026-12-01-ebf3b: a pipeline definition as its host holds it — its id, name and folder, the repository it
/// runs from and the YAML file it runs (repo-relative, no leading '/').</summary>
public sealed record HostPipelineDefinition(int Id, string Name, string Folder, string? RepositoryId, string? YamlPath);
