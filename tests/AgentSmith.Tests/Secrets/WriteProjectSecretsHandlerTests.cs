using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Admin;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Resume;
using AgentSmith.Application.Services.Secrets;
using AgentSmith.Application.Services.TicketActs;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Secrets;

/// <summary>2026-11-30-9f35a: the project-secrets run's step — the seed leaves the context at once and never reaches a
/// checkpoint, another project's config row is refused with nothing written, and a write reloads and signals.</summary>
public sealed class WriteProjectSecretsHandlerTests
{
    private const string Value = "a-secret-value-9f35a";
    private readonly Mock<ISecretVault> _vault = new();
    private readonly Mock<IProjectConfigRows> _rows = new();
    private readonly Mock<IConfigStore> _store = new();
    private readonly Mock<IConfigReloadSignal> _reload = new();

    public WriteProjectSecretsHandlerTests()
    {
        _rows.Setup(r => r.IdOfAsync("alpha", It.IsAny<CancellationToken>())).ReturnsAsync(3);
        _vault.Setup(v => v.StatesAsync(It.IsAny<SecretScope>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
    }

    [Fact]
    public async Task WriteProjectSecretsHandler_AnotherProjectsId_IsRefusedAndWritesNothing()
    {
        var (context, slot) = Context(new ProjectSecretWrite(9, [new ProjectSecretEntry("DB_URL", new SecretInput(Value))], "ann"));

        var result = await Handler().ExecuteAsync(context, default);

        result.IsSuccess.Should().BeFalse();
        slot.Value!.Line.Should().Contain("Config row 9 is not project 'alpha'").And.NotContain(Value);
        _vault.Verify(v => v.SetAsync(It.IsAny<SecretScope>(), It.IsAny<string>(), It.IsAny<SecretInput>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _store.Verify(s => s.Load(), Times.Never);
    }

    [Fact]
    public async Task WriteProjectSecretsHandler_Write_ReloadsAndSignals()
    {
        var (context, slot) = Context(new ProjectSecretWrite(3, [new ProjectSecretEntry("DB_URL", new SecretInput(Value))], "ann"));

        var result = await Handler().ExecuteAsync(context, default);

        result.IsSuccess.Should().BeTrue(result.Message);
        context.Pipeline.Has(ContextKeys.ProjectSecretWrite).Should().BeFalse("the seed leaves the context once read");
        (slot.Value!.RunId, slot.Value.Line).Should().Be(("run-1", "The secrets of project 'alpha' were written by ann in run run-1: DB_URL (set)."));
        _vault.Verify(v => v.SetAsync(SecretScope.Project(3), "DB_URL", It.Is<SecretInput>(s => s.Reveal() == Value), "ann", It.IsAny<CancellationToken>()));
        _store.Verify(s => s.Load(), Times.Once);
        _reload.Verify(r => r.BumpAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task WriteProjectSecretsHandler_DeleteOfAnAbsentName_IsRefusedNamingIt()
    {
        var (context, slot) = Context(new ProjectSecretWrite(3, [new ProjectSecretEntry("GONE", null)], "ann"));

        (await Handler().ExecuteAsync(context, default)).IsSuccess.Should().BeFalse();

        slot.Value!.Line.Should().Contain("no secret GONE to delete");
        _vault.Verify(v => v.DeleteAsync(It.IsAny<SecretScope>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void Checkpoint_ExcludesTheProjectSecretWrite()
    {
        var serializer = new PipelineContextSerializer(NullLogger<PipelineContextSerializer>.Instance);
        var context = new PipelineContext();
        context.Set(ContextKeys.ProjectSecretWrite, new ProjectSecretWrite(3, [new ProjectSecretEntry("DB_URL", new SecretInput(Value))], "ann"));

        serializer.Serialize(context).Should().NotContain(Value).And.NotContain(ContextKeys.ProjectSecretWrite);
    }

    private WriteProjectSecretsHandler Handler() => new(
        new SecretWrite(_vault.Object, _store.Object), _vault.Object, _rows.Object, new ProjectSecretRules(new SecretNameRule()),
        _store.Object, new ConfigChangedSignal(_reload.Object, Mock.Of<ISystemEventPublisher>(), NullLogger<ConfigChangedSignal>.Instance));

    private static (WriteProjectSecretsContext, ActSlot<ProjectSecretWriteReport>) Context(ProjectSecretWrite write)
    {
        var pipeline = new PipelineContext();
        var slot = new ActSlot<ProjectSecretWriteReport>();
        pipeline.Set(ContextKeys.ProjectSecretWrite, write);
        pipeline.Set(ContextKeys.ProjectSecretReport, slot);
        pipeline.Set(ContextKeys.RunId, "run-1");
        return (new WriteProjectSecretsContext(pipeline, new ResolvedProject { Name = "alpha" }), slot);
    }
}
