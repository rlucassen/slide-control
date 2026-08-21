using System.Text.Json.Serialization;

namespace SlideControl.Core.Models;

/// <summary>
/// Strongly-typed view of (the parts we care about of) the JSON body returned by
/// <c>POST /rpc/Sys.GetInfo</c> — low-level firmware/system diagnostics, including
/// the network the device is currently connected to under <c>wifi.ssid</c>. Same
/// story as <see cref="SlideMotorConfig"/>: undocumented, found via the firmware's
/// own Mongoose RPC.List/RPC.Describe introspection rather than published docs, and
/// not guaranteed to exist on every firmware version.
/// </summary>
public sealed class SlideSystemInfo
{
    [JsonPropertyName("fw_version")]
    public string? FirmwareVersion { get; init; }

    [JsonPropertyName("wifi")]
    public SlideWifiStatus? Wifi { get; init; }
}

public sealed class SlideWifiStatus
{
    [JsonPropertyName("ssid")]
    public string? Ssid { get; init; }

    [JsonPropertyName("status")]
    public string? Status { get; init; }

    [JsonPropertyName("sta_ip")]
    public string? StationIpAddress { get; init; }
}
