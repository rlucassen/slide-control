using SlideControl.Core.Http;

namespace SlideControl.Tests;

/// <summary>
/// Verifies the hand-rolled digest logic against the worked example from RFC 2617
/// §3.5 / RFC 7616 §3.9.1 (username "Mufasa", realm "testrealm@host.com") — the
/// standard test vector used across digest-auth implementations.
/// </summary>
public class DigestAuthHandlerTests
{
    [Fact]
    public void ParseChallenge_ReadsQuotedAndUnquotedValues()
    {
        const string header = "realm=\"testrealm@host.com\", qop=\"auth,auth-int\", " +
                               "nonce=\"dcd98b7102dd2f0e8b11d0f600bfb0c093\", " +
                               "opaque=\"5ccc069c403ebaf9f0171e9517f40e41\", algorithm=MD5";

        var result = DigestAuthHandler.ParseChallenge(header);

        Assert.Equal("testrealm@host.com", result["realm"]);
        Assert.Equal("auth,auth-int", result["qop"]);
        Assert.Equal("dcd98b7102dd2f0e8b11d0f600bfb0c093", result["nonce"]);
        Assert.Equal("5ccc069c403ebaf9f0171e9517f40e41", result["opaque"]);
        Assert.Equal("MD5", result["algorithm"]);
    }

    [Fact]
    public void BuildAuthorizationHeaderValue_MatchesRfc2617WorkedExample()
    {
        var challenge = new Dictionary<string, string>
        {
            ["realm"] = "testrealm@host.com",
            ["qop"] = "auth",
            ["nonce"] = "dcd98b7102dd2f0e8b11d0f600bfb0c093",
            ["opaque"] = "5ccc069c403ebaf9f0171e9517f40e41",
        };

        var header = DigestAuthHandler.BuildAuthorizationHeaderValue(
            method: "GET",
            uri: new Uri("http://device/dir/index.html"),
            challenge: challenge,
            username: "Mufasa",
            password: "Circle Of Life",
            cnonceOverride: "0a4f113b");

        // Response computed independently: MD5(MD5("Mufasa:testrealm@host.com:Circle Of Life")
        // + ":" + nonce + ":00000001:0a4f113b:auth:" + MD5("GET:/dir/index.html"))
        Assert.Contains("response=\"6629fae49393a05397450978507c4ef1\"", header);
        Assert.Contains("username=\"Mufasa\"", header);
        Assert.Contains("nc=00000001", header);
        Assert.Contains("cnonce=\"0a4f113b\"", header);
        Assert.Contains("uri=\"/dir/index.html\"", header);
        Assert.Contains("opaque=\"5ccc069c403ebaf9f0171e9517f40e41\"", header);
    }

    [Fact]
    public void BuildAuthorizationHeaderValue_WithoutQop_OmitsNcAndCnonce()
    {
        var challenge = new Dictionary<string, string>
        {
            ["realm"] = "Slide",
            ["nonce"] = "abc123",
        };

        var header = DigestAuthHandler.BuildAuthorizationHeaderValue(
            method: "POST",
            uri: new Uri("http://192.168.1.50/rpc/Slide.GetInfo"),
            challenge: challenge,
            username: "user",
            password: "AbCd1234",
            cnonceOverride: "deadbeef");

        Assert.DoesNotContain("qop=", header);
        Assert.DoesNotContain("nc=", header);
        Assert.DoesNotContain("cnonce=", header);
        Assert.Contains("uri=\"/rpc/Slide.GetInfo\"", header);
    }

    [Fact]
    public void BuildAuthorizationHeaderValue_MissingNonce_Throws()
    {
        var challenge = new Dictionary<string, string> { ["realm"] = "Slide" };

        Assert.Throws<InvalidOperationException>(() =>
            DigestAuthHandler.BuildAuthorizationHeaderValue("POST", new Uri("http://host/x"), challenge, "user", "pass"));
    }
}
