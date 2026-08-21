namespace SlideControl.Core.Models;

/// <summary>
/// A paired Slide device as persisted by the app. <see cref="DeviceCode"/> holds the
/// plaintext code only in memory — <c>SlideControl.Infrastructure</c> encrypts it
/// before it ever reaches storage and decrypts it when loading, so nothing outside
/// the repository layer needs to know that's happening.
/// </summary>
public sealed class SlideDevice
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>User-assigned name, e.g. "Living room curtain".</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>IP address or hostname the device is reachable at.</summary>
    public string Host { get; set; } = string.Empty;

    /// <summary>The 8-character code printed on the device, used as the digest auth password.</summary>
    public string DeviceCode { get; set; } = string.Empty;

    public string? MacAddress { get; set; }
    public int? BoardRevision { get; set; }
    public int? CurtainType { get; set; }

    public double? LastKnownPosition { get; set; }
    public bool? LastKnownTouchGo { get; set; }
    public DateTimeOffset? LastSeenUtc { get; set; }
    public bool LastPollSucceeded { get; set; }
    public string? LastError { get; set; }

    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Convenience accessor for calls into <see cref="ISlideClient"/>.</summary>
    public SlideConnection ToConnection() => new(Host, DeviceCode);
}

/// <summary>Just enough to talk to a device — decoupled from the persisted entity above.</summary>
public sealed record SlideConnection(string Host, string DeviceCode);
