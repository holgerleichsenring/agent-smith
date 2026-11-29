using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Access;
using AgentSmith.Server.Services.Startup;
using FluentAssertions;

namespace AgentSmith.Tests.Server.Auth.PersonalTokens;

/// <summary>2026-11-29-6a82: what a create needs before a token exists, and what a rotation finding says.</summary>
public sealed class PersonalTokenIssuerTests : IDisposable
{
    private static readonly TokenAuthorityConfig Auth = new() { Authority = "https://login.example/realm", NameClaim = "sub" };
    private readonly PersonalTokenStoreHarness _harness = new();

    [Fact]
    public async Task PersonalToken_NoMasterKey_CreateAnswers409NamingTheVariable()
    {
        var issue = await Issuer(_harness.Store(null)).IssueAsync(Owner(), new PersonalTokenRequest("ci", "read", 7), CancellationToken.None);

        issue.Status.Should().Be(409);
        issue.Error.Should().Contain("AGENTSMITH_SECRET_MASTER_KEY");
        issue.Token.Should().BeNull();
    }

    [Fact]
    public async Task IssueAsync_NoAuthority_Answers409SayingNothingSignsIn()
    {
        var store = _harness.Store(PersonalTokenStoreHarness.NewKey());
        var issuer = new PersonalTokenIssuer(store, Source(), new OwnPersonalTokens(new TokenAuthorityConfig(), store, TimeProvider.System), TimeProvider.System);

        var issue = await issuer.IssueAsync(Owner(), new PersonalTokenRequest("ci", "read", 7), CancellationToken.None);

        issue.Status.Should().Be(409);
        issue.Error.Should().Contain("no token authority");
    }

    [Fact]
    public async Task IssueAsync_ASignedInPerson_GetsTheSecretOnceAndTheRowSnapshotsTheirRoles()
    {
        var store = _harness.Store(PersonalTokenStoreHarness.NewKey());

        var issue = await Issuer(store).IssueAsync(Owner(), new PersonalTokenRequest(" ci ", "act", 30), CancellationToken.None);

        issue.Status.Should().Be(201);
        PersonalTokenText.Parse(issue.Token!)!.Id.Should().Be(issue.Record!.Id);
        var row = await store.FindAsync(issue.Record.Id, CancellationToken.None);
        row!.RoleValues.Should().Equal(BuiltInRoles.Operator);
        row.Label.Should().Be("ci");
        row.Expires.Should().BeCloseTo(DateTimeOffset.UtcNow.AddDays(30), TimeSpan.FromMinutes(1));
    }

    [Theory]
    [InlineData("", "read", 7, "label")]
    [InlineData("ci", "root", 7, "scope")]
    [InlineData("ci", "read", 0, "personal_token_max_days")]
    [InlineData("ci\nadmin", "read", 7, "control characters")]
    public async Task IssueAsync_AnInvalidRequest_Answers400(string label, string scope, int days, string named)
    {
        var issue = await Issuer(_harness.Store(PersonalTokenStoreHarness.NewKey()))
            .IssueAsync(Owner(), new PersonalTokenRequest(label, scope, days), CancellationToken.None);

        issue.Status.Should().Be(400);
        issue.Error.Should().Contain(named);
    }

    [Fact]
    public async Task ProbeAsync_TokensUnderThePreviousKey_AreSaidAsAnAdvisory()
    {
        var old = PersonalTokenStoreHarness.NewKey();
        await _harness.Store(old).AddAsync(PersonalTokenStoreHarness.Record("aaaaaaaaaaaaaaaa"), "s", CancellationToken.None);

        var rotated = await new PersonalTokenKeyProbe(_harness.Store(PersonalTokenStoreHarness.NewKey(), old), TimeProvider.System).ProbeAsync(CancellationToken.None);
        var retired = await new PersonalTokenKeyProbe(_harness.Store(PersonalTokenStoreHarness.NewKey()), TimeProvider.System).ProbeAsync(CancellationToken.None);

        rotated.Should().ContainSingle().Which.Reason.Should().Contain("previous master key").And.Contain("_PREVIOUS");
        retired.Should().ContainSingle().Which.Reason.Should().Contain("retired master key");
    }

    private static PersonalTokenIssuer Issuer(AgentSmith.Contracts.Services.IPersonalTokenStore store) =>
        new(store, Source(), new OwnPersonalTokens(Auth, store, TimeProvider.System), TimeProvider.System);

    private static RoleMappingSource Source() => new(new StoredMappingStub(null), Auth);

    private static System.Security.Claims.ClaimsPrincipal Owner() =>
        ResolverUnderTest.Caller(Auth, ("sub", "owner"), ("roles", BuiltInRoles.Operator));

    public void Dispose() => _harness.Dispose();
}
