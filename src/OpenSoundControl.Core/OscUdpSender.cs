using System.Buffers;
using System.Net;
using System.Net.Sockets;

namespace OpenSoundControl.Core;

/// <summary>
/// Sends OSC over UDP to one target, which may be a broadcast or multicast address. Its methods may be called from
/// several threads at once.
/// </summary>
/// <param name="target">Where to send. A <see cref="DnsEndPoint"/>'s name is looked up when something is sent first.</param>
/// <param name="maxDatagramBytes">The largest datagram that <see cref="SendBundleAsync"/> packs messages into.</param>
public sealed class OscUdpSender(
    EndPoint target,
    int maxDatagramBytes = OscUdpSender.DefaultMaxDatagramBytes
) : IDisposable
{
    /// <summary>What fits one Ethernet frame: 1500 bytes less the headers of IPv6 (40) and UDP (8).</summary>
    public const int DefaultMaxDatagramBytes = 1452;

    private readonly int _maxDatagramBytes =
        maxDatagramBytes >= 64
            ? maxDatagramBytes
            : throw new ArgumentOutOfRangeException(
                nameof(maxDatagramBytes),
                maxDatagramBytes,
                "A datagram holds at least 64 bytes."
            );
    private readonly SemaphoreSlim _opening = new(1, 1);
    private volatile Opened? _opened;

    /// <summary>Gets where the sender sends.</summary>
    public EndPoint Target { get; } =
        target is IPEndPoint or DnsEndPoint
            ? target
            : throw new ArgumentException(
                "OSC over UDP needs an IP address or a host name.",
                nameof(target)
            );

    /// <summary>A sender to a host name or address.</summary>
    /// <param name="host">The host name or address.</param>
    /// <param name="port">The port.</param>
    /// <returns>The sender.</returns>
    public static OscUdpSender Create(string host, int port)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        return new(
            IPAddress.TryParse(host, out IPAddress? address)
                ? new IPEndPoint(address, port)
                : new DnsEndPoint(host, port)
        );
    }

    /// <summary>Sends a message or bundle as one datagram.</summary>
    /// <param name="packet">The packet.</param>
    /// <param name="ct">Cancels the send.</param>
    /// <returns>When it is sent.</returns>
    public async ValueTask SendAsync(OscPacket packet, CancellationToken ct = default)
    {
        int size = OscCodec.GetSize(packet);
        byte[] buffer = ArrayPool<byte>.Shared.Rent(size);
        try
        {
            _ = OscCodec.Encode(packet, buffer);
            Opened opened = _opened ?? await OpenAsync(ct).ConfigureAwait(false);
            _ = await opened
                .Socket.SendToAsync(buffer.AsMemory(0, size), SocketFlags.None, opened.Address, ct)
                .ConfigureAwait(false);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>Sends a typed protocol message.</summary>
    /// <typeparam name="TMessage">The message type.</typeparam>
    /// <param name="message">The message.</param>
    /// <param name="ct">Cancels the send.</param>
    /// <returns>When it is sent.</returns>
    public ValueTask SendAsync<TMessage>(TMessage message, CancellationToken ct = default)
        where TMessage : IOscMessage<TMessage>
    {
        ArgumentNullException.ThrowIfNull(message);
        return SendAsync(message.ToOsc(), ct);
    }

    /// <summary>Sends messages as bundles, as few as fit the datagram size, in order.</summary>
    /// <param name="messages">The messages.</param>
    /// <param name="timeTag">When they apply; <see cref="OscTimeTag.Immediately"/> when none is given.</param>
    /// <param name="ct">Cancels the send.</param>
    /// <returns>When they are sent.</returns>
    public async ValueTask SendBundleAsync(
        IEnumerable<OscMessage> messages,
        OscTimeTag? timeTag = null,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(messages);
        OscTimeTag time = timeTag ?? OscTimeTag.Immediately;
        List<OscPacket> bundle = [];
        int size = OscFormat.BundleHeaderSize;
        foreach (OscMessage message in messages)
        {
            int length = sizeof(int) + OscCodec.GetSize(message);
            if (bundle.Count > 0 && size + length > _maxDatagramBytes)
            {
                await SendAsync(new OscBundle(time, [.. bundle]), ct).ConfigureAwait(false);
                bundle.Clear();
                size = OscFormat.BundleHeaderSize;
            }

            bundle.Add(message);
            size += length;
        }

        if (bundle.Count > 0)
        {
            await SendAsync(new OscBundle(time, [.. bundle]), ct).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _opened?.Socket.Dispose();
        _opening.Dispose();
    }

    private static async Task<IPEndPoint> ResolveAsync(EndPoint target, CancellationToken ct)
    {
        if (target is not DnsEndPoint named)
        {
            return (IPEndPoint)target;
        }

        IPAddress[] addresses = await Dns.GetHostAddressesAsync(named.Host, ct)
            .ConfigureAwait(false);
        // "localhost" is ::1 first on Windows, while OSC applications listen on 127.0.0.1.
        IPAddress address = addresses.FirstOrDefault(static address =>
            address.Equals(IPAddress.Loopback)
        )
            ?? addresses.FirstOrDefault()
            ?? throw new SocketException((int)SocketError.HostNotFound);
        return new IPEndPoint(address, named.Port);
    }

    // The socket is not connected: a connected one fails the next send when nobody listens yet (udp(7) on Linux), and
    // that message would be lost.
    private async Task<Opened> OpenAsync(CancellationToken ct)
    {
        await _opening.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_opened is { } opened)
            {
                return opened;
            }

            IPEndPoint address = await ResolveAsync(Target, ct).ConfigureAwait(false);
            Socket socket = new(address.AddressFamily, SocketType.Dgram, ProtocolType.Udp)
            {
                EnableBroadcast = address.AddressFamily is AddressFamily.InterNetwork,
            };
            return _opened = new(socket, address.Serialize());
        }
        finally
        {
            _ = _opening.Release();
        }
    }

    private sealed record Opened(Socket Socket, SocketAddress Address);
}
