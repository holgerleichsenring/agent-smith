using System.Globalization;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>2026-11-23-c81eb: the app template's placeholders — {app} the PoC's name, {namespace} its namespace,
/// {host} the target's domain_pattern with the name, {port} the port of the revision the desired state names.
/// 2026-11-30-c7d6: {image} the image by digest (933de's ImageReference), {replicas} the desired replica count and
/// {variables_checksum} the seal's checksum. Replaced as text before the file is parsed, so an unquoted {replicas}
/// reads as an integer; the default template quotes each string. 2026-12-01-6f93: {variables} and {sealed_variables}
/// become sentinels here, which <see cref="PocVariablePlacer"/> turns into the PoC's variables as flow mappings once
/// the file is parsed — only a parsed node tells a whole value from a string fragment. 2026-12-02-ceb4: {app} is the
/// key '&lt;id&gt;-&lt;slug&gt;' and may start with a digit — fit for labels, file names and images, not for a name that must be
/// a DNS-1035 label (a Service, a Helm release a chart names its Service after); those take {namespace} (poc-&lt;key&gt;).</summary>
public static class PocPlaceholders
{
    public const string Checksum = "{variables_checksum}";
    public const string Variables = "{variables}";
    public const string SealedVariables = "{sealed_variables}";
    public const string VariablesSentinel = "__codeably_variables__";
    public const string SealedSentinel = "__codeably_sealed_variables__";

    public static string Fill(string text, PocRenderInput input)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(input);
        return text.Replace("{app}", input.Name, StringComparison.Ordinal)
            .Replace("{namespace}", input.Namespace, StringComparison.Ordinal)
            .Replace("{host}", input.Host, StringComparison.Ordinal)
            .Replace("{port}", input.Port.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{image}", input.Image, StringComparison.Ordinal)
            .Replace("{replicas}", input.Desired.Replicas.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace(Checksum, input.Seal.VariablesChecksum, StringComparison.Ordinal)
            .Replace(SealedVariables, SealedSentinel, StringComparison.Ordinal)
            .Replace(Variables, VariablesSentinel, StringComparison.Ordinal);
    }
}
