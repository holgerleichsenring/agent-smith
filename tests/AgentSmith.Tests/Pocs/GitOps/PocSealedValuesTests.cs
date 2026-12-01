using AgentSmith.Application.Services.Pocs.GitOps;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>2026-12-01-6f93: the ciphertexts {sealed_variables} becomes — read from a SealedSecret poc-secrets, found
/// again at the same place in the PoC's file, and filled into every placed map.</summary>
public sealed class PocSealedValuesTests
{
    private readonly PocDeployFile _file = new();

    private PocSealedValues Sut() => new(_file);

    private static PocRendered Chart() =>
        PocRenderRig.Render().Render(PocRenderRig.Chart(), PocRenderRig.Input(seal: PocRenderRig.Seal(secrets: true))).Rendered!;

    [Fact]
    public void EncryptedData_ReadsThePocSecretsDocument_NullWithoutOne()
    {
        Sut().EncryptedData(_file.Documents(PocRenderRig.SealedText)).Should().Equal(
            new Dictionary<string, string> { ["API_KEY"] = "AgBy3i4OJSWK+PiTySYZZA==" });
        Sut().EncryptedData(_file.Documents("kind: ConfigMap\n")).Should().BeNull();
    }

    [Fact]
    public void Place_FillsEveryMap_AndAtFindsItAgainInTheWrittenFile()
    {
        var rendered = Chart();
        Sut().Place(rendered.Placements, new Dictionary<string, string> { ["B"] = "2", ["A"] = "1" });
        var written = _file.Compose("shop", rendered.Documents, []);

        Sut().At(_file.Documents(written), rendered.Placements.Sealed[0]).Should().Equal(new Dictionary<string, string> { ["A"] = "1", ["B"] = "2" });
        Sut().Kept(written, Chart().Placements).Should().ContainKeys("A", "B");
    }

    [Fact]
    public void At_AnotherDocumentOrPath_IsNull()
    {
        var placement = Chart().Placements.Sealed[0] with { Name = "poc-other" };

        Sut().At(_file.Documents(PocRenderRig.ChartTemplate.Replace("{", "").Replace("}", "")), placement).Should().BeNull();
        Sut().Kept(_file.Compose("shop", [], []), Chart().Placements).Should().BeNull();
    }
}
