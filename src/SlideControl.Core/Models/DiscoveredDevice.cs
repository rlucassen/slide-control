namespace SlideControl.Core.Models;

/// <summary>
/// A host found by <see cref="Scanning.INetworkScanner"/> that challenged
/// <c>POST /rpc/Slide.GetInfo</c> with HTTP Digest — the signature of a Slide with
/// the local API enabled. A device code is still needed to pair it.
/// </summary>
/// <param name="Host">IP address that responded.</param>
public sealed record DiscoveredDevice(string Host);
