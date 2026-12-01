namespace AgentSmith.Server.Services.Pocs.Transfer;

/// <summary>2026-12-01-bfd2a: a transfer that ran — its run, the conversation it started (session and dialog id, for
/// /spec-dialog?open=&amp;on=), where the code went, and what did not work out after the copy (the files not attached).</summary>
internal sealed record PocTransferAnswer(
    long PocId, string RunId, string SessionId, string DialogId, string Project, string Repo, string Branch, string Folder,
    IReadOnlyList<string> Notes);
