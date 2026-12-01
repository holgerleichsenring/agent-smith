using System.Text.Json;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-11-23-c81eb: the default app template a target's install writes, embedded from Resources/PocAppTemplate.
/// 2026-12-01-ebf3c: one Gateway API starter — namespace, deployment, service and an HTTPRoute whose parentRefs are the
/// target's gateway (every value a JSON-quoted string, so it reads as written); requests and limits are fixed in the file.
/// The render-time placeholders stay in the files; once written, the files are the operator's. 2026-12-01-f674: the four
/// documents are one file, poc.yaml, the way a PoC's deployment is one file.
/// </summary>
public sealed class PocAppTemplateDefaults(PocYamlFill fill)
{
    public static readonly IReadOnlyList<string> Names = ["poc.yaml"];

    private const string Prefix = "AgentSmith.Application.Resources.PocAppTemplate.";

    public IReadOnlyList<PocTemplateFile> Render(PocTargetConfig target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var scalars = new Dictionary<string, string>
        {
            ["MARKER"] = $"agent-smith: poc app template of target {target.Name}, written once by poc-target-install; yours to edit",
            ["GATEWAY_NAME"] = Json(target.Gateway.Name?.Trim() ?? string.Empty),
            ["GATEWAY_NAMESPACE"] = Json(target.Gateway.Namespace?.Trim() ?? string.Empty),
        };
        return Names.Select(name => new PocTemplateFile(name, fill.Fill(Text(name), scalars, new Dictionary<string, string>()))).ToList();
    }

    private static string Json(string value) => JsonSerializer.Serialize(value);

    private static string Text(string name)
    {
        using var stream = typeof(PocAppTemplateDefaults).Assembly.GetManifestResourceStream(Prefix + name)
            ?? throw new InvalidOperationException($"The app template file '{name}' is not embedded");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Replace("\r\n", "\n", StringComparison.Ordinal);
    }
}
