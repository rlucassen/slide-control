using System.Text.Json.Nodes;
using SlideControl.Core.Models;

namespace SlideControl.Core.Http;

/// <summary>
/// Everything the Slide local HTTP API offers, per the documented `/rpc/Slide.*`
/// surface (see the project README for sources — no official docs exist yet).
/// </summary>
public interface ISlideClient
{
    /// <summary>POST /rpc/Slide.GetInfo — full device status.</summary>
    Task<SlideInfo> GetInfoAsync(SlideConnection connection, CancellationToken cancellationToken = default);

    /// <summary>POST /rpc/Slide.SetPos — move to an arbitrary position, 0.0 (open) .. 1.0 (closed).</summary>
    Task SetPositionAsync(SlideConnection connection, double position, CancellationToken cancellationToken = default);

    /// <summary>Convenience wrapper over <see cref="SetPositionAsync"/> for pos 0.</summary>
    Task OpenAsync(SlideConnection connection, CancellationToken cancellationToken = default);

    /// <summary>Convenience wrapper over <see cref="SetPositionAsync"/> for pos 1.</summary>
    Task CloseAsync(SlideConnection connection, CancellationToken cancellationToken = default);

    /// <summary>POST /rpc/Slide.Stop — halt mid-motion.</summary>
    Task StopAsync(SlideConnection connection, CancellationToken cancellationToken = default);

    /// <summary>POST /rpc/Slide.Calibrate — run the limit/motor calibration routine.</summary>
    Task CalibrateAsync(SlideConnection connection, CancellationToken cancellationToken = default);

    /// <summary>
    /// POST /rpc/Slide.TouchGo — toggle touch-go. Note the capitalization: the
    /// reverse-engineered integrations this project cites document this as
    /// <c>Slide.touchGo</c>, but that 404s against current firmware (confirmed via
    /// <c>RPC.List</c>/<c>RPC.Describe</c> introspection against a real device) —
    /// Mongoose RPC method names are case-sensitive, and the registered name is
    /// <c>Slide.TouchGo</c>.
    /// </summary>
    Task SetTouchGoAsync(SlideConnection connection, bool enabled, CancellationToken cancellationToken = default);

    /// <summary>
    /// POST /rpc/Slide.Config.Motor — tune motor strength. Throws
    /// <see cref="ArgumentOutOfRangeException"/> without contacting the device if
    /// <paramref name="maxCurrent"/> exceeds <see cref="Models.SlideMotorConfig.MaxAllowedCurrent"/>
    /// or <paramref name="calibCurrent"/> exceeds <see cref="Models.SlideMotorConfig.MaxAllowedCalibCurrent"/>
    /// — see that type for why those particular ceilings.
    /// </summary>
    Task SetMotorConfigAsync(SlideConnection connection, int maxCurrent, int calibCurrent, CancellationToken cancellationToken = default);

    /// <summary>
    /// POST /rpc/Slide.Config.WiFi — reconfigure the device's Wi-Fi. Destructive if the
    /// SSID/password are wrong: the device can drop off the network entirely. Same
    /// capitalization gotcha as <see cref="SetTouchGoAsync"/>: cited integrations say
    /// <c>Slide.Config.Wifi</c>, current firmware only registers <c>Slide.Config.WiFi</c>.
    /// </summary>
    Task SetWifiAsync(SlideConnection connection, string ssid, string password, CancellationToken cancellationToken = default);

    /// <summary>
    /// POST /rpc/Slide.Get.Motor — the device's currently configured motor strength.
    /// Undocumented (not in any of the reverse-engineered integrations this project's
    /// README cites) — found via the firmware's Mongoose RPC.List/RPC.Describe
    /// introspection. Not guaranteed to exist on every firmware version; callers
    /// should treat a <see cref="SlideApiException"/> here as "not available on this
    /// device" and degrade gracefully rather than surfacing a hard error.
    /// </summary>
    Task<SlideMotorConfig> GetMotorConfigAsync(SlideConnection connection, CancellationToken cancellationToken = default);

    /// <summary>
    /// POST /rpc/Sys.GetInfo — low-level firmware/system diagnostics. Used here only
    /// for the currently-connected Wi-Fi network under <c>wifi.ssid</c>. Same
    /// provenance and same "may not exist everywhere" caveat as
    /// <see cref="GetMotorConfigAsync"/>.
    /// </summary>
    Task<SlideSystemInfo> GetSystemInfoAsync(SlideConnection connection, CancellationToken cancellationToken = default);

    /// <summary>
    /// POST /rpc/Slide.GetFirmware — firmware identification (slide_id/mac/version).
    /// Same provenance and "may not exist everywhere" caveat as
    /// <see cref="GetMotorConfigAsync"/>.
    /// </summary>
    Task<SlideFirmwareInfo> GetFirmwareInfoAsync(SlideConnection connection, CancellationToken cancellationToken = default);

    /// <summary>
    /// POST /rpc/Slide.Get.Location — the device's configured home coordinates. Same
    /// provenance and "may not exist everywhere" caveat as
    /// <see cref="GetMotorConfigAsync"/>.
    /// </summary>
    Task<SlideLocation> GetLocationAsync(SlideConnection connection, CancellationToken cancellationToken = default);

    /// <summary>
    /// POST /rpc/Config.Get — the full Mongoose device config (Wi-Fi, MQTT/cloud,
    /// HomeKit pairing, RPC, OTA, motor tuning, etc.) as raw JSON. This is a generic
    /// Mongoose framework endpoint, not Slide-specific; found the same way as
    /// <see cref="GetMotorConfigAsync"/>, with the same "may not exist everywhere"
    /// caveat. Includes plaintext secrets (Wi-Fi/MQTT passwords, HomeKit pairing
    /// verifier/salt) — callers must redact via <see cref="SlideConfigRedactor"/>
    /// before ever displaying or logging this.
    /// </summary>
    Task<JsonNode> GetFullConfigAsync(SlideConnection connection, CancellationToken cancellationToken = default);

    /// <summary>
    /// Best-effort probe used by network scanning: POSTs GetInfo with no credentials
    /// and reports whether the host looks like a Slide, without needing a device
    /// code. Matches either of two response shapes real devices are known to use:
    /// challenging with HTTP Digest, or answering GetInfo directly with no auth
    /// required at all.
    /// </summary>
    Task<bool> ProbeAsync(string host, CancellationToken cancellationToken = default);
}
