using AgentSmith.Contracts.Pocs;
using YamlDotNet.RepresentationModel;
using static AgentSmith.Application.Services.Pocs.GitOps.PocYamlTree;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-11-23-c81eb: sets container 'app' — the image by digest; readiness by httpGet on the PoC's path or tcpSocket on
/// the port; envFrom poc-config and, only when the PoC has a secret variable, poc-secrets (never optional, so a pod
/// never starts without its secrets). 2026-12-01-ebf3c: proxy variables are the template's own (network is retired).
/// 2026-12-01-6f93: a ref is left out when the template placed that half ({variables}: poc-config, {sealed_variables}:
/// poc-secrets), because codeably writes no such object then; the template's other envFrom items are kept after
/// codeably's refs, and its own refs to poc-config or poc-secrets are dropped.
/// </summary>
public sealed class PocContainerFields
{
    public string? Apply(YamlMappingNode container, PocRenderInput input, PocPlacements placements)
    {
        ArgumentNullException.ThrowIfNull(container);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(placements);
        Set(container, "image", PocYamlText.Text(input.Image));
        Set(container, "readinessProbe", Probe(input));
        var from = new YamlSequenceNode();
        if (!placements.Variables) from.Add(Ref("configMapRef", PocSecretNames.Config));
        if (input.Seal.HasSecrets && !placements.HasSealed) from.Add(Ref("secretRef", PocSecretNames.Secrets));
        foreach (var item in Items(container, "envFrom").Where(i => !Ours(i))) from.Add(item);
        Set(container, "envFrom", from);
        return null;
    }

    // A template ref to poc-config or poc-secrets is codeably's to set or to leave out.
    private static bool Ours(YamlMappingNode item) =>
        (MapOf(item, "configMapRef") is { } config && Text(config, "name") == PocSecretNames.Config)
        || (MapOf(item, "secretRef") is { } secret && Text(secret, "name") == PocSecretNames.Secrets);

    private static YamlMappingNode Probe(PocRenderInput input) => input.Desired.ReadinessPath is { Length: > 0 } path
        ? new YamlMappingNode { { "httpGet", new YamlMappingNode { { "path", PocYamlText.Text(path) }, { "port", PocYamlText.Number(input.Port) } } } }
        : new YamlMappingNode { { "tcpSocket", new YamlMappingNode { { "port", PocYamlText.Number(input.Port) } } } };

    private static YamlMappingNode Ref(string kind, string name) =>
        new() { { kind, new YamlMappingNode { { "name", PocYamlText.Text(name) } } } };
}
