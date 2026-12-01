using AgentSmith.Infrastructure.Persistence.Models;

namespace AgentSmith.Server.Services.References;

/// <summary>2026-12-01-bfd2a: what an upload into a conversation came to — the stored set, or the sentence it was refused
/// with — and the answer the upload route gives for it.</summary>
public sealed record ReferenceSetKept(ReferenceSetSummary? Stored, string? Refusal, IResult Answer);
