namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-11-29-c7c2d: one admin read of a conversation's transcript — whose conversation (session id), who read it
/// and when. Written before the transcript is answered, so no admin read goes unrecorded; the owner's conversation
/// view lists them.
/// </summary>
public sealed class SpecDialogTranscriptRead : EntityBase
{
    public long Id { get; set; }

    /// <summary>The conversation's session id.</summary>
    public string SessionId { get; set; } = string.Empty;

    /// <summary>The reader's actor — the principal, as a session owner is named (the stable subject).</summary>
    public string Reader { get; set; } = string.Empty;

    /// <summary>The reader's display name when the token carried one, for the owner who reads the list.</summary>
    public string? ReaderName { get; set; }

    public DateTimeOffset ReadAt { get; set; }
}
