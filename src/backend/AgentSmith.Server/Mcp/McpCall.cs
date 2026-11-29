using System.Text.Json;

namespace AgentSmith.Server.Mcp;

/// <summary>2026-11-29-c7c2b: a tool call resolved to the binding it reaches and the arguments it passes.</summary>
internal sealed record McpCall(McpBinding Binding, IReadOnlyDictionary<string, JsonElement> Arguments);
