using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using SlideControl.Core.Models;

namespace SlideControl.Core.Http;

/// <summary>Name of the <c>IHttpClientFactory</c> named client this app registers for Slide traffic.</summary>
public static class SlideHttpClientName
{
    public const string Value = "slide";
}

/// <inheritdoc cref="ISlideClient"/>
public sealed class SlideClient : ISlideClient
{
    private const string Username = "user";

    private readonly IHttpClientFactory _httpClientFactory;

    public SlideClient(IHttpClientFactory httpClientFactory)
    {
        _httpClientFactory = httpClientFactory;
    }

    public Task<SlideInfo> GetInfoAsync(SlideConnection connection, CancellationToken cancellationToken = default) =>
        PostAsync<SlideInfo>(connection, "Slide.GetInfo", body: null, cancellationToken);

    public Task SetPositionAsync(SlideConnection connection, double position, CancellationToken cancellationToken = default) =>
        PostAsync(connection, "Slide.SetPos", new { pos = position }, cancellationToken);

    public Task OpenAsync(SlideConnection connection, CancellationToken cancellationToken = default) =>
        SetPositionAsync(connection, 0.0, cancellationToken);

    public Task CloseAsync(SlideConnection connection, CancellationToken cancellationToken = default) =>
        SetPositionAsync(connection, 1.0, cancellationToken);

    public Task StopAsync(SlideConnection connection, CancellationToken cancellationToken = default) =>
        PostAsync(connection, "Slide.Stop", body: null, cancellationToken);

    public Task CalibrateAsync(SlideConnection connection, CancellationToken cancellationToken = default) =>
        PostAsync(connection, "Slide.Calibrate", body: null, cancellationToken);

    public Task SetTouchGoAsync(SlideConnection connection, bool enabled, CancellationToken cancellationToken = default) =>
        PostAsync(connection, "Slide.TouchGo", new { touch_go = enabled }, cancellationToken);

    public Task SetMotorConfigAsync(SlideConnection connection, int maxCurrent, int calibCurrent, CancellationToken cancellationToken = default)
    {
        if (maxCurrent > SlideMotorConfig.MaxAllowedCurrent)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxCurrent),
                maxCurrent,
                $"Max current can't be set above {SlideMotorConfig.MaxAllowedCurrent} - higher values risk straining or overheating the motor.");
        }

        if (calibCurrent > SlideMotorConfig.MaxAllowedCalibCurrent)
        {
            throw new ArgumentOutOfRangeException(
                nameof(calibCurrent),
                calibCurrent,
                $"Calibration current can't be set above {SlideMotorConfig.MaxAllowedCalibCurrent} - higher values risk straining or overheating the motor.");
        }

        return PostAsync(connection, "Slide.Config.Motor", new { maxcurrent = maxCurrent, calib_current = calibCurrent }, cancellationToken);
    }

    public Task SetWifiAsync(SlideConnection connection, string ssid, string password, CancellationToken cancellationToken = default) =>
        PostAsync(connection, "Slide.Config.WiFi", new { ssid, pass = password }, cancellationToken);

    public Task<SlideMotorConfig> GetMotorConfigAsync(SlideConnection connection, CancellationToken cancellationToken = default) =>
        PostAsync<SlideMotorConfig>(connection, "Slide.Get.Motor", body: null, cancellationToken);

    public Task<SlideSystemInfo> GetSystemInfoAsync(SlideConnection connection, CancellationToken cancellationToken = default) =>
        PostAsync<SlideSystemInfo>(connection, "Sys.GetInfo", body: null, cancellationToken);

    public Task<SlideFirmwareInfo> GetFirmwareInfoAsync(SlideConnection connection, CancellationToken cancellationToken = default) =>
        PostAsync<SlideFirmwareInfo>(connection, "Slide.GetFirmware", body: null, cancellationToken);

    public Task<SlideLocation> GetLocationAsync(SlideConnection connection, CancellationToken cancellationToken = default) =>
        PostAsync<SlideLocation>(connection, "Slide.Get.Location", body: null, cancellationToken);

    public Task<JsonNode> GetFullConfigAsync(SlideConnection connection, CancellationToken cancellationToken = default) =>
        PostAsync<JsonNode>(connection, "Config.Get", body: null, cancellationToken);

    public async Task<bool> ProbeAsync(string host, CancellationToken cancellationToken = default)
    {
        var client = _httpClientFactory.CreateClient(SlideHttpClientName.Value);
        using var request = new HttpRequestMessage(HttpMethod.Post, BuildUri(host, "Slide.GetInfo"))
        {
            // Some Slide firmware (Mongoose-based) never responds at all to a bodyless
            // POST - it just hangs waiting for content that never arrives, instead of
            // erroring, so every unauthenticated probe would silently eat its whole
            // per-host timeout. An empty JSON body avoids that regardless of which of
            // the two response shapes below the device ends up giving.
            Content = JsonContent.Create(new { }),
        };

        try
        {
            using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);

            // Real devices disagree on whether GetInfo needs auth at all, so two
            // different response shapes both count as "this looks like a Slide":
            // - Digest-challenged: the documented behavior most integrations assume.
            // - A bare 200 whose body actually parses as Slide status: observed on at
            //   least some firmware, which answers GetInfo without auth entirely.
            // Anything else (including a non-Slide web server on port 80 answering
            // its own unrelated 200) is deliberately not treated as a match, to keep
            // false positives down.
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                return response.Headers.WwwAuthenticate.Any(h => string.Equals(h.Scheme, "Digest", StringComparison.OrdinalIgnoreCase));
            }

            if (response.StatusCode == HttpStatusCode.OK)
            {
                var info = await response.Content.ReadFromJsonAsync<SlideInfo>(cancellationToken).ConfigureAwait(false);
                return info is not null && (info.Mac is not null || info.SlideId is not null);
            }

            return false;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return false;
        }
    }

    private async Task PostAsync(SlideConnection connection, string method, object? body, CancellationToken cancellationToken)
    {
        await PostAsync<SlideEmptyResponse>(connection, method, body, cancellationToken).ConfigureAwait(false);
    }

    private async Task<T> PostAsync<T>(SlideConnection connection, string method, object? body, CancellationToken cancellationToken)
        where T : class
    {
        var client = _httpClientFactory.CreateClient(SlideHttpClientName.Value);

        using var request = new HttpRequestMessage(HttpMethod.Post, BuildUri(connection.Host, method))
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
        request.Options.Set(DigestAuthHandler.CredentialsKey, (Username, connection.DeviceCode));

        HttpResponseMessage response;
        try
        {
            response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (HttpRequestException ex)
        {
            throw new SlideApiException($"Could not reach Slide device at {connection.Host}: {ex.Message}", innerException: ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new SlideApiException($"Timed out talking to Slide device at {connection.Host}.", innerException: ex);
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                throw new SlideApiException("Slide rejected the device code.", response.StatusCode);
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new SlideApiException($"Slide returned {(int)response.StatusCode} {response.ReasonPhrase} for {method}.", response.StatusCode);
            }

            if (typeof(T) == typeof(SlideEmptyResponse))
            {
                return (T)(object)SlideEmptyResponse.Instance;
            }

            var parsed = await response.Content.ReadFromJsonAsync<T>(cancellationToken).ConfigureAwait(false);
            return parsed ?? throw new SlideApiException($"Slide returned an empty/unparseable body for {method}.", response.StatusCode);
        }
    }

    private static Uri BuildUri(string host, string method) => new($"http://{host}/rpc/{method}");

    private sealed class SlideEmptyResponse
    {
        public static readonly SlideEmptyResponse Instance = new();
    }
}
