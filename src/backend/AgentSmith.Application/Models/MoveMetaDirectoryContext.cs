using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.Models;

/// <summary>
/// 2026-11-30-de1eb: context for the MoveMetaDirectory step of init. The handler reads the run's repositories and
/// their sandboxes and moves each one's retired methodology directory to the current one.
/// </summary>
public sealed record MoveMetaDirectoryContext(PipelineContext Pipeline) : ICommandContext;
