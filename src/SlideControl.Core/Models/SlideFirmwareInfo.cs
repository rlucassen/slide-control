using System.Text.Json.Serialization;

namespace SlideControl.Core.Models;

/// <summary>
/// Strongly-typed view of the JSON body returned by <c>POST /rpc/Slide.GetFirmware</c>.
/// Undocumented — no official spec exists for it; found via the firmware's own
/// Mongoose RPC.List/RPC.Describe introspection, same story as
/// <see cref="SlideMotorConfig"/>. See <c>openapi.yaml</c> at the repo root.
/// </summary>
public sealed class SlideFirmwareInfo
{
    [JsonPropertyName("slide_id")]
    public string? SlideId { get; init; }

    [JsonPropertyName("mac")]
    public string? Mac { get; init; }

    [JsonPropertyName("firmware_version")]
    public string? FirmwareVersion { get; init; }
}
