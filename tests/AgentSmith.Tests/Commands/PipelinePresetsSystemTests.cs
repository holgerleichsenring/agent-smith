using System.Text.Json;
using AgentSmith.Contracts.Commands;
using AgentSmith.Server.Services.Events;
using FluentAssertions;

namespace AgentSmith.Tests.Commands;

/// <summary>2026-11-24-35ff: every preset says whether the server starts it itself, and every run payload carries it as
/// <c>system</c>, so the runs list can hide the server's own runs without knowing pipeline names.</summary>
public sealed class PipelinePresetsSystemTests
{
    [Fact]
    public void EveryPreset_DeclaresItsOrigin()
    {
        PipelinePresets.Names.Where(name => PipelinePresets.OriginOf(name) is null)
            .Should().BeEmpty("a new pipeline has to decide in PipelinePresets.System.cs whether it is work or system");
    }

    [Fact]
    public void EveryOrigin_NamesAPreset()
    {
        PipelinePresets.SystemNames.Should().OnlyContain(name => PipelinePresets.IsAcceptedName(name));
    }

    [Theory]
    [InlineData(PipelinePresets.SeriesRunName)]
    [InlineData(PipelinePresets.SeriesVerifyName)]
    [InlineData(PipelinePresets.RefreshBaseName)]
    [InlineData(PipelinePresets.BranchCleanupName)]
    [InlineData(PipelinePresets.StartName)]
    [InlineData(PipelinePresets.RetargetName)]
    [InlineData(PipelinePresets.MergeGreenName)]
    [InlineData(PipelinePresets.PocUploadPurgeName)]
    public void ServerStartedPreset_IsSystem(string preset)
    {
        PipelinePresets.IsSystem(preset).Should().BeTrue();
        PipelinePresets.SystemNames.Should().Contain(preset);
    }

    [Theory]
    [InlineData(PipelinePresets.CodeName)]
    [InlineData(PipelinePresets.DeployName)]
    [InlineData(PipelinePresets.SpecDialogName)]
    [InlineData(PipelinePresets.CloseName)]
    [InlineData("security-scan")]
    [InlineData(PipelinePresets.ThemeReadName)] // 2026-12-03-2ab4d: an operator starts it from the Appearance page
    public void PersonChosenPreset_IsWork(string preset)
    {
        PipelinePresets.IsSystem(preset).Should().BeFalse();
    }

    // 2026-11-28-d1ffa: the series check builds and tests, so it stages private-feed credentials right after its checkout,
    // the step a code run and a refresh-base run take.
    [Theory]
    [InlineData(PipelinePresets.SeriesVerifyName)]
    [InlineData(PipelinePresets.RefreshBaseName)]
    [InlineData(PipelinePresets.CodeName)]
    public void BuildingPreset_StagesFeedCredentials_AfterItsCheckout(string preset)
    {
        var steps = PipelinePresets.TryResolve(preset)!;
        steps.Should().Contain(CommandNames.SetupRegistryAuth);
        steps.ToList().IndexOf(CommandNames.SetupRegistryAuth).Should().BeGreaterThan(steps.ToList().IndexOf(CommandNames.CheckoutSource));
    }

    [Fact]
    public void UnknownName_IsWork()
    {
        PipelinePresets.OriginOf("no-such-pipeline").Should().BeNull();
        PipelinePresets.IsSystem("no-such-pipeline").Should().BeFalse();
    }

    [Theory]
    [InlineData(PipelinePresets.SeriesRunName, true)]
    [InlineData(PipelinePresets.CodeName, false)]
    public void RunSnapshot_SerializesSystem(string pipeline, bool system)
    {
        var snapshot = RunSnapshot.Empty("run-1") with { Pipeline = pipeline };

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(snapshot, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

        json.RootElement.GetProperty("system").GetBoolean().Should().Be(system);
    }
}
