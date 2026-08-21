using System.Net;
using System.Net.Sockets;

namespace SlideControl.Core.Scanning;

/// <summary>Minimal IPv4 CIDR parser/enumerator — no third-party dependency needed for this.</summary>
public static class CidrRange
{
    /// <summary>Scans are rejected above this many candidate hosts so a typo (e.g. "10.0.0.0/8") can't hang the app.</summary>
    public const int MaxHosts = 4096;

    public static bool TryParse(string cidr, out IPAddress network, out int prefixLength)
    {
        network = IPAddress.None;
        prefixLength = 0;

        var parts = cidr.Split('/', 2);
        if (parts.Length != 2)
        {
            return false;
        }

        if (!IPAddress.TryParse(parts[0].Trim(), out var address) || address.AddressFamily != AddressFamily.InterNetwork)
        {
            return false;
        }

        if (!int.TryParse(parts[1].Trim(), out var prefix) || prefix < 0 || prefix > 32)
        {
            return false;
        }

        network = address;
        prefixLength = prefix;
        return true;
    }

    /// <summary>Enumerates usable host addresses in the range (excludes network and broadcast addresses for prefixes &lt; 31).</summary>
    public static IEnumerable<IPAddress> EnumerateHosts(IPAddress network, int prefixLength)
    {
        var hostBits = 32 - prefixLength;
        var totalAddresses = hostBits >= 31 ? uint.MaxValue : (1u << hostBits);

        if (totalAddresses > MaxHosts + 2)
        {
            throw new ArgumentOutOfRangeException(
                nameof(prefixLength),
                $"/{prefixLength} has too many addresses to scan (limit is {MaxHosts}). Use a narrower range, e.g. /22 or smaller.");
        }

        var networkValue = ToUInt32(network);
        var first = prefixLength >= 31 ? 0u : 1u;
        var last = prefixLength >= 31 ? totalAddresses - 1 : totalAddresses - 2;

        for (var offset = first; offset <= last; offset++)
        {
            yield return FromUInt32(networkValue + offset);
        }
    }

    private static uint ToUInt32(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        return ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];
    }

    private static IPAddress FromUInt32(uint value)
    {
        var bytes = new byte[4];
        bytes[0] = (byte)(value >> 24);
        bytes[1] = (byte)(value >> 16);
        bytes[2] = (byte)(value >> 8);
        bytes[3] = (byte)value;
        return new IPAddress(bytes);
    }
}
