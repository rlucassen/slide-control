using Microsoft.Extensions.DependencyInjection;
using SlideControl.Core.Http;
using SlideControl.Core.Polling;
using SlideControl.Core.Scanning;

namespace SlideControl.Core;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers the Slide HTTP client (with digest auth), scanner, and background poller.</summary>
    public static IServiceCollection AddSlideCore(this IServiceCollection services, Action<SlidePollingOptions>? configurePolling = null)
    {
        services.AddTransient<DigestAuthHandler>();

        services.AddHttpClient(SlideHttpClientName.Value, client =>
            {
                // Slide's calibrate/move calls return promptly (motion happens
                // asynchronously on the device), so a generous-but-bounded timeout is
                // enough for every call except scanning, which uses its own much
                // shorter per-host timeout (see NetworkScanner) instead of this one.
                client.Timeout = TimeSpan.FromSeconds(10);
            })
            .AddHttpMessageHandler<DigestAuthHandler>();

        services.AddSingleton<ISlideClient, SlideClient>();
        services.AddSingleton<INetworkScanner, NetworkScanner>();

        services.Configure<SlidePollingOptions>(options => configurePolling?.Invoke(options));
        services.AddSingleton<SlidePollingService>();
        services.AddHostedService(sp => sp.GetRequiredService<SlidePollingService>());

        return services;
    }
}
