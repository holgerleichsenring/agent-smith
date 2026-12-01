using AgentSmith.Contracts.Pocs;
using AgentSmith.Server.Services.Pocs.Transfer;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Transfer;

/// <summary>2026-12-01-bfd2a: the brief says what the prototype is and where its code went, asks for the description, the
/// product gaps and the work (bringing the branch in first), sums up the scans, and carries the admin's note.</summary>
public sealed class PocTransferBriefTests
{
    private static readonly PocTransferMark Mark =
        new("shop", "product", "poc-transfer/12-weather", "poc/12-weather", "c0ffee", 3, "s", "d", "admin-sub", "Admin");

    [Fact]
    public void Compose_NamesThePrototype_WhereItsCodeIs_AndWhatToDo()
    {
        var text = new PocTransferBrief().Compose(Facts(note: "Ship before spring."));

        text.Should().Contain("\"Weather\" (key 12-weather), built by Ann and running at https://weather.example.test")
            .And.Contain("revision 3").And.Contain("folder poc/12-weather/ on the branch poc-transfer/12-weather of the repo product")
            .And.Contain("commit c0ffee").And.Contain("Its 4 text files are attached")
            .And.Contain("Describe what the prototype does")
            .And.Contain("tests, authentication and authorisation, persistence, configuration and secrets, operations")
            .And.Contain("dependency licences").And.Contain("The first one brings the code in from poc-transfer/12-weather.")
            .And.EndWith("A note from the admin who handed it over: Ship before spring.");
    }

    [Fact]
    public void Compose_SumsUpTheScans_NamingFindings_AndSaysWhenThereIsNone()
    {
        var finding = new PocScanFinding("osv:x", PocScanFindingKinds.Vulnerability, "osv", "requirements.txt", null, "CVE-2026-1 in flask",
            "", null, null, []);
        var text = new PocTransferBrief().Compose(Facts(code: new([], [finding]), image: null));

        text.Should().Contain("- Code scan (secrets and dependencies): 0 blocking, 1 notes — CVE-2026-1 in flask (vulnerability, requirements.txt).")
            .And.Contain("- Image scan: no result recorded.")
            .And.NotContain("A note from the admin");
    }

    private static PocTransferFacts Facts(PocScanVerdict? code = null, PocScanVerdict? image = null, string? note = null) =>
        new("Weather", "12-weather", "https://weather.example.test", "Ann", Mark, code ?? new([], []), image,
            "Its 4 text files are attached to this conversation as an upload, so you can read them here.", note);
}
