using System.Text.Json;
using System.Text.Json.Serialization;

namespace SlideControl.Core.Models;

/// <summary>
/// Strongly-typed view of the JSON body returned by <c>POST /rpc/Slide.GetInfo</c>.
/// The field names below are the ones documented by the open-source Slide
/// integrations (goslide-api, node-red-contrib-slide); the device firmware isn't
/// officially specified, so <see cref="AdditionalProperties"/> captures anything
/// present in the response that isn't mapped to a named property above, so the UI
/// can still show it (and nothing gets silently dropped as firmware evolves).
/// </summary>
public sealed class SlideInfo
{
    [JsonPropertyName("slide_id")]
    public string? SlideId { get; init; }

    [JsonPropertyName("mac")]
    public string? Mac { get; init; }

    [JsonPropertyName("device_name")]
    public string? DeviceName { get; init; }

    [JsonPropertyName("zone_name")]
    public string? ZoneName { get; init; }

    [JsonPropertyName("board_rev")]
    public int? BoardRevision { get; init; }

    [JsonPropertyName("curtain_type")]
    public int? CurtainType { get; init; }

    /// <summary>Current position: 0.0 = fully open, 1.0 = fully closed.</summary>
    [JsonPropertyName("pos")]
    public double? Position { get; init; }

    [JsonPropertyName("touch_go")]
    public bool? TouchGo { get; init; }

    [JsonPropertyName("calib_time")]
    public long? CalibrationTimeMs { get; init; }

    [JsonPropertyName("wifi_rssi")]
    public int? WifiRssi { get; init; }

    [JsonPropertyName("fw_id")]
    public string? FirmwareId { get; init; }

    [JsonPropertyName("mcu_fwver")]
    public string? McuFirmwareVersion { get; init; }

    [JsonPropertyName("upd_pending")]
    public bool? UpdatePending { get; init; }

    /// <summary>
    /// Anything the device returned that isn't one of the named fields above.
    /// Powers the "raw" panel in the device-detail page so newer firmware fields
    /// show up without a code change.
    /// </summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? AdditionalProperties { get; init; }
}
