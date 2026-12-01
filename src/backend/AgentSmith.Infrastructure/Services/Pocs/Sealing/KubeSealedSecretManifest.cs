using System.Text;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Infrastructure.Services.Pocs.Sealing;

/// <summary>
/// 2026-11-23-933dg: a bitnami.com/v1alpha1 SealedSecret for one PoC secret — each entry under spec.encryptedData in key
/// order, and the template naming the Secret the controller writes with its type (Opaque). 2026-12-01-6f93: strict scope
/// carries no scope annotation (as before); namespace-wide and cluster-wide carry
/// sealedsecrets.bitnami.com/&lt;scope&gt;: "true" on metadata and on spec.template.metadata, where the controller reads
/// it — as kubeseal writes them.
/// </summary>
public sealed class KubeSealedSecretManifest
{
    public const string AnnotationPrefix = "sealedsecrets.bitnami.com/";

    public string Render(string ns, string name, string type, string scope, IEnumerable<KeyValuePair<string, string>> encrypted)
    {
        ArgumentNullException.ThrowIfNull(encrypted);
        var yaml = new StringBuilder()
            .Append("# agent-smith: sealed for ").Append(ns).Append('/').Append(name).Append('\n')
            .Append("apiVersion: bitnami.com/v1alpha1\nkind: SealedSecret\nmetadata:\n").Append(Annotations(scope, "  "))
            .Append("  name: ").Append(name).Append("\n  namespace: ").Append(ns).Append('\n')
            .Append("spec:\n  encryptedData:\n");
        foreach (var (key, value) in encrypted.OrderBy(e => e.Key, StringComparer.Ordinal))
            yaml.Append("    \"").Append(key).Append("\": ").Append(value).Append('\n');
        return yaml.Append("  template:\n    metadata:\n").Append(Annotations(scope, "      ")).Append("      name: ").Append(name)
            .Append("\n      namespace: ").Append(ns).Append("\n    type: ").Append(Quoted(type)).Append('\n').ToString();
    }

    // The value is the string "true", quoted: Kubernetes refuses an annotation that reads as a boolean.
    private static string Annotations(string scope, string indent) => scope == PocSecretScopes.Strict
        ? string.Empty
        : $"{indent}annotations:\n{indent}  {AnnotationPrefix}{scope}: \"true\"\n";

    // A type with a slash is quoted, so no YAML reader takes it for anything but a string.
    private static string Quoted(string type) => type == PocSecretTypes.Opaque ? type : $"\"{type}\"";
}
