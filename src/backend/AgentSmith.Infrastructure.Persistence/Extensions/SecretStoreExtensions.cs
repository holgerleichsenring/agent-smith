using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services.Secrets;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using AgentSmith.Contracts.Naming;

namespace AgentSmith.Infrastructure.Persistence.Extensions;

/// <summary>2026-11-17-f3a8d: the installation's secret store — the master keys from the environment (2026-11-17-f3a8e:
/// raw, or wrapped and unwrapped by Azure Key Vault), the envelope, the write-only vault and the values a configuration
/// load opens.</summary>
public static class SecretStoreExtensions
{
    public static IServiceCollection AddSecretStore(this IServiceCollection services)
    {
        // 2026-11-17-f3a8e: a wrapped master key is unwrapped by Azure Key Vault when the ring is first asked for.
        services.AddSingleton(_ => new MasterKeyRing(ProductVariables.Get, new AzureKeyVaultUnwrap()));
        services.AddSingleton<SecretEnvelope>().TryAddSingleton(TimeProvider.System);
        services.AddScoped<StoredSecretRepository>().AddScoped<ISecretVault>(sp => sp.GetRequiredService<StoredSecretRepository>());
        services.AddSingleton<IStoredSecretValues, StoredSecretValues>();
        // 2026-11-23-933dg: the PoC variables, opened for a poc- run's mask frame and for the sealing step only.
        services.AddSingleton<PocSecretValues>().AddSingleton<IPocMaskValues>(sp => sp.GetRequiredService<PocSecretValues>())
            .AddSingleton<IPocVariableValues>(sp => sp.GetRequiredService<PocSecretValues>())
            .AddSingleton<IPocSealFingerprint, PocSealFingerprint>();
        services.AddSingleton<PersonalTokenHasher>(); // 2026-11-29-6a82
        services.AddSingleton<IProjectConfigRows, ProjectConfigRows>(); // 2026-11-30-9f35a
        services.AddSingleton<IProjectSecretStates, ProjectSecretStates>(); // 2026-11-30-9f35d
        return services;
    }
}
