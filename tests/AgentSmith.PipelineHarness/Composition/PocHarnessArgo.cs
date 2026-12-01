using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using YamlDotNet.RepresentationModel;

namespace AgentSmith.PipelineHarness.Composition;

/// <summary>
/// 2026-11-23-c81ec: the target's Argo CD and cluster, faked for a composition run the way auto-sync behaves — an
/// Application poc-&lt;name&gt; exists while deploy/&lt;name&gt;.yaml (2026-12-01-f674: one file per PoC) on main holds a
/// Deployment, is Synced and Healthy, and its live Deployment is exactly what that document declares (image, checksum
/// annotation, replicas), all of it ready. So whichever PoC's commit moved the branch last, each follow reads its own file.
/// </summary>
internal sealed class PocHarnessArgo(Func<string[], Task<string>> origin) : IArgoCdClientFactory, IArgoCdClient
{
    internal int Reads { get; private set; }

    public IArgoCdClient Create(PocArgoConfig argo) => this;

    public IArgoCdClient Create(PocArgoConfig argo, string token) => this;

    public Task<ArgoProbe> ProbeAsync(CancellationToken cancellationToken) => Task.FromResult(new ArgoProbe(true, "harness"));

    public async Task<ArgoApplicationState?> GetApplicationAsync(string name, CancellationToken cancellationToken)
    {
        Reads++;
        return await DeploymentAsync(name) is null ? null : new ArgoApplicationState("Synced", "Healthy", null, "Succeeded", null);
    }

    public Task<ArgoApplicationState?> RefreshAsync(string name, CancellationToken cancellationToken) => GetApplicationAsync(name, cancellationToken);

    public async Task<IReadOnlyList<ArgoLiveDeployment>> GetLiveDeploymentsAsync(string application, CancellationToken cancellationToken)
    {
        if (await DeploymentAsync(application) is not { } root) return [];
        var spec = (YamlMappingNode)root["spec"];
        var template = (YamlMappingNode)spec["template"];
        var annotations = (YamlMappingNode)((YamlMappingNode)template["metadata"])["annotations"];
        var container = ((YamlSequenceNode)((YamlMappingNode)template["spec"])["containers"]).Cast<YamlMappingNode>()
            .First(c => ((YamlScalarNode)c["name"]).Value == "app");
        var replicas = int.Parse(((YamlScalarNode)spec["replicas"]).Value!, System.Globalization.CultureInfo.InvariantCulture);
        return [new ArgoLiveDeployment("app", [((YamlScalarNode)container["image"]).Value!],
            ((YamlScalarNode)annotations["agent-smith.io/variables-checksum"]).Value, replicas, 1, 1, replicas, replicas)];
    }

    private async Task<YamlMappingNode?> DeploymentAsync(string application)
    {
        var text = await origin(["show", $"main:deploy/{application["poc-".Length..]}.yaml"]);
        if (!text.Contains("kind: Deployment", StringComparison.Ordinal)) return null;
        var stream = new YamlStream();
        stream.Load(new StringReader(text));
        return stream.Documents.Select(d => d.RootNode).OfType<YamlMappingNode>()
            .FirstOrDefault(d => d.Children.TryGetValue(new YamlScalarNode("kind"), out var kind) && kind is YamlScalarNode { Value: "Deployment" });
    }
}
