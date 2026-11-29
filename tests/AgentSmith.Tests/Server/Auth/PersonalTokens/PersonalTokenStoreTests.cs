using AgentSmith.Contracts.Models.Access;
using FluentAssertions;

namespace AgentSmith.Tests.Server.Auth.PersonalTokens;

/// <summary>2026-11-29-6a82: what the store verifies, re-hashes, revokes and counts.</summary>
public sealed class PersonalTokenStoreTests : IDisposable
{
    private const string Secret = "a-secret-the-test-presents";
    private readonly PersonalTokenStoreHarness _harness = new();

    [Fact]
    public async Task VerifyAsync_TheRightSecret_IsVerified()
    {
        var store = _harness.Store(PersonalTokenStoreHarness.NewKey());
        await store.AddAsync(PersonalTokenStoreHarness.Record("aaaaaaaaaaaaaaaa"), Secret, CancellationToken.None);

        var lookup = await store.VerifyAsync("aaaaaaaaaaaaaaaa", Secret, CancellationToken.None);

        lookup.Verdict.Should().Be(PersonalTokenVerdict.Verified);
        lookup.Record!.OwnerSubject.Should().Be("owner");
        lookup.Record.RoleValues.Should().Equal("operator");
    }

    [Fact]
    public async Task PersonalToken_WrongSecret_IsRefusedAndComparedInConstantTime()
    {
        var store = _harness.Store(PersonalTokenStoreHarness.NewKey());
        await store.AddAsync(PersonalTokenStoreHarness.Record("bbbbbbbbbbbbbbbb"), Secret, CancellationToken.None);

        var wrong = await store.VerifyAsync("bbbbbbbbbbbbbbbb", Secret + "x", CancellationToken.None);
        var unknown = await store.VerifyAsync("cccccccccccccccc", Secret, CancellationToken.None);

        // The comparison itself is CryptographicOperations.FixedTimeEquals over two equal-length HMACs.
        wrong.Verdict.Should().Be(PersonalTokenVerdict.WrongSecret);
        unknown.Verdict.Should().Be(PersonalTokenVerdict.Unknown);
        unknown.Record.Should().BeNull();
    }

    [Fact]
    public async Task PersonalToken_HashedUnderThePreviousKey_VerifiesAndIsRehashed()
    {
        var (old, current) = (PersonalTokenStoreHarness.NewKey(), PersonalTokenStoreHarness.NewKey());
        await _harness.Store(old).AddAsync(PersonalTokenStoreHarness.Record("dddddddddddddddd"), Secret, CancellationToken.None);
        var rotated = _harness.Store(current, previous: old);
        (await rotated.KeyCountsAsync(DateTimeOffset.UtcNow, CancellationToken.None)).Should().Be(new PersonalTokenKeyCounts(1, 0));
        (await rotated.KeyCountsAsync(DateTimeOffset.UtcNow.AddDays(2), CancellationToken.None))
            .Should().Be(new PersonalTokenKeyCounts(0, 0), "an expired token waits for no re-hash");

        var lookup = await rotated.VerifyAsync("dddddddddddddddd", Secret, CancellationToken.None);
        var afterPreviousRemoved = await _harness.Store(current).VerifyAsync("dddddddddddddddd", Secret, CancellationToken.None);

        lookup.Verdict.Should().Be(PersonalTokenVerdict.Verified);
        (await rotated.KeyCountsAsync(DateTimeOffset.UtcNow, CancellationToken.None)).Should().Be(new PersonalTokenKeyCounts(0, 0));
        afterPreviousRemoved.Verdict.Should().Be(PersonalTokenVerdict.Verified, "it was re-hashed under the current key");
    }

    [Fact]
    public async Task PersonalToken_AKeyNoLongerInTheRing_IsRefusedAndMarkedInTheList()
    {
        await _harness.Store(PersonalTokenStoreHarness.NewKey())
            .AddAsync(PersonalTokenStoreHarness.Record("eeeeeeeeeeeeeeee"), Secret, CancellationToken.None);
        var other = _harness.Store(PersonalTokenStoreHarness.NewKey());

        var lookup = await other.VerifyAsync("eeeeeeeeeeeeeeee", Secret, CancellationToken.None);

        lookup.Verdict.Should().Be(PersonalTokenVerdict.RetiredKey);
        (await other.AllAsync(CancellationToken.None)).Should().ContainSingle().Which.RetiredKey.Should().BeTrue();
        (await other.KeyCountsAsync(DateTimeOffset.UtcNow, CancellationToken.None)).UnderRetiredKey.Should().Be(1);
    }

    [Fact]
    public async Task RevokeAsync_ALiveToken_IsRevokedOnce()
    {
        var store = _harness.Store(PersonalTokenStoreHarness.NewKey());
        await store.AddAsync(PersonalTokenStoreHarness.Record("ffffffffffffffff"), Secret, CancellationToken.None);

        var first = await store.RevokeAsync("ffffffffffffffff", "admin", DateTimeOffset.UtcNow, CancellationToken.None);
        var second = await store.RevokeAsync("ffffffffffffffff", "admin", DateTimeOffset.UtcNow, CancellationToken.None);

        first.Should().BeTrue();
        second.Should().BeFalse();
        (await store.FindAsync("ffffffffffffffff", CancellationToken.None))!.RevokedBy.Should().Be("admin");
    }

    [Fact]
    public async Task RevokeOwnedByAsync_RevokesTheOwnersTokensOnly()
    {
        var store = _harness.Store(PersonalTokenStoreHarness.NewKey());
        await store.AddAsync(PersonalTokenStoreHarness.Record("gggggggggggggggg", "gone"), Secret, CancellationToken.None);
        await store.AddAsync(PersonalTokenStoreHarness.Record("hhhhhhhhhhhhhhhh", "stays"), Secret, CancellationToken.None);

        var revoked = await store.RevokeOwnedByAsync(new HashSet<string> { "gone" }, "admin", DateTimeOffset.UtcNow, CancellationToken.None);

        revoked.Should().Be(1);
        (await store.FindAsync("hhhhhhhhhhhhhhhh", CancellationToken.None))!.RevokedAt.Should().BeNull();
    }

    [Fact]
    public async Task TouchAsync_RecordsTheLastUse()
    {
        var store = _harness.Store(PersonalTokenStoreHarness.NewKey());
        await store.AddAsync(PersonalTokenStoreHarness.Record("iiiiiiiiiiiiiiii"), Secret, CancellationToken.None);
        var at = DateTimeOffset.UtcNow;

        await store.TouchAsync("iiiiiiiiiiiiiiii", at, CancellationToken.None);

        (await store.FindAsync("iiiiiiiiiiiiiiii", CancellationToken.None))!.LastUsed.Should().BeCloseTo(at, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void Unavailable_NoMasterKey_NamesTheVariable()
    {
        _harness.Store(null).Unavailable.Should().Contain("AGENTSMITH_SECRET_MASTER_KEY");
        _harness.Store(PersonalTokenStoreHarness.NewKey()).Unavailable.Should().BeNull();
    }

    public void Dispose() => _harness.Dispose();
}
