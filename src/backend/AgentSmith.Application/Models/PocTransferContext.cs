using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Models;

/// <summary>2026-12-01-bfd2a: context for the PocTransfer step — the PoC's poc- project and the run's pipeline, which
/// holds the route's order (ContextKeys.PocTransferOrder) and slot (ContextKeys.PocTransferReport).</summary>
public sealed record PocTransferContext(PipelineContext Pipeline, ResolvedProject Project) : ICommandContext;
