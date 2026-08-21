using SlideControl.Core.Models;

namespace SlideControl.Core.Persistence;

/// <summary>
/// Persists paired devices. Implementations are responsible for keeping
/// <see cref="SlideDevice.DeviceCode"/> encrypted at rest — callers only ever see
/// (and provide) the plaintext code.
/// </summary>
public interface ISlideDeviceRepository
{
    Task<IReadOnlyList<SlideDevice>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<SlideDevice?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>True if a device with this host is already paired (hosts are unique).</summary>
    Task<bool> ExistsByHostAsync(string host, CancellationToken cancellationToken = default);

    Task AddAsync(SlideDevice device, CancellationToken cancellationToken = default);

    Task UpdateAsync(SlideDevice device, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
