namespace AgentSmith.Contracts.Models;

/// <summary>2026-11-30-9f35a: one name of a project secret write — set to <paramref name="Value"/> (in a redacting holder),
/// or deleted when it carries none. Says only the name and the operation.</summary>
public sealed record ProjectSecretEntry(string Name, SecretInput? Value)
{
    public bool IsDelete => Value is null;

    public override string ToString() => $"{Name} ({(IsDelete ? SecretWriteRequest.Delete : SecretWriteRequest.Set)})";
}
