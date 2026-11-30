using AgentSmith.Application.Services.Sandbox;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Secrets;

/// <summary>
/// 2026-11-30-9f35b: the secrets a project's own sites name — each registries[i].token <c>${NAME}</c>, each
/// machine.&lt;hoster&gt;.auth, each sandbox.secrets env and repo_env <c>${NAME}</c> — read from the RAW project document in
/// the config store (the resolved project holds values, not references), each with its source. Names and sources only.
/// </summary>
public sealed class ProjectSecretReferences(IConfigStore store, ISecretValues values)
{
    public IReadOnlyList<ProjectSecretReference> Of(string project)
    {
        if (store.GetProjects().FirstOrDefault(p => ConfigNames.AreSame(p.Id, project)) is not { } raw) return [];
        return [.. Named(raw).Select(r => Answer(raw.Id, r.Field, r.Name))];
    }

    // A registry token also resolves from the environment variable it names (ConfigSecretReferences), so one set only
    // there is the installation's, not missing.
    private ProjectSecretReference Answer(string project, string field, string name)
    {
        var source = values.SourceIn(project, name);
        if (source.Source == SecretSource.Missing && field.StartsWith("registries[", StringComparison.Ordinal)
            && !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(name)))
            source = new SecretSourceAnswer(SecretSource.Installation, false);
        return new ProjectSecretReference(field, name, source.Source, source.Shadows);
    }

    private static IEnumerable<(string Field, string Name)> Named(ProjectEntity raw) =>
        Registries(raw).Concat(Machine(raw.Machine)).Concat(Sandbox(raw.Sandbox?.Structured?.Secrets));

    private static IEnumerable<(string, string)> Registries(ProjectEntity raw) =>
        (raw.Registries ?? []).Select((r, i) => (Field: $"registries[{i}].token", r.Token))
            .Where(r => Stored(r.Token) is not null).Select(r => (r.Field, Stored(r.Token)!));

    private static IEnumerable<(string, string)> Machine(ProjectMachine? machine) =>
        new[] { ("github", machine?.Github), ("gitlab", machine?.Gitlab), ("azure_devops", machine?.AzureDevops) }
            .Where(h => !string.IsNullOrWhiteSpace(h.Item2?.Auth)).Select(h => ($"machine.{h.Item1}.auth", h.Item2!.Auth.Trim()));

    private static IEnumerable<(string, string)> Sandbox(SandboxSecrets? secrets) =>
        (secrets?.Env ?? []).Select(e => ($"sandbox.secrets.env.{e.Key}", e.Value))
            .Concat((secrets?.RepoEnv ?? []).SelectMany(r => (r.Value ?? []).Select(e => ($"sandbox.secrets.repo_env.{r.Key}.{e.Key}", e.Value))))
            .Where(e => Stored(e.Item2) is not null).Select(e => (e.Item1, Stored(e.Item2)!));

    private static string? Stored(string? value) => SandboxSecretReference.TryParseStored(value, out var name) ? name : null;
}
