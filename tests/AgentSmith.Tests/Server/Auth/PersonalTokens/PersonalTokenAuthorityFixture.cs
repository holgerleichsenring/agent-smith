using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using AgentSmith.Infrastructure.Persistence.Services.Secrets;
using AgentSmith.Tests.TestSupport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Tests.Server.Auth.PersonalTokens;

/// <summary>
/// 2026-11-29-6a82: an enforcing server with a migrated store, a master key of its own and every log entry recorded —
/// so a case creates a token through the route, uses it, and looks for its secret everywhere it could leak.
/// </summary>
public sealed class PersonalTokenAuthorityFixture : AuthorityFixture
{
    private static readonly string Key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    internal RecordingLoggerProvider Logs { get; } = new();

    protected override bool MigratesStore => true;

    protected override Action<IServiceCollection>? Services => services =>
    {
        services.RemoveAll<MasterKeyRing>();
        services.AddSingleton(new MasterKeyRing(name => name == MasterKeyRing.Variable ? Key : null));
        services.AddSingleton<ILoggerProvider>(Logs);
    };

    protected override string AuthYaml(string authority) => $"""
        auth:
          authority: {authority}
          audience: {Audience}
          enforce: true
          role_claim: roles
          name_claim: sub
        """;

    /// <summary>A signed-in bearer holding one directory role.</summary>
    public string Bearer(string role, string subject) =>
        Issuer.Token(Audience, extra: [new Claim("roles", role)], subject: subject);

    public async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? bearer, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (bearer is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await Server.Client.SendAsync(request);
    }

    /// <summary>Creates a token through the identity route as this bearer and hands back the secret and its id.</summary>
    public async Task<(string Token, string Id)> CreateAsync(string bearer, string scope, int days = 7, string label = "agent")
    {
        var response = await SendAsync(HttpMethod.Post, "/api/identity/tokens", bearer, new { label, scope, days });
        var text = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException($"{(int)response.StatusCode}: {text}");
        using var document = JsonDocument.Parse(text);
        return (document.RootElement.GetProperty("token").GetString()!,
            document.RootElement.GetProperty("record").GetProperty("id").GetString()!);
    }
}
