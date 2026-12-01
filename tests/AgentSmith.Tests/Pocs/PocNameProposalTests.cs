using AgentSmith.Application.Services.Pocs;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs;

/// <summary>2026-11-23-933db: a new PoC's name is proposed from the ZIP's file name as a DNS label of at most 40.</summary>
public sealed class PocNameProposalTests
{
    [Theory]
    [InlineData("My Cool App (2).zip", "my-cool-app-2")]
    [InlineData("C:\\Users\\ann\\Downloads\\Shop--Front_v1.ZIP", "shop-front-v1")]
    [InlineData("((( ))).zip", "app")]
    public void From_AFileName_ProposesADnsLabel(string fileName, string name)
    {
        PocNameProposal.From(fileName).Should().Be(name);
    }

    [Fact]
    public void From_ASeventyCharacterName_IsTrimmedTo40AtALabelBoundary()
    {
        var fileName = "customer-onboarding-dashboard-with-reporting-and-export-feature-v2.zip";
        fileName.Length.Should().Be(70);

        var name = PocNameProposal.From(fileName);

        name.Should().Be("customer-onboarding-dashboard-with");
        PocNameProposal.IsName(name).Should().BeTrue();
    }

    [Fact]
    public void From_ALongNameWithoutABoundary_IsCutAt40()
    {
        PocNameProposal.From(new string('a', 70) + ".zip").Should().Be(new string('a', 40));
    }

    [Theory]
    [InlineData("my-app", true)]
    [InlineData("9lives", true)]
    [InlineData("My-App", false)]
    [InlineData("-app", false)]
    [InlineData("app-", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsName_IsADnsLabelOfAtMost40(string? name, bool expected)
    {
        PocNameProposal.IsName(name).Should().Be(expected);
        PocNameProposal.IsName(new string('a', 41)).Should().BeFalse();
    }

    // 2026-12-01-b518d: a new PoC's key is its id and its title folded, within 40 characters; the title proposal is the file name.
    [Fact]
    public void Key_IsTheIdAndTheFoldedTitle_WithinFortyCharacters()
    {
        PocNameProposal.Key(12, "My Shop!").Should().Be("12-my-shop");
        PocNameProposal.Key(12, "!!!").Should().Be("12-app");
        var longKey = PocNameProposal.Key(123456, new string('x', 30) + " " + new string('y', 30));
        longKey.Should().StartWith("123456-").And.HaveLength(40);
        PocNameProposal.IsName(longKey).Should().BeTrue();
    }

    [Fact]
    public void Title_IsTheFileNameWithoutZip_CutToTheBound()
    {
        PocNameProposal.Title("uploads/My Cool App (2).zip", 80).Should().Be("My Cool App (2)");
        PocNameProposal.Title("abcdef.zip", 3).Should().Be("abc");
        PocNameProposal.Title(".zip", 80).Should().Be(PocNameProposal.Fallback);
    }

    [Fact]
    public void DisplayProblems_TitleMaxCharsOutsideOneToTheColumn_Refused()
    {
        new AgentSmith.Contracts.Models.Configuration.PocDisplayConfig { TitleMaxChars = 0 }.Problems().Should().ContainSingle()
            .Which.Should().Contain("pocs.display.title_max_chars");
        new AgentSmith.Contracts.Models.Configuration.PocDisplayConfig { TitleMaxChars = 201 }.Problems().Should().ContainSingle();
    }
}
