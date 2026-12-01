using YamlDotNet.RepresentationModel;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>2026-11-30-c7d6: one render of a PoC — whether the variables checksum reached it (by the Deployment 'app'
/// setter or a {variables_checksum} placeholder), so the follow knows whether a variable change restarts the pods.
/// 2026-12-01-f674: the filled template's documents (template files in path order, each document kept) and then the
/// ConfigMap poc-config — what <see cref="PocDeployFile"/> composes into the PoC's one file. 2026-12-01-6f93: and how the
/// template takes the variables (<see cref="PocPlacements"/>); with {variables} placed there is no ConfigMap poc-config.</summary>
public sealed record PocRendered(IReadOnlyList<YamlMappingNode> Documents, bool ChecksumPlaced, PocPlacements Placements);
