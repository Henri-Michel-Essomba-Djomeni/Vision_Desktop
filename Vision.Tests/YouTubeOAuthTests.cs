using System.Security.Cryptography;
using System.Text;
using FluentAssertions;
using Vision.Application.YouTube;
using Xunit;

namespace Vision.Tests;

// PKCE et URLs du flux OAuth bureau (fonctions pures)
public sealed class YouTubeOAuthTests
{
    [Fact]
    public void Pkce_VerifierAndChallenge()
    {
        var verifier = YouTubeOAuth.GenerateVerifier();
        verifier.Should().HaveLength(43);
        verifier.Should().NotContain("=").And.NotContain("+").And.NotContain("/");

        var expected = Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        YouTubeOAuth.ComputeChallenge(verifier).Should().Be(expected);
        YouTubeOAuth.ComputeChallenge(verifier).Should().NotBe(YouTubeOAuth.ComputeChallenge("autre-verificateur"));
    }

    [Fact]
    public void AuthorizationUrl_ContainsPkceAndOfflineScope()
    {
        var url = YouTubeOAuth.BuildAuthorizationUrl(
            "client123", "http://127.0.0.1:8765/", "defi-abc", "etat-1");

        url.Should().StartWith(YouTubeOAuth.AuthorizationEndpoint + "?");
        url.Should().Contain("client_id=client123");
        url.Should().Contain("redirect_uri=http%3A%2F%2F127.0.0.1%3A8765%2F");
        url.Should().Contain("response_type=code");
        url.Should().Contain("code_challenge=defi-abc");
        url.Should().Contain("code_challenge_method=S256");
        url.Should().Contain("state=etat-1");
        url.Should().Contain("access_type=offline");
        url.Should().Contain(Uri.EscapeDataString(YouTubeOAuth.UploadScope));
    }

    [Fact]
    public void ParseCallback_ExtractsCodeStateAndError()
    {
        var ok = YouTubeOAuth.ParseCallback("http://127.0.0.1:8765/?code=abc123&state=xyz");
        ok.Code.Should().Be("abc123");
        ok.State.Should().Be("xyz");
        ok.Error.Should().BeNull();

        var denied = YouTubeOAuth.ParseCallback("?error=access_denied&state=xyz");
        denied.Error.Should().Be("access_denied");
        denied.Code.Should().BeNull();
    }

    [Fact]
    public void TokenBodies_AreFormEncoded()
    {
        YouTubeOAuth.BuildCodeExchangeBody("code 1", "cid", "secret", "verifier", "http://127.0.0.1:8765/")
            .Should().Contain("grant_type=authorization_code")
            .And.Contain("code_verifier=verifier");
        YouTubeOAuth.BuildRefreshBody("rt", "cid", "secret")
            .Should().Contain("grant_type=refresh_token")
            .And.Contain("refresh_token=rt");
    }
}
