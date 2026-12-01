using YamlDotNet.RepresentationModel;
using static AgentSmith.Application.Services.Pocs.GitOps.PocYamlTree;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-11-23-c81eb: sets the PoC's host on every rule of the Ingress 'app'. 2026-12-01-ebf3c: the class, the auth
/// annotations and TLS are the template's own (the target's ingress and auth blocks are retired).
/// </summary>
public sealed class PocIngressFields
{
    public string? Apply(YamlMappingNode ingress, PocRenderInput input)
    {
        ArgumentNullException.ThrowIfNull(ingress);
        ArgumentNullException.ThrowIfNull(input);
        var spec = Map(ingress, "spec");
        var rules = Items(spec, "rules").ToList();
        if (rules.Count == 0) return $"the Ingress '{PocManifestNames.App}' has no rule to set the host on (spec.rules)";
        foreach (var rule in rules) Set(rule, "host", PocYamlText.Text(input.Host));
        return null;
    }
}
