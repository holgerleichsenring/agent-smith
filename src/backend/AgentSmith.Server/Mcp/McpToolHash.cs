using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ModelContextProtocol;

namespace AgentSmith.Server.Mcp;

/// <summary>
/// 2026-11-29-c7c2g: a tool's published hash — sha256 over the tool as tools/list offers it (name, description, input
/// schema with its selector enum, annotations) and every binding in enum order (value, method, route with its fixed
/// values, argument bindings). tools/list carries it in the tool's _meta and the manifest lists it, so a client can
/// compare what it was offered against the release's pin file.
/// </summary>
internal sealed class McpToolHash(McpToolSchema schema, McpBindingText bindings)
{
    /// <summary>The _meta key the hash travels under.</summary>
    internal const string MetaKey = "ai.codeably/sha256";

    public string Of(McpTool tool)
    {
        var text = new StringBuilder(JsonSerializer.Serialize(schema.Describe(tool), McpJsonUtilities.DefaultOptions));
        foreach (var binding in tool.Bindings)
            text.Append('\n').Append(binding.Value ?? "-").Append('\t').Append(binding.Method).Append('\t')
                .Append(bindings.Route(binding)).Append('\t').Append(bindings.Arguments(binding));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }
}
