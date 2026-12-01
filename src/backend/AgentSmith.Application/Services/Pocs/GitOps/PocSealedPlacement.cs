using YamlDotNet.RepresentationModel;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>2026-12-01-6f93: where the filled template placed {sealed_variables} — the (still empty) flow mapping that
/// takes the ciphertexts, and how to find the same place in the PoC's previous file: the document's kind and
/// metadata.name, then the path below it.</summary>
public sealed record PocSealedPlacement(YamlMappingNode Map, string? Kind, string? Name, IReadOnlyList<PocYamlStep> Path);
