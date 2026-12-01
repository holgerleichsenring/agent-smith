using System.Text.Json;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using Microsoft.Extensions.Logging;
using Step = AgentSmith.Contracts.Models.ConfigStudio.DraftCheckStep;

namespace AgentSmith.Application.Services.Pocs.Pipeline;

/// <summary>
/// 2026-12-01-ebf3b: the build section's read-only status of a saved PoC target — the pipeline file on the source repo's
/// default branch carries codeably's marker; on Azure DevOps the pipeline poc-build-&lt;target&gt; exists, runs that file
/// from this repository, and holds both push variables. Steps stop at the first failure; a host error is that step's
/// failure in the host's words. 2026-12-01-86a1: a marked file that differs from what Install would write now (a changed
/// setting such as agent_pool, or a newer template) fails the file step and names Install.
/// </summary>
public sealed class PocBuildCheck(
    PocsConfigSource config, PocTargetRepos repos, ISourceProviderFactory sources, IPipelineDefinitionsFactory definitions,
    PocPipelineTemplate template, ILogger<PocBuildCheck> logger) : IPocBuildCheck
{
    public async Task<DraftCheckReport> RunAsync(PocBuildCheckRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var all = config.All();
        if (all.Pocs.Targets.FirstOrDefault(t => string.Equals(t.Name, request.Target, StringComparison.OrdinalIgnoreCase)) is not { } target)
            return new([Step.Fail(Step.Values, $"'{request.Target}' is no saved PoC target; save the target first.")]);
        var (repo, unresolved) = repos.Source(all, target);
        if (repo is null) return new([Step.Fail(Step.Values, unresolved!)]);
        if (PocPipelineTemplate.PathOf(repo.Type, target.Root) is not { } path)
            return new([Step.Fail(Step.Values, $"a {repo.Type} repository's host runs no pipeline, so it cannot build PoC images.")]);
        var (file, refused) = template.Render(repo.Type, PocPipelineValues.Of(target, all.Pocs.Scan));
        if (file is null) return new([Step.Fail(Step.Values, $"The build pipeline cannot be rendered: {refused}.")]);
        return new(await CollectAsync(StepsAsync(repo, target, file, cancellationToken), target.Name));
    }

    private async Task<List<Step>> CollectAsync(IAsyncEnumerable<Step> source, string target)
    {
        var steps = new List<Step>();
        try
        {
            await foreach (var step in source)
            {
                steps.Add(step);
                if (!step.Ok) break;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            logger.LogInformation(ex, "The build status of target {Target} could not be read", target);
            steps.Add(Step.Fail(steps.Count == 0 ? Step.PipelineFile : Step.Pipeline, ex.Message));
        }
        return steps;
    }

    private async IAsyncEnumerable<Step> StepsAsync(RepoConnection repo, PocTargetConfig target, PocPipelineFile file,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var provider = sources.Create(repo);
        var path = file.Path;
        var held = await provider.TryReadFileAsync(path, await provider.GetDefaultBranchAsync(ct), ct);
        yield return held is null ? Step.Fail(Step.PipelineFile, $"{repo.Name} holds no {path}; run Install.")
            : !PocPipelineTemplate.IsOurs(held) ? Step.Fail(Step.PipelineFile, $"{repo.Name}:{path} was not written by codeably; move it away and run Install.")
            : held != file.Content ? Step.Fail(Step.PipelineFile, $"{repo.Name}:{path} differs from what Install writes now (a setting such as the agent pool changed); run Install.")
            : Step.Pass(Step.PipelineFile, $"{repo.Name}:{path} was written by Install and is current.");
        if (definitions.Create(repo) is not { } azure) yield break;
        await foreach (var step in AzureStepsAsync(azure, repo, PocBuildDefaults.PipelineName(target.Name), path, ct)) yield return step;
    }

    private static async IAsyncEnumerable<Step> AzureStepsAsync(IPipelineDefinitions azure, RepoConnection repo, string name, string path,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
    {
        var found = await azure.FindAsync(name, ct);
        var repositoryId = await azure.RepositoryIdAsync(ct);
        if (found is not [{ } definition] || !string.Equals(definition.RepositoryId, repositoryId, StringComparison.OrdinalIgnoreCase)
            || definition.YamlPath != path)
        {
            yield return Step.Fail(Step.Pipeline, $"Azure DevOps holds no single pipeline '{name}' running {path} from {repo.Name}; run Install.");
            yield break;
        }
        yield return Step.Pass(Step.Pipeline, $"The pipeline '{name}' runs {path}.");
        var variables = await azure.VariablesAsync(definition.Id, ct);
        var missing = new[] { PocBuildDefaults.PushUserVariable, PocBuildDefaults.PushPasswordVariable }.Except(variables).ToList();
        yield return missing.Count == 0 ? Step.Pass(Step.PushVariables, "Both push variables are set.")
            : Step.Fail(Step.PushVariables, $"The pipeline '{name}' lacks {string.Join(" and ", missing)}; run Install.");
    }
}
