using System.Text.Json.Serialization;

namespace SlideControl.Core.Models;

/// <summary>
/// Strongly-typed view of the JSON body returned by <c>POST /rpc/Slide.Get.Location</c>
/// — the device's configured home coordinates (used for sunrise/sunset-based
/// automations). Undocumented, found the same way as <see cref="SlideMotorConfig"/>.
/// </summary>
public sealed class SlideLocation
{
    [JsonPropertyName("latitude")]
    public double? Latitude { get; init; }

    [JsonPropertyName("longitude")]
    public double? Longitude { get; init; }
}
