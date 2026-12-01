using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Contracts.Models.ConfigStudio;

/// <summary>2026-12-01-ebf3c: the Check template of a PoC target as the form holds it — unsaved, so a changed template
/// folder or gateway is checked before it is saved.</summary>
public sealed record PocTemplateCheckRequest(PocTargetConfig Target);
