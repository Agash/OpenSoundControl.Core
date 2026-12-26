using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace OpenSoundControl.Core;

/// <summary>Receives OSC over UDP on one port, on loopback unless another address is given.</summary>
public sealed partial class OscUdpReceiver : IDisposable
{
    private readonly Socket _socket;
    private readonly ILogger _logger;
    private volatile bool _isDisposed;

    /// <summary>Initializes a new instance of the <see cref="OscUdpReceiver"/> class and opens its port.</summary>
    /// <param name="port">The port; 0 picks a free one.</param>
    /// <param name="bind">
    /// The local address; loopback by default, so nothing listens beyond this machine unasked.
    /// <see cref="IPAddress.IPv6Any"/> takes IPv4 as well.
    /// </param>
    /// <param name="logger">Where unreadable datagrams and failing handlers are logged.</param>
    public OscUdpReceiver(int port, IPAddress? bind = null, ILogger<OscUdpReceiver>? logger = null)
    {
        IPEndPoint address = new(bind ?? IPAddress.Loopback, port);
        _logger = logger ?? NullLogger<OscUdpReceiver>.Instance;
        _socket = new Socket(address.AddressFamily, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            if (address.Address.Equals(IPAddress.IPv6Any))
            {
                _socket.DualMode = true;
            }

            UdpErrors.Ignore(_socket);
            _socket.Bind(address);
        }
        catch
        {
            _socket.Dispose();
            throw;
        }

        Port = _socket.LocalEndPoint is IPEndPoint bound ? bound.Port : port;
    }

    /// <summary>Gets the port it listens on.</summary>
    public int Port { get; }

    /// <summary>Receives what is sent to a multicast group as well.</summary>
    /// <param name="group">The group's address, of the same family as the address the receiver is bound to.</param>
    public void JoinMulticastGroup(IPAddress group)
    {
        ArgumentNullException.ThrowIfNull(group);
        if (group.AddressFamily is AddressFamily.InterNetworkV6)
        {
            _socket.SetSocketOption(
                SocketOptionLevel.IPv6,
                SocketOptionName.AddMembership,
                new IPv6MulticastOption(group)
            );
        }
        else
        {
            _socket.SetSocketOption(
                SocketOptionLevel.IP,
                SocketOptionName.AddMembership,
                new MulticastOption(group)
            );
        }
    }

    /// <summary>Every packet received, until cancelled or disposed.</summary>
    /// <param name="ct">Ends the reading.</param>
    /// <returns>The packets.</returns>
    public async IAsyncEnumerable<OscReceived> ReadAllAsync(
        [EnumeratorCancellation] CancellationToken ct = default
    )
    {
        // The largest datagram UDP can carry.
        byte[] buffer = new byte[ushort.MaxValue];
        IPEndPoint any = new(
            _socket.AddressFamily is AddressFamily.InterNetworkV6
                ? IPAddress.IPv6Any
                : IPAddress.Any,
            0
        );
        while (!ct.IsCancellationRequested)
        {
            SocketReceiveFromResult datagram;
            try
            {
                datagram = await _socket.ReceiveFromAsync(buffer, any, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                // Deliberately not logged: this is how the caller ends the reading.
                yield break;
            }
            catch (Exception ex)
                when (_isDisposed && ex is SocketException or ObjectDisposedException)
            {
                // Deliberately not logged: disposing the receiver ends the reading too.
                yield break;
            }

            var sender = (IPEndPoint)datagram.RemoteEndPoint;
            if (OscCodec.TryDecode(buffer.AsSpan(0, datagram.ReceivedBytes), out OscPacket? packet))
            {
                yield return new OscReceived(packet, sender);
            }
            else
            {
                LogUnreadable(_logger, datagram.ReceivedBytes, sender);
            }
        }
    }

    /// <summary>
    /// Dispatches every packet to a router until cancelled or disposed. A handler that throws is logged, and the next
    /// packet is read.
    /// </summary>
    /// <param name="router">The router.</param>
    /// <param name="ct">Ends the reading.</param>
    /// <returns>When reading ends.</returns>
    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "One failing handler must not stop the port for the others."
    )]
    public async Task RunAsync(OscRouter router, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(router);
        await foreach (OscReceived received in ReadAllAsync(ct).ConfigureAwait(false))
        {
            try
            {
                _ = router.Dispatch(received.Packet);
            }
            catch (Exception ex)
            {
                LogHandlerFailed(_logger, ex, received.Sender);
            }
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _isDisposed = true;
        _socket.Dispose();
    }

    [LoggerMessage(
        EventId = 1,
        Level = LogLevel.Debug,
        Message = "Discarded a datagram of {Size} bytes from {Sender}: it is not a readable OSC packet."
    )]
    private static partial void LogUnreadable(ILogger logger, int size, IPEndPoint sender);

    [LoggerMessage(
        EventId = 2,
        Level = LogLevel.Error,
        Message = "A handler of an OSC packet from {Sender} failed."
    )]
    private static partial void LogHandlerFailed(
        ILogger logger,
        Exception exception,
        IPEndPoint sender
    );
}
