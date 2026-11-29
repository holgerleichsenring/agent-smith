using System.Buffers.Text;
using System.Security.Cryptography;

namespace AgentSmith.Server.Security;

/// <summary>
/// 2026-11-29-6a82: a personal access token as presented — <c>codeably_pat_{id}_{secret}</c>. The id is 16 random
/// base32 characters and the row's key, not a secret; the secret is 32 random bytes, base64url. The prefix is what the
/// policy scheme forwards by: a JWT carries dots and no such prefix.
/// <para>
/// <see cref="ToString"/> leaves the secret out, so a token that reaches a log line or a debugger names its id only.
/// </para>
/// </summary>
internal sealed record PersonalTokenText(string Id, string Secret)
{
    internal const string Prefix = "codeably_pat_";
    private const int IdLength = 16; // not a limit: the token format's id width
    private const int SecretBytes = 32; // not a limit: a 256-bit secret
    private const string Base32 = "abcdefghijklmnopqrstuvwxyz234567";

    private static readonly int SecretLength = Base64Url.GetEncodedLength(SecretBytes); // not a limit: the encoded width

    /// <summary>Whether a presented credential claims to be a personal token at all.</summary>
    internal static bool Claims(string token) => token.StartsWith(Prefix, StringComparison.Ordinal);

    /// <summary>A new random token.</summary>
    internal static PersonalTokenText Mint() => new(
        new string(RandomNumberGenerator.GetItems(Base32.AsSpan(), IdLength)),
        Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(SecretBytes)));

    /// <summary>The id and secret of a well-formed token, or null.</summary>
    internal static PersonalTokenText? Parse(string token)
    {
        if (!Claims(token) || token.Length != Prefix.Length + IdLength + 1 + SecretLength) return null;
        var id = token.Substring(Prefix.Length, IdLength);
        var secret = token[(Prefix.Length + IdLength + 1)..];
        return token[Prefix.Length + IdLength] == '_' && id.All(Base32.Contains) && Base64Url.IsValid(secret)
            ? new PersonalTokenText(id, secret)
            : null;
    }

    /// <summary>The whole token, the one time it is shown.</summary>
    internal string Reveal() => $"{Prefix}{Id}_{Secret}";

    public override string ToString() => $"{Prefix}{Id}_…";
}
