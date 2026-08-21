using SlideControl.Core.Models;

namespace SlideControl.Core.Scanning;

public interface INetworkScanner
{
    /// <summary>
    /// Best-effort list of CIDR ranges for the container's own local IPv4 networks
    /// (only meaningful when running with host networking — see README). Used to
    /// pre-fill the scan form; always overridable by the user, and never required —
    /// devices can also be added manually by IP.
    /// </summary>
    IReadOnlyList<string> GetLocalSubnets();

    /// <summary>
    /// Probes every host in <paramref name="cidr"/> on port 80 and reports ones that
    /// look like a Slide device, as they're found (not batched at the end) so the UI
    /// can show progress. Throws <see cref="ArgumentException"/> for a range too
    /// large to scan (see <see cref="CidrRange.MaxHosts"/>).
    /// </summary>
    IAsyncEnumerable<DiscoveredDevice> ScanAsync(string cidr, CancellationToken cancellationToken = default);
}
