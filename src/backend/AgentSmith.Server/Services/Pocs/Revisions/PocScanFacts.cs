namespace AgentSmith.Server.Services.Pocs.Revisions;

/// <summary>2026-12-02-765fe: a revision's code scan and image scan, told apart.</summary>
internal sealed record PocScanFacts(PocScanFact Code, PocScanFact Image);
