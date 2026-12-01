using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Contracts.Commands;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Application.Services.Pocs.Transfer;

/// <summary>2026-12-01-bfd2a: the poc-transfer run's step and the pieces it copies with.</summary>
public static class PocTransferExtensions
{
    public static IServiceCollection AddPocTransfer(this IServiceCollection services) =>
        services.AddTransient<PocTransferFiles>().AddTransient<PocTransferCopy>().AddTransient<PocTransferPlaces>()
            .AddTransient<ICommandHandler<PocTransferContext>, PocTransferHandler>();
}
