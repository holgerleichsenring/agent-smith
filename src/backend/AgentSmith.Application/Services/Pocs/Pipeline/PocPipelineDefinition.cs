using System.Text.Json;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Pocs.Pipeline;

/// <summary>
/// 2026-12-01-ebf3b: the Install step's Azure DevOps pipeline — found by name as the runner finds it, created when there
/// is none, repointed only when it runs another file codeably wrote (the marker), and then given the push credential as
/// secret definition variables. A pipeline of another repository, one running a file codeably did not write, or two of
/// the name are refused naming them. Hosts whose pipeline is its file (GitHub, GitLab) have nothing to set up.
/// </summary>
public sealed class PocPipelineDefinition(
    IPipelineDefinitionsFactory factories, ISourceProviderFactory sources, ILogger<PocPipelineDefinition> logger)
{
    public async Task<(bool Ok, string Sentence)> EnsureAsync(
        RepoConnection repo, PocTargetConfig target, string yamlPath, IReadOnlyDictionary<string, string> push, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(repo);
        ArgumentNullException.ThrowIfNull(target);
        if (factories.Create(repo) is not { } definitions) return (true, string.Empty);
        var name = PocBuildDefaults.PipelineName(target.Name);
        try
        {
            var (id, how) = await PickAsync(definitions, repo, name, yamlPath, ct);
            if (id is null) return (false, $"The pipeline '{name}' was not set up in Azure DevOps: {how}.");
            await definitions.UpdateAsync(id.Value, yamlPath, push, ct);
            return (true, $"The pipeline '{name}' in Azure DevOps is {how}, running {yamlPath}; its push variables "
                + $"{string.Join(" and ", push.Keys)} are set as secrets.");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            logger.LogWarning(ex, "The pipeline {Name} of target {Target} was not set up", name, target.Name);
            return (false, $"The pipeline '{name}' was not set up in Azure DevOps: {ex.Message}");
        }
    }

    private async Task<(int? Id, string How)> PickAsync(
        IPipelineDefinitions definitions, RepoConnection repo, string name, string yamlPath, CancellationToken ct)
    {
        var repositoryId = await definitions.RepositoryIdAsync(ct);
        var found = await definitions.FindAsync(name, ct);
        if (found.Count == 0) return (await definitions.CreateAsync(name, yamlPath, repositoryId, ct), "created");
        if (found.Count > 1) return (null, $"the project holds {found.Count} pipelines named '{name}' (folders "
            + $"{string.Join(", ", found.Select(f => f.Folder))}); delete all but one");
        var held = found[0];
        if (!string.Equals(held.RepositoryId, repositoryId, StringComparison.OrdinalIgnoreCase))
            return (null, $"the pipeline '{name}' runs from another repository than {repo.Name}; rename or delete it");
        if (string.Equals(held.YamlPath, yamlPath, StringComparison.Ordinal)) return (held.Id, "updated");
        var provider = sources.Create(repo);
        var file = held.YamlPath is { } path ? await provider.TryReadFileAsync(path, await provider.GetDefaultBranchAsync(ct), ct) : null;
        return file is not null && PocPipelineTemplate.IsOurs(file)
            ? (held.Id, $"repointed from {held.YamlPath}")
            : (null, $"the pipeline '{name}' runs {held.YamlPath ?? "no YAML file"}, which codeably did not write; rename or delete it");
    }
}
