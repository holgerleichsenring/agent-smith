using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-12-02-ceb4: a hint for Check template — the rendered fields that become a Kubernetes Service name, which must be
/// a DNS-1035 label and so start with a letter, while a PoC's key ({app}, '&lt;id&gt;-&lt;slug&gt;') starts with a digit. It
/// reads only these fields: a Service's metadata.name; an Argo CD Application's helm releaseName (spec.source and each
/// spec.sources[] entry) and, in its helm valuesObject or its values string read as YAML, the keys app.name,
/// deployments[].name, nameOverride and fullnameOverride. A values string that does not read as YAML is skipped.
/// </summary>
public static class PocTemplateDnsNames
{
    /// <summary>Each field that starts with a digit, as '&lt;field&gt; is "&lt;value&gt;"'.</summary>
    public static IReadOnlyList<string> DigitLeading(IEnumerable<YamlMappingNode> documents)
    {
        ArgumentNullException.ThrowIfNull(documents);
        return documents.SelectMany(Fields).Where(f => f.Value.Length > 0 && char.IsAsciiDigit(f.Value[0]))
            .Select(f => $"{f.Field} is \"{f.Value}\"").ToList();
    }

    private static IEnumerable<(string Field, string Value)> Fields(YamlMappingNode doc)
    {
        var kind = PocYamlTree.Text(doc, "kind");
        if (kind == "Service" && PocYamlTree.MapOf(doc, "metadata") is { } meta && PocYamlTree.Text(meta, "name") is { } name)
            yield return ("the Service's metadata.name", name);
        if (kind != "Application" || PocYamlTree.MapOf(doc, "spec") is not { } spec) yield break;
        var sources = PocYamlTree.Items(spec, "sources").Prepend(PocYamlTree.MapOf(spec, "source"));
        foreach (var helm in sources.Select(s => s is null ? null : PocYamlTree.MapOf(s, "helm")).OfType<YamlMappingNode>())
        {
            if (PocYamlTree.Text(helm, "releaseName") is { } release) yield return ("helm releaseName", release);
            foreach (var field in Values(helm)) yield return field;
        }
    }

    private static IEnumerable<(string Field, string Value)> Values(YamlMappingNode helm)
    {
        var values = PocYamlTree.MapOf(helm, "valuesObject") ?? Parsed(PocYamlTree.Text(helm, "values"));
        if (values is null) yield break;
        foreach (var key in (string[])["nameOverride", "fullnameOverride"])
            if (PocYamlTree.Text(values, key) is { } value) yield return ($"values {key}", value);
        if (PocYamlTree.MapOf(values, "app") is { } app && PocYamlTree.Text(app, "name") is { } appName)
            yield return ("values app.name", appName);
        foreach (var deployment in PocYamlTree.Items(values, "deployments"))
            if (PocYamlTree.Text(deployment, "name") is { } deploymentName) yield return ("values deployments[].name", deploymentName);
    }

    private static YamlMappingNode? Parsed(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try
        {
            var stream = new YamlStream();
            stream.Load(new StringReader(text));
            return stream.Documents.FirstOrDefault()?.RootNode as YamlMappingNode;
        }
        catch (YamlException)
        {
            return null;
        }
    }
}
