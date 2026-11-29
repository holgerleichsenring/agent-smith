using System.Net;
using AgentSmith.Contracts.Models.Access;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Security;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.Server.Auth.PersonalTokens;

/// <summary>
/// 2026-11-29-6a82: the hub's token arrives in the query, is stripped on the first read and is kept for every later
/// authenticate pass — so a hub connection holding a personal token stays authenticated under the enforcing fallback
/// policy, which authenticates the request a second time. And a row's own state is what a refusal names.
/// </summary>
[Trait("TestProcess", "env-2")]
[Collection(TestSupport.EnvVarCollection.Name)]
public sealed class PersonalTokenHandshakeTests(PersonalTokenAuthorityFixture fixture)
    : IClassFixture<PersonalTokenAuthorityFixture>
{
    [Fact]
    public async Task PersonalToken_HubAccessToken_IsStrippedFromTheQuery()
    {
        var (token, _) = await fixture.CreateAsync(fixture.Bearer("reader", "hub-strip"), PersonalTokenScopes.Read);
        using var scope = fixture.Server.Services.CreateScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Path = "/hub/jobs";
        context.Request.QueryString = new QueryString($"?{HubHandshakeToken.ParameterName}={token}&negotiateVersion=1");

        var first = await context.AuthenticateAsync();
        var second = await context.AuthenticateAsync(BearerSchemes.Policy);

        first.Succeeded.Should().BeTrue();
        second.Succeeded.Should().BeTrue("the second pass reads the kept token, not the stripped query");
        first.Principal!.PersonalTokenId().Should().NotBeNull();
        first.Properties!.ExpiresUtc.Should().NotBeNull("a token's socket closes at the token's expiry");
        context.Request.QueryString.Value.Should().Be("?negotiateVersion=1");
    }

    [Fact]
    public async Task Jwt_OnTheHubQuery_ThroughThePolicyScheme_IsStillAcceptedAndStripped()
    {
        var jwt = fixture.Bearer("reader", "hub-jwt");
        using var scope = fixture.Server.Services.CreateScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Request.Path = "/hub/jobs";
        context.Request.QueryString = new QueryString($"?{HubHandshakeToken.ParameterName}={jwt}&negotiateVersion=1");

        var result = await context.AuthenticateAsync();

        result.Succeeded.Should().BeTrue("a JWT on the hub query reaches JwtBearer as before");
        result.Principal!.PersonalTokenId().Should().BeNull();
        result.Properties!.ExpiresUtc.Should().BeNull("a JWT hub connection keeps the lifetime it always had");
        context.Request.QueryString.Value.Should().Be("?negotiateVersion=1");
    }

    [Fact]
    public async Task PersonalToken_OnTheHub_UnderTheEnforcingFallbackPolicy_StaysAuthenticated()
    {
        var (token, _) = await fixture.CreateAsync(fixture.Bearer("reader", "hub-negotiate"), PersonalTokenScopes.Read);

        var negotiate = await fixture.Server.Client.PostAsync(
            $"/hub/jobs/negotiate?negotiateVersion=1&{HubHandshakeToken.ParameterName}={token}", null);

        negotiate.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task PersonalToken_Expired_IsRefusedWithItsReason()
    {
        var text = PersonalTokenText.Mint();
        await fixture.Server.Services.GetRequiredService<IPersonalTokenStore>().AddAsync(
            PersonalTokenStoreHarness.Record(text.Id, "expired-owner", DateTimeOffset.UtcNow.AddMinutes(-1)),
            text.Secret, CancellationToken.None);

        var refused = await fixture.SendAsync(HttpMethod.Get, "/api/identity", text.Reveal());
        var requirements = await fixture.SendAsync(HttpMethod.Get, "/api/auth/requirements", text.Reveal());

        refused.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await requirements.Content.ReadAsStringAsync()).Should().Contain($"\"{TokenRefusals.PersonalExpired}\"");
    }

    [Fact]
    public async Task PersonalToken_IssuedUnderARetiredKey_IsRefusedAndMarkedInTheAccessList()
    {
        var (token, id) = await fixture.CreateAsync(fixture.Bearer("operator", "retired-owner"), PersonalTokenScopes.Read);
        using (var scope = fixture.Server.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AgentSmithDbContext>();
            await db.Set<PersonalAccessToken>().Where(t => t.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.KeyId, "env:retired000000"));
        }

        var requirements = await fixture.SendAsync(HttpMethod.Get, "/api/auth/requirements", token);
        var list = await fixture.SendAsync(HttpMethod.Get, "/api/access/tokens", fixture.Bearer("admin", "lister"));

        (await requirements.Content.ReadAsStringAsync()).Should().Contain($"\"{TokenRefusals.PersonalRetiredKey}\"");
        (await list.Content.ReadAsStringAsync()).Should().Contain("\"retiredKey\":true");
    }

    [Fact]
    public async Task PersonalToken_WrongSecretOrUnknownId_AreRefusedWithTheirReasons()
    {
        var (token, _) = await fixture.CreateAsync(fixture.Bearer("operator", "wrong-owner"), PersonalTokenScopes.Read);
        var forged = token[..^1] + (token[^1] == 'A' ? 'B' : 'A');

        var wrong = await fixture.SendAsync(HttpMethod.Get, "/api/auth/requirements", forged);
        var unknown = await fixture.SendAsync(HttpMethod.Get, "/api/auth/requirements", PersonalTokenText.Mint().Reveal());

        (await wrong.Content.ReadAsStringAsync()).Should().Contain($"\"{TokenRefusals.PersonalSecret}\"");
        (await unknown.Content.ReadAsStringAsync()).Should().Contain($"\"{TokenRefusals.PersonalUnknown}\"");
    }
}
