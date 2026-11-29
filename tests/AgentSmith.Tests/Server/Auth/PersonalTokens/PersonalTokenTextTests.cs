using AgentSmith.Server.Security;
using FluentAssertions;
using Microsoft.AspNetCore.Http;

namespace AgentSmith.Tests.Server.Auth.PersonalTokens;

/// <summary>2026-11-29-6a82: the token's text, and the bearer a request presented, read once.</summary>
public sealed class PersonalTokenTextTests
{
    [Fact]
    public void Mint_ANewToken_ParsesBackAndNamesNoSecretWhenPrinted()
    {
        var minted = PersonalTokenText.Mint();

        var text = minted.Reveal();

        text.Should().StartWith("codeably_pat_").And.MatchRegex("^codeably_pat_[a-z2-7]{16}_[A-Za-z0-9_-]{43}$");
        PersonalTokenText.Parse(text).Should().Be(minted);
        minted.ToString().Should().NotContain(minted.Secret);
        PersonalTokenText.Mint().Should().NotBe(minted);
    }

    [Theory]
    [InlineData("codeably_pat_short")]
    [InlineData("codeably_pat_AAAAAAAAAAAAAAAA_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("eyJhbGciOi.eyJzdWIi.c2ln")]
    public void Parse_AMalformedToken_IsNull(string token) => PersonalTokenText.Parse(token).Should().BeNull();

    [Fact]
    public void PresentedCredential_TheHubQuery_IsReadOnceAndKept()
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/hub/jobs";
        context.Request.QueryString = new QueryString("?access_token=codeably_pat_x&id=1");

        var first = PresentedCredential.Read(context);
        var second = PresentedCredential.Read(context);

        first.Should().Be(new PresentedCredential("codeably_pat_x", FromHubQuery: true));
        second.Should().Be(first, "the second authenticate pass reads the kept credential, not the stripped query");
        context.Request.QueryString.Value.Should().Be("?id=1");
        first!.IsPersonal.Should().BeTrue();
        first.ToString().Should().NotContain("codeably_pat_x");
    }

    [Fact]
    public void PresentedCredential_TheHeader_IsTheBearer_AndNoneIsKeptToo()
    {
        var withHeader = new DefaultHttpContext();
        withHeader.Request.Headers.Authorization = "Bearer eyJ.a.b";
        var without = new DefaultHttpContext();

        PresentedCredential.Read(withHeader).Should().Be(new PresentedCredential("eyJ.a.b", FromHubQuery: false));
        PresentedCredential.Read(withHeader)!.IsPersonal.Should().BeFalse();
        PresentedCredential.Read(without).Should().BeNull();
        without.Request.Headers.Authorization = "Bearer late";
        PresentedCredential.Read(without).Should().BeNull("the first read is the request's answer");
    }
}
