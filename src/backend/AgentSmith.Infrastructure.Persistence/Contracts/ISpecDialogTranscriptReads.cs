using AgentSmith.Infrastructure.Persistence.Models;

namespace AgentSmith.Infrastructure.Persistence.Contracts;

/// <summary>2026-11-29-c7c2d: the audit of admin transcript reads — recorded before a read is answered, listed oldest first.</summary>
public interface ISpecDialogTranscriptReads
{
    /// <summary>Records and saves one read; a failure throws, so the read it records is refused.</summary>
    Task RecordAsync(string sessionId, TranscriptRead read, CancellationToken cancellationToken);

    Task<IReadOnlyList<TranscriptRead>> ForSessionAsync(string sessionId, CancellationToken cancellationToken);
}
