using System.Text.RegularExpressions;

namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-12-01-ebf3c: the Gateway API Gateway a PoC target's starter template routes through, from
/// <c>pocs.targets[].gateway</c> — written into the HTTPRoute's parentRefs when Install writes the starter. Optional: a
/// target whose template routes otherwise leaves it empty.
/// </summary>
public sealed partial class PocGatewayConfig
{
    public const string Key = "pocs.targets[].gateway";

    /// <summary>The Gateway's name, a DNS subdomain.</summary>
    public string? Name { get; set; }

    /// <summary>The namespace the Gateway lives in, a DNS label.</summary>
    public string? Namespace { get; set; }

    /// <summary>Both set, as the starter needs them.</summary>
    public bool IsSet => !string.IsNullOrWhiteSpace(Name) && !string.IsNullOrWhiteSpace(Namespace);

    /// <summary>What is wrong with these values, one sentence each naming the key, the value and the reason.</summary>
    public IEnumerable<string> Problems(string target)
    {
        string K(string field) => $"{Key}.{field} of target '{target}'";
        var (name, ns) = (Name?.Trim() ?? string.Empty, Namespace?.Trim() ?? string.Empty);
        if ((name.Length == 0) != (ns.Length == 0))
            yield return $"{K(name.Length == 0 ? "name" : "namespace")} is empty while {K(name.Length == 0 ? "namespace" : "name")} is "
                + "set; give both, because an HTTPRoute's parentRef names the Gateway by both";
        if (name.Length > 0 && !Subdomain().IsMatch(name))
            yield return $"{K("name")} is '{name}'; it must be a DNS subdomain (lower-case labels joined by '.'), because it is "
                + "a Kubernetes object name";
        if (ns.Length > 0 && !Label().IsMatch(ns))
            yield return $"{K("namespace")} is '{ns}'; it must be a DNS label, because it is a Kubernetes namespace";
    }

    [GeneratedRegex(@"^(?=.{1,253}$)[a-z0-9]([-a-z0-9]{0,61}[a-z0-9])?(\.[a-z0-9]([-a-z0-9]{0,61}[a-z0-9])?)*$")]
    private static partial Regex Subdomain();

    [GeneratedRegex("^[a-z0-9]([-a-z0-9]{0,61}[a-z0-9])?$")]
    private static partial Regex Label();
}
