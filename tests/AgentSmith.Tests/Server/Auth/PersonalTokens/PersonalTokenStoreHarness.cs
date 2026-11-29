using System.Security.Cryptography;
using AgentSmith.Contracts.Models.Access;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services;
using AgentSmith.Infrastructure.Persistence.Services.Secrets;
using AgentSmith.Tests.TestSupport;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.Server.Auth.PersonalTokens;

/// <summary>
/// 2026-11-29-6a82: the token store over a migrated in-memory SQLite, with the master keys STATED per store — so a
/// case issues under one ring and reads under another, which is what a rotation is.
/// </summary>
internal sealed class PersonalTokenStoreHarness : IDisposable
{
    private readonly SqliteConnection _connection = MigratedStoreTemplate.OpenCopy();
    private readonly ServiceProvider _provider;

    public PersonalTokenStoreHarness()
    {
        var services = new ServiceCollection();
        services.AddScoped<IUnitOfWork>(_ => MigratedStoreTemplate.Context(_connection));
        services.AddScoped<PersonalTokenRepository>();
        _provider = services.BuildServiceProvider();
    }

    public static string NewKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    /// <summary>A store whose ring holds this current key and, when named, this previous one.</summary>
    public EfPersonalTokenStore Store(string? current, string? previous = null) => new(
        _provider.GetRequiredService<IServiceScopeFactory>(),
        new PersonalTokenHasher(new MasterKeyRing(name => name switch
        {
            MasterKeyRing.Variable => current,
            MasterKeyRing.Variable + "_PREVIOUS" => previous,
            _ => null,
        })));

    public static PersonalTokenRecord Record(string id, string owner = "owner", DateTimeOffset? expires = null) => new(
        id, owner, owner, "label", "read", ["operator"], [], [], DateTimeOffset.UtcNow,
        expires ?? DateTimeOffset.UtcNow.AddDays(1), null, null, null, string.Empty);

    public void Dispose()
    {
        _provider.Dispose();
        _connection.Dispose();
    }
}
