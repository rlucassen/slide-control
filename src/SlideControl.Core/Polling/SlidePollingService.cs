using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SlideControl.Core.Http;
using SlideControl.Core.Persistence;

namespace SlideControl.Core.Polling;

public sealed class SlidePollingOptions
{
    /// <summary>How often every paired device gets a GetInfo refresh.</summary>
    public TimeSpan Interval { get; set; } = TimeSpan.FromSeconds(30);
}

/// <summary>
/// Periodically refreshes every paired device's last-known state via GetInfo and
/// persists it, so the dashboard has something to show without every page view
/// needing to hit the network, and raises <see cref="DeviceUpdated"/> so the Blazor
/// UI can push live updates to connected circuits.
/// </summary>
public sealed class SlidePollingService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly SlidePollingOptions _options;
    private readonly ILogger<SlidePollingService> _logger;

    public SlidePollingService(
        IServiceScopeFactory scopeFactory,
        IOptions<SlidePollingOptions> options,
        ILogger<SlidePollingService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>Raised after each device's state is refreshed (success or failure).</summary>
    public event Action? DeviceUpdated;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(_options.Interval);

        do
        {
            await PollOnceAsync(stoppingToken).ConfigureAwait(false);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    private async Task PollOnceAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<ISlideDeviceRepository>();
        var slideClient = scope.ServiceProvider.GetRequiredService<ISlideClient>();

        IReadOnlyList<Core.Models.SlideDevice> devices;
        try
        {
            devices = await repository.GetAllAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not load paired devices for polling.");
            return;
        }

        var anyUpdated = false;

        foreach (var device in devices)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var info = await slideClient.GetInfoAsync(device.ToConnection(), cancellationToken).ConfigureAwait(false);
                device.LastKnownPosition = info.Position;
                device.LastKnownTouchGo = info.TouchGo;
                device.LastPollSucceeded = true;
                device.LastError = null;
                device.LastSeenUtc = DateTimeOffset.UtcNow;
            }
            catch (SlideApiException ex)
            {
                device.LastPollSucceeded = false;
                device.LastError = ex.Message;
                _logger.LogWarning("Polling {DeviceName} ({Host}) failed: {Message}", device.Name, device.Host, ex.Message);
            }

            try
            {
                await repository.UpdateAsync(device, cancellationToken).ConfigureAwait(false);
                anyUpdated = true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Could not save polled state for {DeviceName} ({Host}).", device.Name, device.Host);
            }
        }

        if (anyUpdated)
        {
            DeviceUpdated?.Invoke();
        }
    }
}
