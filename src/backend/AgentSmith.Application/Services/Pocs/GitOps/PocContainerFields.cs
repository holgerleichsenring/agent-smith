using AgentSmith.Contracts.Pocs;
using YamlDotNet.RepresentationModel;
using static AgentSmith.Application.Services.Pocs.GitOps.PocYamlTree;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-11-23-c81eb: sets container 'app' — the image by digest; readiness by httpGet on the PoC's path or tcpSocket on
/// the port; envFrom poc-config and, only when the PoC has a secret variable, poc-secrets (never optional, so a pod
/// never starts without its secrets). 2026-12-01-ebf3c: proxy variables are the template's own (network is retired).
/// </summary>
public sealed class PocContainerFields
{
    public string? Apply(YamlMappingNode container, PocRenderInput input)
    {
        ArgumentNullException.ThrowIfNull(container);
        ArgumentNullException.ThrowIfNull(input);
        Set(container, "image", PocYamlText.Text(input.Image));
        Set(container, "readinessProbe", Probe(input));
        var from = new YamlSequenceNode(Ref("configMapRef", PocSecretNames.Config));
        if (input.Seal.HasSecrets) from.Add(Ref("secretRef", PocSecretNames.Secrets));
        Set(container, "envFrom", from);
        return null;
    }

    private static YamlMappingNode Probe(PocRenderInput input) => input.Desired.ReadinessPath is { Length: > 0 } path
        ? new YamlMappingNode { { "httpGet", new YamlMappingNode { { "path", PocYamlText.Text(path) }, { "port", PocYamlText.Number(input.Port) } } } }
        : new YamlMappingNode { { "tcpSocket", new YamlMappingNode { { "port", PocYamlText.Number(input.Port) } } } };

    private static YamlMappingNode Ref(string kind, string name) =>
        new() { { kind, new YamlMappingNode { { "name", PocYamlText.Text(name) } } } };
}
