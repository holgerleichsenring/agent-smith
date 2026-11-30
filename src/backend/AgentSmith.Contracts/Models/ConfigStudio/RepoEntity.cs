namespace AgentSmith.Contracts.Models.ConfigStudio;

/// <summary>
/// Editable studio view of one repo catalog entry. <see cref="Name"/> is the
/// repo locator (URL or path); <see cref="Branch"/> its default branch.
/// 2026-11-30-a950: <see cref="AuthSecret"/> is the secret the stored entry authenticates with, read so a secret card
/// can name the repository that uses it; the studio does not write it (a save keeps the stored value).
/// </summary>
public sealed record RepoEntity(
    string Id,
    string Name,
    string? Branch,
    string? AuthSecret = null)
{
    public RepoEntity() : this(string.Empty, string.Empty, null) { }
}
