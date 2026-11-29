namespace AgentSmith.Server.Mcp;

/// <summary>2026-11-29-c7c2b: one argument of a tool's input schema, as a client is offered it.</summary>
internal sealed record McpParameter(string Name, McpParameterType Type, string Description, int? Default = null);
