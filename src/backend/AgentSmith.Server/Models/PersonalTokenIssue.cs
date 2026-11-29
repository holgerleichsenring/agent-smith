namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-11-29-6a82: the answer to a create — the token, shown this once, and its row; or the status and the sentence
/// saying why none was issued.
/// </summary>
public sealed record PersonalTokenIssue(string? Token, PersonalTokenView? Record, int Status, string? Error)
{
    public static PersonalTokenIssue Refused(int status, string error) => new(null, null, status, error);

    /// <summary>Never the token: a record's generated text would print it.</summary>
    public override string ToString() => $"{nameof(PersonalTokenIssue)} {{ Status = {Status}, Id = {Record?.Id} }}";
}
