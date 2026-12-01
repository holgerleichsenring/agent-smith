using AgentSmith.Server.Services.Pocs.Variables;

namespace AgentSmith.Server.Services.Pocs.Import;

/// <summary>2026-11-23-933db: what Start posts — new (with a name) or replace (with the PoC), the target, and whether
/// the person confirmed the different-app question. 2026-11-23-933dg: and the PoC's variables, written by a
/// poc-variables run before poc-deploy is queued. 2026-12-01-b518d: a new PoC is named by a title and reached at an
/// address; its technical key is minted from its id and title.</summary>
internal sealed record PocImportRequest(
    string? Choice, string? Target, string? Title, string? Address, long? PocId, bool Confirmed,
    IReadOnlyList<PocVariableInput>? Variables = null);
