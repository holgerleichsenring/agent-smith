using System.Text.Json;
using AgentSmith.Contracts.Models;

namespace AgentSmith.Server.Services.ProjectSecrets;

/// <summary>2026-11-30-9f35b: one reference as the route shows it — field, name, source (project, installation,
/// unreadable, missing) and whether a project value overrides an installation one.</summary>
internal sealed record ProjectSecretReferenceView(string Field, string Name, string Source, bool Shadows)
{
    public static ProjectSecretReferenceView Of(ProjectSecretReference reference) => new(
        reference.Field, reference.Name, JsonNamingPolicy.CamelCase.ConvertName(reference.Source.ToString()), reference.Shadows);
}
