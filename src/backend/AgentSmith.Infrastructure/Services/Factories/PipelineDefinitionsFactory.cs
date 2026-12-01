using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Models;
using AgentSmith.Infrastructure.Services.Providers;
using AgentSmith.Infrastructure.Services.Providers.Pipelines;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Infrastructure.Services.Factories;

/// <summary>2026-12-01-ebf3b: the pipeline definitions of an Azure DevOps repository, with the token its pipeline runner
/// uses (the repo's own, or its machine identity's); null for any other host.</summary>
public sealed class PipelineDefinitionsFactory(
    ICredentialResolver credentials, IHttpClientFactory httpClients, ILogger<PipelineDefinitionsFactory> logger) : IPipelineDefinitionsFactory
{
    public IPipelineDefinitions? Create(RepoConnection repo)
    {
        ArgumentNullException.ThrowIfNull(repo);
        if (repo.Type != RepoType.AzureDevOps) return null;
        logger.LogDebug("Pipeline definitions for {Repo}", repo.Name);
        var token = credentials.For(repo);
        var address = AzureDevOpsRepoAddress.Parse(repo.Url!);
        var http = new PipelineHttp(httpClients.CreateClient(), r => r.Headers.Authorization = AzureDevOpsAuth.Header(token));
        return new AzurePipelineDefinitions(http, $"{address.OrganizationUrl.TrimEnd('/')}/{address.Project}/_apis", address.Repo);
    }
}
