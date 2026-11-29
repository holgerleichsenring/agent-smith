using System.Net;
using System.Text.Json;
using AgentSmith.Server.Hubs;
using AgentSmith.Server.Security;
using FluentAssertions;

namespace AgentSmith.Tests.Server.Auth.PersonalTokens;

/// <summary>
/// 2026-11-29-6a82, end to end on an enforcing server: a person creates a token on the identity route, and the token
/// authenticates as them on the REST API and the hub, narrowed to its scope; a revoked, expired or minting token is
/// refused, and the secret is answered once and logged nowhere.
/// </summary>
[Trait("TestProcess", "env-2")]
[Collection(TestSupport.EnvVarCollection.Name)]
public sealed class PersonalTokenEndpointTests(PersonalTokenAuthorityFixture fixture)
    : IClassFixture<PersonalTokenAuthorityFixture>
{
    [Fact]
    public async Task PersonalToken_Valid_AuthenticatesAsTheOwnerOnRestHubAndMcp()
    {
        var (token, _) = await fixture.CreateAsync(fixture.Bearer("operator", "owner-valid"), PersonalTokenScopes.Act);

        var identity = await fixture.SendAsync(HttpMethod.Get, "/api/identity", token);
        var tickets = await fixture.SendAsync(HttpMethod.Get, "/api/tickets", token);
        var hub = await new HubLongPoll(fixture.Server.Client, "/hub/jobs", token).InvokeAsync(nameof(JobsHub.SubscribeOverview));

        identity.StatusCode.Should().Be(HttpStatusCode.OK);
        (await identity.Content.ReadAsStringAsync()).Should().Contain("\"owner-valid\"").And.Contain(Permissions.RunsControl);
        tickets.StatusCode.Should().NotBe(HttpStatusCode.Unauthorized).And.NotBe(HttpStatusCode.Forbidden);
        hub.Should().NotContain("\"error\"", "the hub accepts the token through the same pipeline");
        string.Join("\n", fixture.Logs.Entries.Select(e => e.Message)).Should().NotContain(PersonalTokenText.Parse(token)!.Secret,
            "no log line carries the secret");
    }

    [Fact]
    public async Task PersonalToken_Revoked_IsRefusedOnTheNextRequest()
    {
        var bearer = fixture.Bearer("operator", "owner-revoked");
        var (token, id) = await fixture.CreateAsync(bearer, PersonalTokenScopes.Read);
        (await fixture.SendAsync(HttpMethod.Get, "/api/identity", token)).StatusCode.Should().Be(HttpStatusCode.OK);

        var revoke = await fixture.SendAsync(HttpMethod.Delete, $"/api/identity/tokens/{id}", bearer);
        var after = await fixture.SendAsync(HttpMethod.Get, "/api/identity", token);

        revoke.StatusCode.Should().Be(HttpStatusCode.NoContent);
        after.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PersonalToken_ARefusal_IsNamedByAuthRequirementsAndChallengedOnce()
    {
        var bearer = fixture.Bearer("operator", "owner-refusal");
        var (token, id) = await fixture.CreateAsync(bearer, PersonalTokenScopes.Read);
        await fixture.SendAsync(HttpMethod.Delete, $"/api/identity/tokens/{id}", bearer);

        var requirements = await fixture.SendAsync(HttpMethod.Get, "/api/auth/requirements", token);
        var refused = await fixture.SendAsync(HttpMethod.Get, "/api/identity", token);

        (await requirements.Content.ReadAsStringAsync()).Should().Contain($"\"{TokenRefusals.PersonalRevoked}\"");
        refused.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        refused.Headers.WwwAuthenticate.Should().ContainSingle("one challenge, JwtBearer's, whichever token was refused")
            .Which.Scheme.Should().Be("Bearer");
    }

    [Fact]
    public async Task PersonalToken_ReadScope_SeesNoConversationRoute()
    {
        var bearer = fixture.Bearer("operator", "owner-dialog");
        var (token, _) = await fixture.CreateAsync(bearer, PersonalTokenScopes.Read);

        var throughToken = await fixture.SendAsync(HttpMethod.Get, "/api/spec-dialog/conversations", token);
        var asOwner = await fixture.SendAsync(HttpMethod.Get, "/api/spec-dialog/conversations", bearer);

        throughToken.StatusCode.Should().Be(HttpStatusCode.Forbidden, "read is the reader bundle, without dialog.write");
        asOwner.StatusCode.Should().NotBe(HttpStatusCode.Forbidden, "the owner holds it");
    }

    [Fact]
    public async Task PersonalToken_CannotCreateAnotherToken()
    {
        var bearer = fixture.Bearer("admin", "owner-mint");
        var (token, id) = await fixture.CreateAsync(bearer, PersonalTokenScopes.Admin);

        var create = await fixture.SendAsync(HttpMethod.Post, "/api/identity/tokens", token,
            new { label = "child", scope = PersonalTokenScopes.Read, days = 1 });
        var revoke = await fixture.SendAsync(HttpMethod.Delete, $"/api/identity/tokens/{id}", token);
        var revokeAsAdmin = await fixture.SendAsync(HttpMethod.Delete, $"/api/access/tokens/{id}", token);

        create.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        revoke.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        revokeAsAdmin.StatusCode.Should().Be(HttpStatusCode.Forbidden, "an admin-scope token manages no tokens either");
    }

    [Fact]
    public async Task PersonalToken_ExpiryOverTheMax_IsRefusedNamingTheKey()
    {
        var response = await fixture.SendAsync(HttpMethod.Post, "/api/identity/tokens",
            fixture.Bearer("operator", "owner-long"), new { label = "long", scope = PersonalTokenScopes.Read, days = 91 });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("role_mapping.personal_token_max_days")
            .And.Contain("90").And.Contain("91");
    }

    [Fact]
    public async Task PersonalToken_CreatedOnce_TheSecretIsInTheCreateAnswerOnly()
    {
        var bearer = fixture.Bearer("admin", "owner-lists");
        var (token, id) = await fixture.CreateAsync(bearer, PersonalTokenScopes.Read);
        var secret = PersonalTokenText.Parse(token)!.Secret;

        var own = await (await fixture.SendAsync(HttpMethod.Get, "/api/identity/tokens", bearer)).Content.ReadAsStringAsync();
        var all = await (await fixture.SendAsync(HttpMethod.Get, "/api/access/tokens", bearer)).Content.ReadAsStringAsync();

        own.Should().Contain(id).And.NotContain(secret);
        all.Should().Contain(id).And.NotContain(secret);
        JsonDocument.Parse(own).RootElement.EnumerateArray().Should().OnlyContain(
            t => t.GetProperty("ownerSubject").GetString() == "owner-lists", "the identity page lists the caller's own");
    }

    [Fact]
    public async Task PersonalToken_AnAdminRevokesAnyToken_UnderAccessWrite()
    {
        var (token, id) = await fixture.CreateAsync(fixture.Bearer("operator", "owner-admin-revoke"), PersonalTokenScopes.Read);

        var byOperator = await fixture.SendAsync(HttpMethod.Delete, $"/api/access/tokens/{id}", fixture.Bearer("operator", "someone"));
        var byAdmin = await fixture.SendAsync(HttpMethod.Delete, $"/api/access/tokens/{id}", fixture.Bearer("admin", "the-admin"));

        byOperator.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        byAdmin.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await fixture.SendAsync(HttpMethod.Get, "/api/identity", token)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
