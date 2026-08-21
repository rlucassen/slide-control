using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Threading.Channels;
using SlideControl.Core.Http;
using SlideControl.Core.Models;

namespace SlideControl.Core.Scanning;

/// <inheritdoc cref="INetworkScanner"/>
public sealed class NetworkScanner : INetworkScanner
{
    /// <summary>How long a single host gets to answer before it's counted as "not there".</summary>
    private static readonly TimeSpan PerHostTimeout = TimeSpan.FromMilliseconds(750);

    /// <summary>How many hosts get probed at once. Deliberately conservative — this runs on a NAS, not a workstation.</summary>
    private const int MaxParallelism = 32;

    private readonly ISlideClient _slideClient;

    public NetworkScanner(ISlideClient slideClient)
    {
        _slideClient = slideClient;
    }

    /// <summary>
    /// Interface name prefixes for container/VM bridge networks. With
    /// <c>network_mode: host</c> this app sees every interface on the NAS, not just
    /// its own - and a NAS running many Docker Compose stacks can easily have dozens
    /// of <c>br-*</c> bridges (one per project) alongside <c>docker0</c>. A Slide is
    /// never reachable on any of them, so they'd only clutter the suggested-range
    /// list with subnets that will always come back empty.
    /// </summary>
    private static readonly string[] VirtualBridgePrefixes =
    [
        "docker", "br-", "veth", "lxcbr", "lxdbr", "virbr", "cni", "flannel", "podman",
    ];

    public IReadOnlyList<string> GetLocalSubnets()
    {
        var subnets = new List<string>();

        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
            {
                continue;
            }

            if (VirtualBridgePrefixes.Any(prefix => nic.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            foreach (var unicast in nic.GetIPProperties().UnicastAddresses)
            {
                if (unicast.Address.AddressFamily != AddressFamily.InterNetwork)
                {
                    continue;
                }

                var prefixLength = unicast.PrefixLength;
                if (prefixLength is <= 0 or > 32)
                {
                    continue;
                }

                var networkAddress = ApplyMask(unicast.Address, prefixLength);
                var cidr = $"{networkAddress}/{prefixLength}";
                if (!subnets.Contains(cidr))
                {
                    subnets.Add(cidr);
                }
            }
        }

        return subnets;
    }

    public async IAsyncEnumerable<DiscoveredDevice> ScanAsync(string cidr, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (!CidrRange.TryParse(cidr, out var network, out var prefixLength))
        {
            throw new ArgumentException($"'{cidr}' is not a valid IPv4 CIDR range, e.g. 192.168.1.0/24.", nameof(cidr));
        }

        var hosts = CidrRange.EnumerateHosts(network, prefixLength).Select(ip => ip.ToString()).ToList();

        var channel = Channel.CreateUnbounded<DiscoveredDevice>();
        using var semaphore = new SemaphoreSlim(MaxParallelism);

        _ = RunScanAsync(hosts, semaphore, channel, cancellationToken);

        await foreach (var device in channel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
        {
            yield return device;
        }
    }

    private async Task RunScanAsync(List<string> hosts, SemaphoreSlim semaphore, Channel<DiscoveredDevice> channel, CancellationToken cancellationToken)
    {
        try
        {
            var tasks = hosts.Select(host => ProbeOneAsync(host, semaphore, channel, cancellationToken));
            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
        finally
        {
            channel.Writer.TryComplete();
        }
    }

    private async Task ProbeOneAsync(string host, SemaphoreSlim semaphore, Channel<DiscoveredDevice> channel, CancellationToken cancellationToken)
    {
        await semaphore.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(PerHostTimeout);

            bool looksLikeSlide;
            try
            {
                looksLikeSlide = await _slideClient.ProbeAsync(host, timeoutCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return; // per-host timeout, not a real cancellation - just means nothing is there
            }

            if (looksLikeSlide)
            {
                await channel.Writer.WriteAsync(new DiscoveredDevice(host), cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            semaphore.Release();
        }
    }

    private static System.Net.IPAddress ApplyMask(System.Net.IPAddress address, int prefixLength)
    {
        var bytes = address.GetAddressBytes();
        var maskBytes = new byte[4];

        for (var i = 0; i < 4; i++)
        {
            var bitsForByte = Math.Clamp(prefixLength - (i * 8), 0, 8);
            maskBytes[i] = bitsForByte == 0 ? (byte)0 : (byte)(0xFF << (8 - bitsForByte));
            bytes[i] = (byte)(bytes[i] & maskBytes[i]);
        }

        return new System.Net.IPAddress(bytes);
    }
}
