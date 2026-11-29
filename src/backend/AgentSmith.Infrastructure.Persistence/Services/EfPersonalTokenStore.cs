using AgentSmith.Contracts.Models.Access;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services.Secrets;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Infrastructure.Persistence.Services;

/// <summary>
/// 2026-11-29-6a82: the singleton facade over the scoped token repository, one scope per operation like the observed
/// callers'. Hashing and verifying go through <see cref="PersonalTokenHasher"/>; a row verified under the previous
/// master key is re-hashed under the current one, so a token used during a rotation survives it.
/// </summary>
public sealed class EfPersonalTokenStore(IServiceScopeFactory scopes, PersonalTokenHasher hasher) : IPersonalTokenStore
{
    public string? Unavailable => hasher.CurrentKeyId is null
        ? $"No master key is configured, so no token can be issued: set {MasterKeyRing.Variable} (base64 of 32 bytes), "
          + $"{MasterKeyRing.Variable}_FILE, or {MasterKeyRing.WrappedVariable} with {MasterKeyRing.VaultKeyVariable}."
        : null;

    public Task AddAsync(PersonalTokenRecord record, string secret, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(record);
        var keyId = hasher.CurrentKeyId ?? throw new InvalidOperationException(Unavailable);
        return InScopeAsync(r => r.AddAsync(PersonalTokenRows.Entity(record, hasher.Hash(secret), keyId), ct));
    }

    public Task<PersonalTokenLookup> VerifyAsync(string id, string secret, CancellationToken ct) =>
        InScopeAsync(async r =>
        {
            if (await r.FindAsync(id, ct) is not { } row) return new PersonalTokenLookup(PersonalTokenVerdict.Unknown, null);
            var verdict = hasher.Verify(secret, row.KeyId, row.Hash);
            if (verdict == PersonalTokenVerdict.Verified && hasher.IsPrevious(row.KeyId)) await RehashAsync(r, row, secret, ct);
            return new PersonalTokenLookup(verdict, Map(row));
        });

    public Task<PersonalTokenRecord?> FindAsync(string id, CancellationToken ct) =>
        InScopeAsync(async r => await r.FindAsync(id, ct) is { } row ? Map(row) : null);

    public Task<IReadOnlyList<PersonalTokenRecord>> AllAsync(CancellationToken ct) =>
        InScopeAsync(async r => (IReadOnlyList<PersonalTokenRecord>)[.. (await r.AllAsync(ct)).Select(Map)]);

    public Task<bool> RevokeAsync(string id, string by, DateTimeOffset at, CancellationToken ct) =>
        InScopeAsync(async r =>
        {
            if (await r.FindAsync(id, ct) is not { RevokedAt: null } row) return false;
            (row.RevokedAt, row.RevokedBy) = (at, by);
            await r.SaveAsync(ct);
            return true;
        });

    public Task<int> RevokeOwnedByAsync(IReadOnlySet<string> owners, string by, DateTimeOffset at, CancellationToken ct) =>
        InScopeAsync(async r =>
        {
            var rows = await r.UnrevokedOwnedByAsync(owners, ct);
            foreach (var row in rows) (row.RevokedAt, row.RevokedBy) = (at, by);
            if (rows.Count > 0) await r.SaveAsync(ct);
            return rows.Count;
        });

    public Task TouchAsync(string id, DateTimeOffset at, CancellationToken ct) =>
        InScopeAsync(async r =>
        {
            if (await r.FindAsync(id, ct) is not { } row) return 0;
            row.LastUsed = at;
            await r.SaveAsync(ct);
            return 1;
        });

    public Task<PersonalTokenKeyCounts> KeyCountsAsync(DateTimeOffset now, CancellationToken ct) =>
        InScopeAsync(async r =>
        {
            var live = (await r.AllAsync(ct)).Where(row => row.RevokedAt is null && row.Expires > now).ToList();
            return new PersonalTokenKeyCounts(
                live.Count(row => hasher.IsPrevious(row.KeyId)), live.Count(row => !hasher.Holds(row.KeyId)));
        });

    private async Task RehashAsync(PersonalTokenRepository repository, PersonalAccessToken row, string secret, CancellationToken ct)
    {
        (row.Hash, row.KeyId) = (hasher.Hash(secret), hasher.CurrentKeyId!);
        await repository.SaveAsync(ct);
    }

    private PersonalTokenRecord Map(PersonalAccessToken row) => PersonalTokenRows.Map(row, !hasher.Holds(row.KeyId));

    private async Task<T> InScopeAsync<T>(Func<PersonalTokenRepository, Task<T>> op)
    {
        using var scope = scopes.CreateScope();
        return await op(scope.ServiceProvider.GetRequiredService<PersonalTokenRepository>());
    }

    private Task InScopeAsync(Func<PersonalTokenRepository, Task> op) => InScopeAsync(async r =>
    {
        await op(r);
        return 0;
    });
}
