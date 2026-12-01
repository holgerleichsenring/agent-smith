namespace AgentSmith.Server.Services.Pocs.Import;

/// <summary>2026-11-23-933db: the one ZIP a PoC upload carried, its file name, and the target field when sent.
/// 2026-12-01-7adea: and the PoC it is the next version of, when the person uploads from that PoC's page (form field 'poc').</summary>
internal sealed record PocUpload(string FileName, byte[] Archive, string? Target, long? PocId = null);
