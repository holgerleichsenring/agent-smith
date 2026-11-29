namespace AgentSmith.Server.Mcp;

/// <summary>2026-11-29-c7c2b: one argument of a tool's input schema, as a client is offered it. 2026-11-29-c7c2f:
/// <see cref="Schema"/> is the JSON schema of an argument no scalar type describes (an array, a list of records), offered
/// in place of <see cref="Type"/>.</summary>
internal sealed record McpParameter(string Name, McpParameterType Type, string Description, int? Default = null, string? Schema = null);
