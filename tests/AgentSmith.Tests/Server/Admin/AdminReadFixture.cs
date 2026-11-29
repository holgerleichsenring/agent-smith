using AgentSmith.Contracts.Services;
using AgentSmith.Server.Security;
using AgentSmith.Tests.Server.Auth;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AgentSmith.Tests.Server.Admin;

/// <summary>
/// 2026-11-29-c7c2d: the project-scope authority with one more group — holding admin.assistant alone, through a custom
/// role — and one configured credential value the admin reads must never answer.
/// </summary>
public sealed class AdminReadFixture : ProjectScopeAuthorityFixture
{
    public const string AssistantsOnly = "assistants-only";
    public const string SecretValue = "s3cr3t+value/9xyz";
    private const string AssistantRole = "assistant-only";

    public AdminReadFixture()
    {
        var mapping = Stored.Stored!;
        mapping.Roles[AssistantRole] = [Permissions.AdminAssistant];
        mapping.GroupRoles[AssistantsOnly] = [AssistantRole];
    }

    protected override Action<IServiceCollection>? Services => services =>
    {
        base.Services!(services);
        services.RemoveAll<ISecretValues>();
        services.AddSingleton<ISecretValues>(new OneSecret());
    };

    private sealed class OneSecret : ISecretValues
    {
        private readonly IReadOnlyList<string> _all = [SecretValue];

        public string? Resolve(string name) => null;

        public string? Unreadable(string name) => null;

        public IReadOnlyList<string> All() => _all;
    }
}
