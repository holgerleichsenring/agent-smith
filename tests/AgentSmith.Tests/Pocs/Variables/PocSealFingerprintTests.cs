using System.Security.Cryptography;
using System.Text;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Services.Secrets;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Variables;

/// <summary>2026-11-23-933dg: the seal fingerprint is a keyed digest of every input — equal inputs agree, a re-wrap
/// (another key id, the same key) leaves it, another master key or a changed secret value changes it, and it is not SHA-256. 2026-12-01-3515a: no registry
/// inputs.</summary>
public sealed class PocSealFingerprintTests
{
    private static readonly string Key = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    [Fact]
    public void Of_EqualInputs_EqualOutput_AndAReWrapLeavesIt()
    {
        var first = Fingerprint(Key).Of(Inputs("token-value-1"));

        first.Should().MatchRegex("^hmac-sha256:[0-9a-f]{64}$").And.HaveLength(76);
        Fingerprint(Key).Of(Inputs("token-value-1")).Should().Be(first, "set times and key ids are no inputs, so a re-wrap changes nothing");
    }

    [Fact]
    public void Of_AnotherMasterKeyOrAChangedSecret_ChangesIt()
    {
        var first = Fingerprint(Key).Of(Inputs("token-value-1"));

        Fingerprint(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))).Of(Inputs("token-value-1")).Should().NotBe(first);
        Fingerprint(Key).Of(Inputs("token-value-2")).Should().NotBe(first);
    }

    [Fact]
    public void Of_TheDigest_DiffersFromSha256OfTheInputs()
    {
        var digest = Fingerprint(Key).Of(Inputs("token-value-1"))["hmac-sha256:".Length..];

        digest.Should().NotBe(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("token-value-1"))));
        new PocSealFingerprint(new MasterKeyRing(_ => null)).IsAvailable.Should().BeFalse();
    }

    [Fact]
    public void Of_StrictScope_EqualsTheDigestBeforeScopesExisted()
    {
        var fixedKey = Convert.ToBase64String(Enumerable.Repeat((byte)0x42, 32).ToArray());

        Fingerprint(fixedKey).Of(Inputs("token-value-1")).Should().Be("hmac-sha256:fe2dff305d0f8c4b0d6b042ed798798f9bbc29080e047a03dad422dd20775adc",
            "a strict seal must not change on upgrade, or every PoC re-seals and restarts");
    }

    [Fact]
    public void Of_EachScope_IsItsOwnFingerprint()
    {
        var inputs = Inputs("token-value-1");
        var prints = PocSecretScopes.All.Select(scope => Fingerprint(Key).Of(inputs with { Scope = scope })).ToList();

        prints.Should().OnlyHaveUniqueItems();
    }

    private static PocSealFingerprint Fingerprint(string key) =>
        new(new MasterKeyRing(name => name == MasterKeyRing.Variable ? key : null));

    private static PocSealInputs Inputs(string value) => new("sealed_secrets", "sha256:cert", "poc-todo", PocSecretScopes.Strict,
        new Dictionary<string, SecretInput> { ["OPENAI_API_KEY"] = new(value) });
}
