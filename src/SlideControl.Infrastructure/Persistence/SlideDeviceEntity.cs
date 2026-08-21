namespace SlideControl.Infrastructure.Persistence;

/// <summary>
/// EF Core storage shape for a paired device. Deliberately separate from
/// <c>SlideControl.Core.Models.SlideDevice</c>: the domain model carries the
/// plaintext device code, this entity only ever carries the encrypted form, and
/// <see cref="SlideDeviceRepository"/> is the only place that converts between them.
/// </summary>
public sealed class SlideDeviceEntity
{
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Host { get; set; } = string.Empty;

    public string EncryptedDeviceCode { get; set; } = string.Empty;

    public string? MacAddress { get; set; }
    public int? BoardRevision { get; set; }
    public int? CurtainType { get; set; }

    public double? LastKnownPosition { get; set; }
    public bool? LastKnownTouchGo { get; set; }
    public DateTimeOffset? LastSeenUtc { get; set; }
    public bool LastPollSucceeded { get; set; }
    public string? LastError { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }
}
