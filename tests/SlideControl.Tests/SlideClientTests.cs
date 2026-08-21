using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using SlideControl.Core.Http;
using SlideControl.Core.Models;

namespace SlideControl.Tests;

/// <summary>
/// Exercises <see cref="SlideClient"/> end-to-end against a fake handler that plays
/// the part of a Slide device: challenge the first request, accept the retried one.
/// This also covers <see cref="DigestAuthHandler"/>'s challenge/retry flow, since the
/// two are wired together the same way they are in the real HTTP pipeline.
/// </summary>
public class SlideClientTests
{
    private static readonly SlideConnection Connection = new("192.168.1.50", "AbCd1234");

    [Fact]
    public async Task GetInfoAsync_SendsPostAndParsesKnownFields()
    {
        var fake = new FakeSlideHandler();
        var client = CreateClient(fake);

        var info = await client.GetInfoAsync(Connection);

        Assert.Equal(0.5, info.Position);
        Assert.True(info.TouchGo);
        Assert.Equal("AA:BB:CC", info.Mac);

        var authedRequest = fake.Requests.Single(r => r.Method == HttpMethod.Post && r.HasAuthorizationHeader);
        Assert.Equal("/rpc/Slide.GetInfo", authedRequest.Uri.AbsolutePath);
        Assert.Equal("192.168.1.50", authedRequest.Uri.Host);
    }

    [Fact]
    public async Task GetInfoAsync_SurfacesUnmappedFieldsViaExtensionData()
    {
        var fake = new FakeSlideHandler
        {
            InfoJson = """{"pos":0.2,"touch_go":false,"some_future_field":"future-value"}""",
        };
        var client = CreateClient(fake);

        var info = await client.GetInfoAsync(Connection);

        Assert.NotNull(info.AdditionalProperties);
        Assert.Equal("future-value", info.AdditionalProperties!["some_future_field"].GetString());
    }

    [Fact]
    public async Task SetPositionAsync_SendsPosInBody()
    {
        var fake = new FakeSlideHandler();
        var client = CreateClient(fake);

        await client.SetPositionAsync(Connection, 0.75);

        var request = fake.Requests.Single(r => r.HasAuthorizationHeader);
        Assert.Equal("/rpc/Slide.SetPos", request.Uri.AbsolutePath);
        using var body = JsonDocument.Parse(request.Body!);
        Assert.Equal(0.75, body.RootElement.GetProperty("pos").GetDouble());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OpenAndClose_SendCorrectPositions(bool open)
    {
        var fake = new FakeSlideHandler();
        var client = CreateClient(fake);

        if (open)
        {
            await client.OpenAsync(Connection);
        }
        else
        {
            await client.CloseAsync(Connection);
        }

        var request = fake.Requests.Single(r => r.HasAuthorizationHeader);
        using var body = JsonDocument.Parse(request.Body!);
        Assert.Equal(open ? 0.0 : 1.0, body.RootElement.GetProperty("pos").GetDouble());
    }

    [Fact]
    public async Task SetTouchGoAsync_SendsTouchGoFlag()
    {
        var fake = new FakeSlideHandler();
        var client = CreateClient(fake);

        await client.SetTouchGoAsync(Connection, true);

        var request = fake.Requests.Single(r => r.HasAuthorizationHeader);
        Assert.Equal("/rpc/Slide.TouchGo", request.Uri.AbsolutePath);
        using var body = JsonDocument.Parse(request.Body!);
        Assert.True(body.RootElement.GetProperty("touch_go").GetBoolean());
    }

    [Fact]
    public async Task SetMotorConfigAsync_SendsMaxCurrentAndCalibCurrent()
    {
        var fake = new FakeSlideHandler();
        var client = CreateClient(fake);

        await client.SetMotorConfigAsync(Connection, maxCurrent: 250, calibCurrent: 180);

        var request = fake.Requests.Single(r => r.HasAuthorizationHeader);
        Assert.Equal("/rpc/Slide.Config.Motor", request.Uri.AbsolutePath);
        using var body = JsonDocument.Parse(request.Body!);
        Assert.Equal(250, body.RootElement.GetProperty("maxcurrent").GetInt32());
        Assert.Equal(180, body.RootElement.GetProperty("calib_current").GetInt32());
    }

    [Fact]
    public async Task SetMotorConfigAsync_AllowsExactlyTheMaxAllowedValues()
    {
        var fake = new FakeSlideHandler();
        var client = CreateClient(fake);

        await client.SetMotorConfigAsync(Connection, SlideMotorConfig.MaxAllowedCurrent, SlideMotorConfig.MaxAllowedCalibCurrent);

        var request = fake.Requests.Single(r => r.HasAuthorizationHeader);
        Assert.Equal("/rpc/Slide.Config.Motor", request.Uri.AbsolutePath);
    }

    [Fact]
    public async Task SetMotorConfigAsync_RejectsMaxCurrentAboveLimit_WithoutContactingDevice()
    {
        var fake = new FakeSlideHandler();
        var client = CreateClient(fake);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            client.SetMotorConfigAsync(Connection, SlideMotorConfig.MaxAllowedCurrent + 1, 1000));

        Assert.Empty(fake.Requests);
    }

    [Fact]
    public async Task SetMotorConfigAsync_RejectsCalibCurrentAboveLimit_WithoutContactingDevice()
    {
        var fake = new FakeSlideHandler();
        var client = CreateClient(fake);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
            client.SetMotorConfigAsync(Connection, 1000, SlideMotorConfig.MaxAllowedCalibCurrent + 1));

        Assert.Empty(fake.Requests);
    }

    [Fact]
    public async Task SetWifiAsync_SendsSsidAndPassword()
    {
        var fake = new FakeSlideHandler();
        var client = CreateClient(fake);

        await client.SetWifiAsync(Connection, "MyWifi", "hunter2");

        var request = fake.Requests.Single(r => r.HasAuthorizationHeader);
        Assert.Equal("/rpc/Slide.Config.WiFi", request.Uri.AbsolutePath);
        using var body = JsonDocument.Parse(request.Body!);
        Assert.Equal("MyWifi", body.RootElement.GetProperty("ssid").GetString());
        Assert.Equal("hunter2", body.RootElement.GetProperty("pass").GetString());
    }

    [Fact]
    public async Task CalibrateAndStop_HitExpectedEndpoints()
    {
        var fake = new FakeSlideHandler();
        var client = CreateClient(fake);

        await client.CalibrateAsync(Connection);
        await client.StopAsync(Connection);

        var authedRequests = fake.Requests.Where(r => r.HasAuthorizationHeader).ToList();
        Assert.Contains(authedRequests, r => r.Uri.AbsolutePath == "/rpc/Slide.Calibrate");
        Assert.Contains(authedRequests, r => r.Uri.AbsolutePath == "/rpc/Slide.Stop");
    }

    [Fact]
    public async Task GetMotorConfigAsync_ParsesMaxCurrentAndCalibCurrent()
    {
        var fake = new FakeSlideHandler { MotorConfigJson = """{"maxcurrent":1500,"calib_current":1450}""" };
        var client = CreateClient(fake);

        var config = await client.GetMotorConfigAsync(Connection);

        Assert.Equal(1500, config.MaxCurrent);
        Assert.Equal(1450, config.CalibCurrent);

        var request = fake.Requests.Single(r => r.HasAuthorizationHeader);
        Assert.Equal("/rpc/Slide.Get.Motor", request.Uri.AbsolutePath);
    }

    [Fact]
    public async Task GetSystemInfoAsync_ParsesWifiSsid()
    {
        var fake = new FakeSlideHandler { SystemInfoJson = """{"fw_version":"5.0.1-20250715","wifi":{"ssid":"MyWifi","status":"got ip"}}""" };
        var client = CreateClient(fake);

        var info = await client.GetSystemInfoAsync(Connection);

        Assert.Equal("MyWifi", info.Wifi?.Ssid);

        var request = fake.Requests.Single(r => r.HasAuthorizationHeader);
        Assert.Equal("/rpc/Sys.GetInfo", request.Uri.AbsolutePath);
    }

    [Fact]
    public async Task GetFirmwareInfoAsync_ParsesVersion()
    {
        var fake = new FakeSlideHandler { FirmwareInfoJson = """{"slide_id":"slide_ABC123","mac":"AABBCC","firmware_version":"5.0.1-20250715"}""" };
        var client = CreateClient(fake);

        var info = await client.GetFirmwareInfoAsync(Connection);

        Assert.Equal("5.0.1-20250715", info.FirmwareVersion);

        var request = fake.Requests.Single(r => r.HasAuthorizationHeader);
        Assert.Equal("/rpc/Slide.GetFirmware", request.Uri.AbsolutePath);
    }

    [Fact]
    public async Task GetLocationAsync_ParsesLatitudeAndLongitude()
    {
        var fake = new FakeSlideHandler { LocationJson = """{"latitude":52.37,"longitude":4.89}""" };
        var client = CreateClient(fake);

        var location = await client.GetLocationAsync(Connection);

        Assert.Equal(52.37, location.Latitude);
        Assert.Equal(4.89, location.Longitude);

        var request = fake.Requests.Single(r => r.HasAuthorizationHeader);
        Assert.Equal("/rpc/Slide.Get.Location", request.Uri.AbsolutePath);
    }

    [Fact]
    public async Task GetFullConfigAsync_ReturnsParsedJson()
    {
        var fake = new FakeSlideHandler { FullConfigJson = """{"wifi":{"sta":{"ssid":"MyWifi","pass":"hunter2"}}}""" };
        var client = CreateClient(fake);

        var config = await client.GetFullConfigAsync(Connection);

        Assert.Equal("MyWifi", config["wifi"]!["sta"]!["ssid"]!.GetValue<string>());

        var request = fake.Requests.Single(r => r.HasAuthorizationHeader);
        Assert.Equal("/rpc/Config.Get", request.Uri.AbsolutePath);
    }

    [Fact]
    public void SlideConfigRedactor_RedactsPasswordsAndHomeKitSecretsButKeepsEverythingElse()
    {
        var config = System.Text.Json.Nodes.JsonNode.Parse("""
            {
                "wifi": {"sta": {"ssid": "MyWifi", "pass": "hunter2"}},
                "mqtt": {"pass": "mqttsecret"},
                "hap": {"salt": "abc", "verifier": "def", "mfi_token": "ghi", "setup_id": "YF3G"},
                "update": {"extra_http_headers": "Authorization: secret"},
                "slide": {"maxcurrent": 1500, "calib_current": 1450}
            }
            """)!;

        SlideConfigRedactor.RedactInPlace(config);

        Assert.Equal("MyWifi", config["wifi"]!["sta"]!["ssid"]!.GetValue<string>());
        Assert.NotEqual("hunter2", config["wifi"]!["sta"]!["pass"]!.GetValue<string>());
        Assert.NotEqual("mqttsecret", config["mqtt"]!["pass"]!.GetValue<string>());
        Assert.NotEqual("abc", config["hap"]!["salt"]!.GetValue<string>());
        Assert.NotEqual("def", config["hap"]!["verifier"]!.GetValue<string>());
        Assert.NotEqual("ghi", config["hap"]!["mfi_token"]!.GetValue<string>());
        Assert.NotEqual("Authorization: secret", config["update"]!["extra_http_headers"]!.GetValue<string>());
        // Non-sensitive fields, including ones that just happen to share a nesting
        // level with secrets, survive untouched.
        Assert.Equal("YF3G", config["hap"]!["setup_id"]!.GetValue<string>());
        Assert.Equal(1500, config["slide"]!["maxcurrent"]!.GetValue<int>());
        Assert.Equal(1450, config["slide"]!["calib_current"]!.GetValue<int>());
    }

    [Fact]
    public async Task WrongDeviceCode_ThrowsSlideApiExceptionWithUnauthorized()
    {
        var fake = new FakeSlideHandler { AlwaysReject = true };
        var client = CreateClient(fake);

        var ex = await Assert.ThrowsAsync<SlideApiException>(() => client.GetInfoAsync(Connection));
        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
    }

    [Fact]
    public async Task ProbeAsync_ReturnsTrueOnlyForDigestChallenge()
    {
        var fake = new FakeSlideHandler();
        var client = CreateClient(fake);

        var result = await client.ProbeAsync("192.168.1.50");

        Assert.True(result);
        // Probe should not have attempted the authenticated retry - one request only.
        Assert.Single(fake.Requests);
    }

    [Fact]
    public async Task ProbeAsync_ReturnsFalseWhenHostIsUnreachable()
    {
        var client = CreateClient(new ThrowingHandler());

        var result = await client.ProbeAsync("192.168.1.99");

        Assert.False(result);
    }

    [Fact]
    public async Task ProbeAsync_SendsABody()
    {
        // Some real Slide firmware never responds to a bodyless POST at all (it hangs
        // waiting for content instead of erroring) - so every probe must send one to
        // avoid silently eating its whole per-host scan timeout.
        var fake = new FakeSlideHandler();
        var client = CreateClient(fake);

        await client.ProbeAsync("192.168.1.50");

        Assert.NotNull(fake.Requests.Single().Body);
    }

    [Fact]
    public async Task ProbeAsync_ReturnsTrueWhenDeviceAnswersInfoWithoutChallenging()
    {
        // Some firmware doesn't require auth for GetInfo at all and just answers 200
        // directly - confirmed against a real device, not just the documented/assumed
        // digest-challenge behavior the other probe test covers.
        var fake = new FakeSlideHandler { AnswersInfoWithoutChallenge = true };
        var client = CreateClient(fake);

        var result = await client.ProbeAsync("192.168.1.50");

        Assert.True(result);
    }

    [Fact]
    public async Task ProbeAsync_ReturnsFalseForAnUnrelated200Response()
    {
        // Some other, non-Slide web server answering on port 80 shouldn't be mistaken
        // for one just because it replies 200 to our POST.
        var fake = new FakeSlideHandler { AnswersInfoWithoutChallenge = true, InfoJson = """{"status":"ok"}""" };
        var client = CreateClient(fake);

        var result = await client.ProbeAsync("192.168.1.50");

        Assert.False(result);
    }

    private static SlideClient CreateClient(HttpMessageHandler innerHandler)
    {
        var digestHandler = new DigestAuthHandler { InnerHandler = innerHandler };
        var httpClient = new HttpClient(digestHandler);
        return new SlideClient(new SingleClientHttpClientFactory(httpClient));
    }

    private sealed class SingleClientHttpClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed class ThrowingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("Connection refused");
    }

    /// <summary>Plays the part of a Slide device: 401-challenges unauthenticated requests, then accepts the retry.</summary>
    private sealed class FakeSlideHandler : HttpMessageHandler
    {
        public string InfoJson { get; set; } = """{"pos":0.5,"touch_go":true,"mac":"AA:BB:CC"}""";
        public string MotorConfigJson { get; set; } = """{"maxcurrent":1250,"calib_current":1200}""";
        public string SystemInfoJson { get; set; } = """{"wifi":{"ssid":"TestWifi"}}""";
        public string FirmwareInfoJson { get; set; } = """{"slide_id":"slide_TEST","mac":"AABBCC","firmware_version":"1.0.0"}""";
        public string LocationJson { get; set; } = """{"latitude":0,"longitude":0}""";
        public string FullConfigJson { get; set; } = """{"wifi":{}}""";

        public bool AlwaysReject { get; set; }

        /// <summary>When true, answers GetInfo with a plain 200 even without auth - see <see cref="SlideClient.ProbeAsync"/>.</summary>
        public bool AnswersInfoWithoutChallenge { get; set; }

        public List<RecordedRequest> Requests { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            string? body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            var hasAuth = request.Headers.Authorization is not null;
            Requests.Add(new RecordedRequest(request.Method, request.RequestUri!, body, hasAuth));

            if (!hasAuth && AnswersInfoWithoutChallenge)
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(InfoJson, Encoding.UTF8, "application/json"),
                };
            }

            if (!hasAuth || AlwaysReject)
            {
                var challenge = new HttpResponseMessage(HttpStatusCode.Unauthorized);
                challenge.Headers.WwwAuthenticate.Add(new AuthenticationHeaderValue("Digest", "realm=\"Slide\", nonce=\"testnonce\", qop=\"auth\""));
                return challenge;
            }

            var path = request.RequestUri!.AbsolutePath;
            var responseJson = path switch
            {
                var p when p.EndsWith("Slide.GetInfo", StringComparison.OrdinalIgnoreCase) => InfoJson,
                var p when p.EndsWith("Slide.Get.Motor", StringComparison.OrdinalIgnoreCase) => MotorConfigJson,
                var p when p.EndsWith("Sys.GetInfo", StringComparison.OrdinalIgnoreCase) => SystemInfoJson,
                var p when p.EndsWith("Slide.GetFirmware", StringComparison.OrdinalIgnoreCase) => FirmwareInfoJson,
                var p when p.EndsWith("Slide.Get.Location", StringComparison.OrdinalIgnoreCase) => LocationJson,
                var p when p.EndsWith("Config.Get", StringComparison.OrdinalIgnoreCase) => FullConfigJson,
                _ => "{}",
            };
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(responseJson, Encoding.UTF8, "application/json"),
            };
        }
    }

    private sealed record RecordedRequest(HttpMethod Method, Uri Uri, string? Body, bool HasAuthorizationHeader);
}
