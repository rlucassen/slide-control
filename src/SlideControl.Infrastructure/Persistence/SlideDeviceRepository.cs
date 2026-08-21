using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using SlideControl.Core.Models;
using SlideControl.Core.Persistence;

namespace SlideControl.Infrastructure.Persistence;

/// <inheritdoc cref="ISlideDeviceRepository"/>
public sealed class SlideDeviceRepository : ISlideDeviceRepository
{
    /// <summary>
    /// Protector purpose string — part of the encrypted payload's key derivation.
    /// Never change this for an existing deployment; it would make every stored
    /// device code unrecoverable (see <see cref="Unprotect"/>).
    /// </summary>
    private const string ProtectorPurpose = "SlideControl.DeviceCode.v1";

    private readonly IDbContextFactory<SlideDbContext> _dbContextFactory;
    private readonly IDataProtector _protector;

    public SlideDeviceRepository(IDbContextFactory<SlideDbContext> dbContextFactory, IDataProtectionProvider dataProtectionProvider)
    {
        _dbContextFactory = dbContextFactory;
        _protector = dataProtectionProvider.CreateProtector(ProtectorPurpose);
    }

    public async Task<IReadOnlyList<SlideDevice>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entities = await db.Devices.AsNoTracking().OrderBy(e => e.Name).ToListAsync(cancellationToken).ConfigureAwait(false);
        return entities.Select(ToDomain).ToList();
    }

    public async Task<SlideDevice?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entity = await db.Devices.AsNoTracking().FirstOrDefaultAsync(e => e.Id == id, cancellationToken).ConfigureAwait(false);
        return entity is null ? null : ToDomain(entity);
    }

    public async Task<bool> ExistsByHostAsync(string host, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        return await db.Devices.AnyAsync(e => e.Host == host, cancellationToken).ConfigureAwait(false);
    }

    public async Task AddAsync(SlideDevice device, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        db.Devices.Add(ToEntity(device));
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task UpdateAsync(SlideDevice device, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entity = await db.Devices.FirstOrDefaultAsync(e => e.Id == device.Id, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Device {device.Id} not found.");
        Apply(device, entity);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        var entity = await db.Devices.FirstOrDefaultAsync(e => e.Id == id, cancellationToken).ConfigureAwait(false);
        if (entity is not null)
        {
            db.Devices.Remove(entity);
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    private SlideDevice ToDomain(SlideDeviceEntity entity) => new()
    {
        Id = entity.Id,
        Name = entity.Name,
        Host = entity.Host,
        DeviceCode = Unprotect(entity.EncryptedDeviceCode),
        MacAddress = entity.MacAddress,
        BoardRevision = entity.BoardRevision,
        CurtainType = entity.CurtainType,
        LastKnownPosition = entity.LastKnownPosition,
        LastKnownTouchGo = entity.LastKnownTouchGo,
        LastSeenUtc = entity.LastSeenUtc,
        LastPollSucceeded = entity.LastPollSucceeded,
        LastError = entity.LastError,
        CreatedUtc = entity.CreatedUtc,
    };

    private SlideDeviceEntity ToEntity(SlideDevice device)
    {
        var entity = new SlideDeviceEntity
        {
            Id = device.Id == Guid.Empty ? Guid.NewGuid() : device.Id,
            CreatedUtc = device.CreatedUtc == default ? DateTimeOffset.UtcNow : device.CreatedUtc,
        };
        Apply(device, entity);
        return entity;
    }

    private void Apply(SlideDevice device, SlideDeviceEntity entity)
    {
        entity.Name = device.Name;
        entity.Host = device.Host;
        entity.EncryptedDeviceCode = _protector.Protect(device.DeviceCode);
        entity.MacAddress = device.MacAddress;
        entity.BoardRevision = device.BoardRevision;
        entity.CurtainType = device.CurtainType;
        entity.LastKnownPosition = device.LastKnownPosition;
        entity.LastKnownTouchGo = device.LastKnownTouchGo;
        entity.LastSeenUtc = device.LastSeenUtc;
        entity.LastPollSucceeded = device.LastPollSucceeded;
        entity.LastError = device.LastError;
    }

    private string Unprotect(string encrypted)
    {
        try
        {
            return _protector.Unprotect(encrypted);
        }
        catch (CryptographicException)
        {
            // Key ring lost or rotated incompatibly (e.g. /data/keys wasn't persisted
            // across a redeploy) - surface as an empty code rather than crashing the
            // whole device list. The UI flags a device in this state as needing to be
            // re-paired instead of failing to load entirely.
            return string.Empty;
        }
    }
}
