using AgentSmith.Contracts.Models.Access;
using AgentSmith.Contracts.Models.ConfigStudio;
using FluentAssertions;

namespace AgentSmith.Tests.Server.Access;

/// <summary>2026-11-29-6a82: removing a person revokes their personal tokens with their grants.</summary>
public sealed class PersonRemoverTokenTests
{
    [Fact]
    public async Task PersonRemover_RevokesThePersonsTokens()
    {
        using var h = new AccessTestHarness();
        await h.Tokens.AddAsync(Token("aaaaaaaaaaaaaaaa", "ada"), "secret", default);
        await h.Tokens.AddAsync(Token("bbbbbbbbbbbbbbbb", "grace"), "secret", default);

        var removed = await h.Remover.RemoveAsync("ada", new ChangeAttribution("tester"), default);

        removed.Should().BeTrue("a person whose only trace is a token is still somebody to remove");
        (await h.Tokens.FindAsync("aaaaaaaaaaaaaaaa", default))!.RevokedBy.Should().Be("tester");
        (await h.Tokens.FindAsync("bbbbbbbbbbbbbbbb", default))!.RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task PersonalTokenMaxDays_SavedFromTheStudio_SurvivesAPersonsRemoval()
    {
        using var h = new AccessTestHarness();
        var sent = System.Text.Json.JsonDocument.Parse("""
            { "roleClaim": "roles", "groupClaim": "groups", "groupRoles": {}, "roles": {},
              "personGrants": [ { "claim": "sub", "value": "ada", "roles": ["operator"] } ], "projectBindings": [],
              "observationRetentionDays": 90, "personalTokenMaxDays": 30 }
            """).RootElement;
        await h.Writer.SaveAsync(sent, new ChangeAttribution("tester"), default);

        await h.Remover.RemoveAsync("ada", new ChangeAttribution("tester"), default);

        h.Mapping.Current().Mapping.PersonGrants.Should().BeEmpty();
        h.Mapping.Current().Mapping.PersonalTokenMaxDays.Should().Be(30, "the removal's copy names every field");
    }

    private static PersonalTokenRecord Token(string id, string owner) => new(
        id, owner, owner, "agent", "read", [], [], [], DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1),
        null, null, null, string.Empty);
}
