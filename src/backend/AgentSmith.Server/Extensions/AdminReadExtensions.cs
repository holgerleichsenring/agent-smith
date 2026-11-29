using AgentSmith.Server.Services.Admin.Read;
using AgentSmith.Server.Services.Rework;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Server.Extensions;

/// <summary>2026-11-29-c7c2d: the readers behind the /api/admin state routes, scoped with the request's unit of work.</summary>
internal static class AdminReadExtensions
{
    internal static IServiceCollection AddAdminReads(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<PrHostReaders>();
        services.AddSingleton<PullRequestOfRepository>();
        services.AddScoped<AdminLeaseReader>().AddScoped<AdminQueueReader>().AddScoped<AdminSeriesRecordReader>()
            .AddScoped<AdminTranscriptReader>().AddScoped<LivePullRequestReader>();
        return services;
    }
}
