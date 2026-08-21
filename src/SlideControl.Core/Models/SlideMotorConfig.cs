using System.Text.Json.Serialization;

namespace SlideControl.Core.Models;

/// <summary>
/// Strongly-typed view of the JSON body returned by <c>POST /rpc/Slide.Get.Motor</c>
/// — the device's currently configured motor strength. Undocumented — no official
/// spec exists for it; found by calling the firmware's built-in Mongoose RPC
/// introspection methods (<c>POST /rpc/RPC.List</c> to enumerate every handler the
/// firmware registers, <c>POST /rpc/RPC.Describe</c> to get each one's argument
/// shape) directly against a real device. See <c>openapi.yaml</c> at the repo root
/// for every endpoint found this way. Not guaranteed to exist on every firmware
/// version — callers should treat a failure here as "not available on this
/// device", not a hard error.
/// </summary>
public sealed class SlideMotorConfig
{
    /// <summary>
    /// Ceiling for <see cref="MaxCurrent"/>/<c>maxcurrent</c> that
    /// <see cref="Http.ISlideClient.SetMotorConfigAsync"/> enforces before ever
    /// sending a request. Innovation in Motion has never published a rated max for
    /// these motors, so this is this project's own conservative "do not exceed"
    /// ceiling, application-side rather than firmware-enforced. Matches the app's
    /// own "Strong" motor preset.
    /// </summary>
    public const int MaxAllowedCurrent = 1500;

    /// <summary>
    /// Ceiling for <see cref="CalibCurrent"/>/<c>calib_current</c>. Same provenance
    /// as <see cref="MaxAllowedCurrent"/>.
    /// </summary>
    public const int MaxAllowedCalibCurrent = 1450;

    [JsonPropertyName("maxcurrent")]
    public int? MaxCurrent { get; init; }

    [JsonPropertyName("calib_current")]
    public int? CalibCurrent { get; init; }
}
