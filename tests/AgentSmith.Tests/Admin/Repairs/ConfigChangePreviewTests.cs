using AgentSmith.Contracts.Models;
using AgentSmith.Server.Services.Admin.Repairs;
using FluentAssertions;

namespace AgentSmith.Tests.Admin.Repairs;

/// <summary>2026-11-29-c7c2f: which configuration changes touch a secret, and so need secrets.write besides.</summary>
public sealed class ConfigChangePreviewTests
{
    [Theory]
    [InlineData("secrets", true)]
    [InlineData("secret-values", true)]
    [InlineData("agents", false)]
    [InlineData("settings/queue", false)]
    public void TouchesSecrets_IsTrueForASecretEntityOrAStoredValue(string kind, bool touches) =>
        ConfigChangePreview.TouchesSecrets([new ConfigChangeItem("delete", kind, "x", null, null)]).Should().Be(touches);
}
