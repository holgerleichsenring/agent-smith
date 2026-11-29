using AgentSmith.Contracts.Services;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Server.Services.Admin.Repairs;

/// <summary>
/// 2026-11-29-c7c2f: the server's half of the repairs — the run, the config preview, and the contracts the repair kinds
/// reach over the relational store, as the admin assistant's readers beside them do.
/// </summary>
public static class AdminRepairExtensions
{
    public static IServiceCollection AddAdminRepairs(this IServiceCollection services)
    {
        services.AddScoped<IRepairRun, RepairRun>().AddScoped<ConfigChangePreview>();
        services.AddScoped<IConversationTranscripts, ConversationTranscripts>();
        // The pump's own drop, registered for the repair; the pump composes its copy beside itself as before.
        services.AddSingleton<ICapacityQueueDrop, CapacityQueueDrop>();
        return services;
    }
}
