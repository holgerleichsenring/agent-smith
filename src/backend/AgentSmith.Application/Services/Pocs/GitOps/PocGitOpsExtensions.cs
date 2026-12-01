using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>2026-11-23-c81eb: the GitOps commit step and the render it runs; without a database no Poc row exists.</summary>
public static class PocGitOpsExtensions
{
    public static IServiceCollection AddPocGitOps(this IServiceCollection services)
    {
        services.TryAddSingleton<IPocGitOpsStore, NoPocGitOpsStore>();
        return services.AddTransient<PocContainerFields>().AddTransient<PocDeploymentFields>().AddTransient<PocIngressFields>()
            .AddTransient<PocConfigMapRender>().AddTransient<PocVariablePlacer>().AddTransient<PocSealedValues>() // 2026-12-01-6f93
            .AddTransient<PocAppRender>().AddTransient<PocTemplateRead>().AddTransient<IPocGitOpsCheckout, PocGitOpsCheckout>() // 2026-12-01-d644a
            .AddSingleton<PocDeployFile>().AddTransient<PocLegacyDeployFolder>().AddTransient<PocSealedDocuments>()
            .AddTransient<PocDeployFilePlan>().AddTransient<PocDeployRemovalPlan>() // 2026-12-01-f674
            .AddTransient<PocGitOpsPlanner>().AddTransient<PocDesiredStates>().AddTransient<PocRenderInputs>()
            .AddTransient<PocDeployedPublisher>().AddTransient<PocGitOpsCommit>()
            .AddTransient<PocActedPublisher>().AddTransient<PocGitOpsDelete>() // 2026-11-23-c81ed
            .AddTransient<PocAppTemplateDefaults>().AddTransient<PocAppTemplateWrite>()
            .AddTransient<PocTemplateExample>().AddSingleton<PocTemplateChecklist>() // 2026-12-01-ebf3c
            .AddTransient<IPocTemplateCheck, PocTemplateCheck>().AddSingleton<PocVariablesReach>().AddSingleton<PocSealedScope>()
            .AddTransient<ICommandHandler<GitOpsCommitContext>, GitOpsCommitHandler>();
    }
}
