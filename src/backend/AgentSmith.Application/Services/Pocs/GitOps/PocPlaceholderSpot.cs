using YamlDotNet.RepresentationModel;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>2026-12-01-6f93: one whole value a variables sentinel stands as — its parent (a mapping, under
/// <see cref="Key"/>, or a sequence, at <see cref="Index"/>), the sentinel and the path to it.</summary>
public sealed record PocPlaceholderSpot(YamlNode Parent, YamlNode? Key, int Index, string Sentinel, IReadOnlyList<PocYamlStep> Path);
