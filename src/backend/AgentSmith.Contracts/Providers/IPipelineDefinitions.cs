namespace AgentSmith.Contracts.Providers;

/// <summary>
/// 2026-12-01-ebf3b: the pipeline definitions of a host whose pipelines are definitions apart from their file — Azure
/// DevOps. Made per repository by <see cref="IPipelineDefinitionsFactory"/> with that repository's token; a refusal by the
/// host throws with its own words.
/// </summary>
public interface IPipelineDefinitions
{
    /// <summary>Every definition of that name in any folder, as the runner finds a pipeline by name.</summary>
    Task<IReadOnlyList<HostPipelineDefinition>> FindAsync(string name, CancellationToken cancellationToken);

    /// <summary>The id of the repository the definitions are made for.</summary>
    Task<string> RepositoryIdAsync(CancellationToken cancellationToken);

    /// <summary>Creates a YAML pipeline of that name at the root folder running <paramref name="yamlPath"/>; its id.</summary>
    Task<int> CreateAsync(string name, string yamlPath, string repositoryId, CancellationToken cancellationToken);

    /// <summary>Points the definition at <paramref name="yamlPath"/> and sets the given variables as secrets, every other
    /// property kept as the host holds it.</summary>
    Task UpdateAsync(int id, string yamlPath, IReadOnlyDictionary<string, string> secrets, CancellationToken cancellationToken);

    /// <summary>The names of the variables the definition holds.</summary>
    Task<IReadOnlyList<string>> VariablesAsync(int id, CancellationToken cancellationToken);
}
