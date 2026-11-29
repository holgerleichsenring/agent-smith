using System.Security.Cryptography;
using System.Text;
using AgentSmith.Contracts.Models.Access;

namespace AgentSmith.Infrastructure.Persistence.Services.Secrets;

/// <summary>
/// 2026-11-29-6a82: a personal token's secret as stored — HMAC-SHA256 under a key HKDF-derived from a master key
/// ('as-pat/v1'), the pattern of the PoC seal fingerprint. Keyed, so a copied table reveals nothing without the master
/// key; a 256-bit random secret needs no slow hash. A stored hash is compared in constant time.
/// </summary>
public sealed class PersonalTokenHasher(MasterKeyRing keys)
{
    private const string Info = "as-pat/v1";
    private const int KeyBytes = 32; // not a limit: HMAC-SHA256 key size

    /// <summary>The id of the key a new token is hashed under, or null without a master key.</summary>
    public string? CurrentKeyId => keys.Current?.Id;

    /// <summary>Whether this key id is the previous one of the ring.</summary>
    public bool IsPrevious(string keyId) => keys.Previous?.Id == keyId;

    /// <summary>Whether the ring holds the key this id names.</summary>
    public bool Holds(string keyId) => keys.Find(keyId) is not null;

    /// <summary>The secret's hash under the current master key.</summary>
    public byte[] Hash(string secret)
    {
        var master = keys.Current ?? throw new InvalidOperationException("No master key is configured: no token hash.");
        return Mac(master.Key, secret);
    }

    /// <summary>Whether the secret matches a hash made under the key this id names.</summary>
    public PersonalTokenVerdict Verify(string secret, string keyId, byte[] stored)
    {
        if (keys.Find(keyId) is not { } master) return PersonalTokenVerdict.RetiredKey;
        var computed = Mac(master.Key, secret);
        try
        {
            return CryptographicOperations.FixedTimeEquals(computed, stored)
                ? PersonalTokenVerdict.Verified
                : PersonalTokenVerdict.WrongSecret;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(computed);
        }
    }

    private static byte[] Mac(byte[] masterKey, string secret)
    {
        var key = HKDF.DeriveKey(HashAlgorithmName.SHA256, masterKey, KeyBytes, info: Encoding.UTF8.GetBytes(Info));
        var data = Encoding.UTF8.GetBytes(secret);
        try
        {
            return HMACSHA256.HashData(key, data);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
            CryptographicOperations.ZeroMemory(data);
        }
    }
}
