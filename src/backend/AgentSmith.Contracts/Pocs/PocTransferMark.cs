using System.Text.Json;

namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-12-01-bfd2a: where a transfer put a PoC — the project, its repo, the branch and folder the code was copied to,
/// the commit and revision it came from — and the conversation it started (session and dialog id, owned by
/// <see cref="Owner"/>, the admin's principal, shown as <see cref="OwnerName"/>). Kept on the 'transferred' audit entry.
/// </summary>
public sealed record PocTransferMark(
    string Project, string Repo, string Branch, string Folder, string CommitSha, int Revision, string SessionId, string DialogId,
    string Owner, string? OwnerName = null)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    public static PocTransferMark? FromJson(string? json) =>
        string.IsNullOrWhiteSpace(json) ? null : JsonSerializer.Deserialize<PocTransferMark>(json, Json);
}
