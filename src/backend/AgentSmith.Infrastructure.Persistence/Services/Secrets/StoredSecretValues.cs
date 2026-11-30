using System.Security.Cryptography;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Infrastructure.Persistence.Services.Secrets;

/// <summary>
/// 2026-11-17-f3a8d: the stored secret values, opened once per configuration load — the load is what runs and the
/// masker both read, so they see one generation. A row the running keys cannot open resolves to nothing and is said
/// as a configuration finding naming the secret and its key id; a missing key with rows stored is said the same way.
/// The load reads through a scope of its own, because the loader is called from places that hold none.
/// 2026-11-23-933dg: a PoC variable never resolves as a catalog secret, never enters the unreadable map or its finding,
/// and never reaches ISecretValues.All(); a run of its PoC's project masks it instead.
/// 2026-11-30-9f35a: project rows are opened too, joined to their project's config row, into the load's per-project maps;
/// one that does not open is an advisory finding on its project.
/// </summary>
public sealed class StoredSecretValues(
    IServiceScopeFactory scopes, MasterKeyRing keys, SecretEnvelope envelope, IStartupFindings findings,
    ILogger<StoredSecretValues> logger) : IStoredSecretValues
{
    public StoredSecretLoad Load()
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AgentSmithDbContext>();
        var rows = db.Set<StoredSecret>().Where(s => s.Scope == SecretScope.InstallationText).ToList();
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var unreadable = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in rows)
            if (Open(row, out var reason) is { } value) values[row.Name] = value;
            else Unreadable(row, unreadable, reason!);
        var (projectValues, projectUnreadable) = OpenProjects(db);
        return new StoredSecretLoad(values, unreadable) { ProjectValues = projectValues, ProjectUnreadable = projectUnreadable };
    }

    private (Dictionary<string, IReadOnlyDictionary<string, string>>, Dictionary<string, IReadOnlyDictionary<string, string>>) OpenProjects(
        AgentSmithDbContext db)
    {
        var rows = db.Set<StoredSecret>().Where(s => s.ProjectEntityId != null)
            .Join(db.Set<ConfigEntity>().Where(e => e.EntityType == UnmovedTicketRepository.ProjectDocType),
                s => s.ProjectEntityId, e => (long?)e.Id, (s, e) => new { Row = s, Project = e.EntityId }).ToList();
        var values = new Dictionary<string, IReadOnlyDictionary<string, string>>(ConfigNames.Comparer);
        var unreadable = new Dictionary<string, IReadOnlyDictionary<string, string>>(ConfigNames.Comparer);
        foreach (var joined in rows)
            if (OpenProjectRow(joined.Row, out var reason) is { } value) Of(values, joined.Project)[joined.Row.Name] = value;
            else Of(unreadable, joined.Project)[joined.Row.Name] = ProjectUnreadable(joined.Row, joined.Project, reason!);
        return (values, unreadable);
    }

    private static Dictionary<string, string> Of(Dictionary<string, IReadOnlyDictionary<string, string>> map, string project)
    {
        if (map.TryGetValue(project, out var found)) return (Dictionary<string, string>)found;
        var created = new Dictionary<string, string>(StringComparer.Ordinal);
        map[project] = created;
        return created;
    }

    // The envelope binds the Scope text, the join reads the foreign key: a row whose two disagree opens for no project.
    private string? OpenProjectRow(StoredSecret row, out string? reason)
    {
        if (SecretScope.Parse(row.Scope)?.ProjectEntityId == row.ProjectEntityId) return Open(row, out reason);
        reason = "its scope names another project than its project key";
        return null;
    }

    private string? Open(StoredSecret row, out string? reason)
    {
        if (keys.Find(row.KeyId) is not { } key)
        {
            reason = NoKey();
            return null;
        }
        reason = null;
        try
        {
            return envelope.Open(StoredSecretNames.Envelope(row), StoredSecretRepository.Sealed(row), key);
        }
        catch (CryptographicException ex)
        {
            logger.LogWarning(ex, "The stored secret {Name} of {Scope} did not open under key {KeyId}", row.Name, row.Scope, row.KeyId);
            reason = "it did not open under its key (tampered or wrapped by another key)";
            return null;
        }
    }

    private string NoKey() => keys.Current is null
        ? $"no master key is configured ({keys.Problem ?? MasterKeyRing.Variable + " or " + MasterKeyRing.WrappedVariable})"
        : "the master key that wrapped it is neither the current nor the previous one";

    // 2026-11-18-78efb: a webhook or Slack signing secret left unreadable refuses every delivery, so the finding says so.
    private void Unreadable(StoredSecret row, Dictionary<string, string> unreadable, string reason)
    {
        unreadable[row.Name] = $"{reason} (key {row.KeyId})";
        findings.Record(new StartupFinding(StartupSubsystems.Configuration, StartupFindingSeverity.Advisory,
            $"The stored value of secret '{row.Name}' (key {row.KeyId}) cannot be read: {reason}. It resolves empty; "
            + "a webhook or Slack signing secret in this state refuses every delivery until its value is set again.",
            Field: "secrets"));
    }

    private string ProjectUnreadable(StoredSecret row, string project, string reason)
    {
        findings.Record(new StartupFinding(StartupSubsystems.Configuration, StartupFindingSeverity.Advisory,
            $"The stored value of project secret '{row.Name}' (key {row.KeyId}) cannot be read: {reason}. It resolves to "
            + "nothing (never to an installation value of the same name); set it again on the project's secrets.",
            Project: project, Field: $"secrets.{row.Name}"));
        return $"{reason} (key {row.KeyId})";
    }
}
