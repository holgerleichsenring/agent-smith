using AgentSmith.Contracts.Decisions;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Core.Services;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using AgentSmith.Infrastructure.Core.Services.Configuration.Studio;
using AgentSmith.Infrastructure.Core.Services.Demo;
using AgentSmith.Infrastructure.Core.Services.Skills;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Infrastructure.Core;

/// <summary>
/// Registers non-provider infrastructure services (config, detection, generation) with the DI container.
/// </summary>
public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddAgentSmithCore(this IServiceCollection services)
    {
        // p0391a: the findings list every startup dependency and configuration rule
        // records into instead of throwing. Singleton — it IS the installation's
        // current "what is wrong" picture, read by the endpoint and the dashboard.
        services.AddSingleton<IStartupFindings, StartupFindings>();
        services.AddSingleton<ProjectConfigNormalizer>();
        services.AddSingleton<EffectiveTriggerBuilder>();
        services.AddSingleton<DeploymentDefaultsApplier>();
        // p0281a: connection repo discovery — the snapshot (hot cache) + durable disk
        // last-good + the sync glob expander the catalog resolver uses. The discovery
        // providers + refresher live in AgentSmith.Infrastructure (HTTP).
        // 2026-10-02-5f89c: TryAdd, the CLI's; 2026-10-02-5ab2a: the server replaces both with the database store.
        services.TryAddSingleton<IConnectionRepoSnapshot, InMemoryConnectionRepoSnapshot>();
        services.TryAddSingleton<IConnectionRepoSnapshotStore, DiskConnectionRepoSnapshotStore>();
        services.AddSingleton<RepoGlobExpander>();
        // p0285: deterministic URL builder for exact (wildcard-free) connection repo refs.
        services.AddTransient<IConnectionRepoUrlBuilder, ConnectionRepoUrlBuilder>();
        services.AddSingleton<RepoCatalogBuilder>();
        services.AddSingleton<TrackerCatalogBuilder>();
        services.AddSingleton<ProjectRepoResolver>();
        services.AddSingleton<DeploymentEnvironmentResolver>(); // 2026-11-18-3863a
        services.AddSingleton<ProjectTemplateResolver>();
        services.AddSingleton<ResolvedProjectBuilder>();
        services.AddSingleton<ConfigCatalogResolver>();
        // p0506: ${NAME} resolution for the secrets map, registry tokens and a
        // project's jira_trigger.secret — the environment read is injected so a
        // test never mutates the process the rest of the suite runs in.
        services.AddSingleton(_ => new ConfigSecretReferences(Environment.GetEnvironmentVariable));
        // p0506: the one platform->secret table the verifier, the tracker-auth check
        // and the connections panel all read.
        services.AddSingleton<IWebhookSecretResolver>(
            _ => new Services.Webhooks.WebhookSecretResolver(Environment.GetEnvironmentVariable));
        // p0349: the shared raw->typed pipeline both the file loader and the
        // server's DB loader run over a RawAgentSmithConfig.
        services.AddSingleton<RawConfigMaterializer>();
        services.AddTransient<ModelRoleFindings>();
        services.AddTransient<LegacyCredentialMigration>(); // 2026-10-02-5f89a
        services.AddSingleton<IMaterializingSecrets, MaterializingSecrets>(); // 2026-10-02-5f89a
        services.AddTransient<Services.Configuration.Retired.RawConfigTreeReader>();
        services.AddTransient<Services.Configuration.Retired.ConfigKeyPathMatcher>();
        services.AddTransient<Services.Configuration.Retired.RetiredConfigKeyDetector>();
        services.AddSingleton<IConfigurationLoader, YamlConfigurationLoader>();
        // p0345/p0349: config studio — the catalog behind IConfigStore. The
        // read-only file store keeps the CLI/pipelines running purely from
        // codeably.yml with zero DB; the server swaps in DbConfigStore.
        services.AddSingleton<IConfigStoreLocation, EnvConfigStoreLocation>();
        services.AddSingleton<IConfigStore, FileConfigStore>();
        // p0349: the type<->model assembly map, shared by DbConfigStore + the
        // server's DB configuration loader; and the bootstrap reader that pulls
        // persistence + secret names from the file before the DB is reachable.
        // p0392: what the server would say about an unsaved studio draft, from the
        // server's own rule objects.
        services.AddSingleton<Services.Configuration.Studio.ConfigDraftRules>();
        services.AddSingleton<IThemeCheck, Services.Configuration.Theme.ThemeCheck>(); // 2026-12-03-2ab4b
        services.AddSingleton<ConfigDocumentAssembler>();
        services.AddTransient<StoredKeyDiff>();
        services.AddTransient<ConfigImportPlanner>();
        // p0503b: the auth block reaches the bootstrap from the environment as well as
        // the file, so the reader takes the overlay that decides which wins per field.
        services.AddSingleton<AuthEnvironmentOverlay>();
        // 2026-09-04-102b: and the database the store lives in reaches both the server's
        // bootstrap read and the migrating CLI from the environment through this one overlay.
        services.AddSingleton<PersistenceEnvironmentOverlay>();
        services.AddSingleton<BootstrapConfigReader>();
        services.AddSingleton<ConceptVocabularyLoader>();
        services.AddSingleton<ConceptVocabularyValidator>();
        // p0313b: the body resolver inlines a master's {{ref:<slug>}} citations from
        // the catalog's references/ directory, so the shared methodology has one home.
        services.AddSingleton<ISkillReferenceSource, CatalogSkillReferenceSource>();
        services.AddSingleton<ISkillBodyResolver, SkillBodyResolver>();
        // p0111d: provider-override plumbing. Default registration uses an empty
        // AgentSmithConfig (PrimaryProvider=null → no overrides). Composition roots
        // that want to honor an operator-set PrimaryProvider register a populated
        // AgentSmithConfig before this call to win the last-binding race.
        services.AddSingleton<AgentSmithConfig>(_ => AgentSmithConfig.Empty());
        services.AddSingleton<IActiveProviderResolver, ActiveProviderResolver>();
        services.AddSingleton<IProviderOverrideResolver, ProviderOverrideResolver>();
        services.AddSingleton<ISkillLoader, YamlSkillLoader>();
        // p0403: the decision→event mapping is injected, not reached for statically.
        services.AddSingleton<Services.DecisionEventMirror>();
        // p0403: config codecs are services — one options/serializer instance per host.
        services.AddSingleton<Services.Configuration.RawConfigYaml>();
        services.AddSingleton<Services.Configuration.Studio.ConfigDocJson>();
        services.AddSingleton<Services.Configuration.Studio.ConfigYamlExporter>();
        services.AddSingleton<IDecisionLogger, RepositoryDecisionLogger>().AddSingleton<IDefaultVerdictFile, RepositoryVerdictFile>();

        services.AddSingleton<IAgentSmithPaths, AgentSmithPaths>();
        // p0182: disk-backed ProjectMap cache is the CLI-safe default.
        // RedisExtensions (server-only) swaps in RedisProjectMapStore.
        services.AddSingleton<IProjectMapStore, DiskProjectMapStore>();

        // p0326: the demo's bundled sample project rides the same embedded-tarball shape.
        services.AddSingleton<IEmbeddedDemoSample, EmbeddedDemoSample>();
        services.AddSkillsCatalog();

        return services;
    }
}
