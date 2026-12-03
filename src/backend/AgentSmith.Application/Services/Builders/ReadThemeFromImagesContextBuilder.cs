using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Builders;

/// <summary>2026-12-03-2ab4d: builder for the ReadThemeFromImages step — the installation project's agent, which
/// InstallationProject sets to the admin agent for a theme-read run.</summary>
public sealed class ReadThemeFromImagesContextBuilder : IContextBuilder
{
    public ICommandContext Build(PipelineCommand command, ResolvedProject project, PipelineContext pipeline) =>
        new ReadThemeFromImagesContext(pipeline, project.Agent);
}
