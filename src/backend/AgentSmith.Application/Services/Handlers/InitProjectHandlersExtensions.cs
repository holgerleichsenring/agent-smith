using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// p0490: the init-project pipeline's own tail — commit the generated files and open a
/// pull request per repo, cross-link the siblings, then finish what was opened
/// (2026-11-17-713ea: always). Registered together because they are one
/// story about one pipeline, and because the general handler registry is at its size
/// limit and may only get shorter.
/// </summary>
public static class InitProjectHandlersExtensions
{
    public static IServiceCollection AddInitProjectHandlers(this IServiceCollection services)
    {
        // 2026-09-23-4711: one component's producer match, extracted from the dispatcher.
        services.AddTransient<BootstrapRoundMatch>();
        // 2026-09-23-4711: the retirement runs between the rounds and the commit — a context
        // the derivation dropped is moved aside before the pull request is composed.
        services.AddTransient<BootstrapContextRetirement>();
        services.AddTransient<ICommandHandler<BootstrapRetireContext>, BootstrapRetireHandler>();
        // 2026-11-30-de1eb: re-running init moves the retired methodology directory, right after the checkout.
        services.AddTransient<MetaDirectoryMove>().AddTransient<InitBranchCommit>();
        services.AddTransient<ICommandHandler<MoveMetaDirectoryContext>, MoveMetaDirectoryHandler>();
        services.AddTransient<ICommandHandler<InitCommitContext>, InitCommitHandler>();
        services.AddTransient<ICommandHandler<PrCrossLinkContext>, PrCrossLinkHandler>();
        services.AddTransient<ICommandHandler<InitCompleteContext>, InitCompleteHandler>();
        services.AddTransient<PullRequestCompleter>(); // 2026-11-17-023fa
        services.AddTransient<PullRequestMergeSequence>(); // 2026-11-17-3435b; 2026-11-25-9992h: no approval step
        services.AddTransient<PullRequestCiStart>(); // 2026-11-24-f9c5d
        services.AddTransient<PullRequestBaseGuard>().AddTransient<PullRequestDraftStep>(); // 2026-11-23-31dce, 8d16
        services.AddTransient<PullRequestBuildRequeue>(); // 2026-11-23-0219
        services.AddTransient<ICommandHandler<CompletePullRequestsContext>, CompletePullRequestsHandler>();
        services.AddTransient<ICommandHandler<OpenTicketSeriesContext>, Series.OpenTicketSeriesHandler>(); // 2026-11-25-96aea
        return services;
    }
}
