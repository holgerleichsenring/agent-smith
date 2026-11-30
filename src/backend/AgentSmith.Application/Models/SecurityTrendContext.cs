using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.Models;

/// <summary>
/// Context for analyzing security scan trends by comparing current findings
/// with previously committed snapshots in .codeably/security/.
/// </summary>
public sealed record SecurityTrendContext(
    PipelineContext Pipeline) : ICommandContext;
