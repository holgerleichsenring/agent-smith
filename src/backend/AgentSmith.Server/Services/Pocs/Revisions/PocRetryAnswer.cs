namespace AgentSmith.Server.Services.Pocs.Revisions;

/// <summary>2026-12-01-7adeb: the poc-deploy run a retry queued for the same revision.</summary>
internal sealed record PocRetryAnswer(long PocId, int Revision, string RunId);
