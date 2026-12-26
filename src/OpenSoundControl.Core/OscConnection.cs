using System.Buffers;
using System.Buffers.Binary;
using System.Globalization;
using System.IO.Pipelines;
using System.Net.Sockets;
using System.Runtime.CompilerServices;

namespace OpenSoundControl.Core;

/// <summary>
/// Sends and receives OSC packets over a stream: a TCP connection, a serial port or a file. Several callers may send at
/// once; one reads.
/// </summary>
public sealed class OscConnection : IAsyncDisposable
{
    /// <summary>The largest packet accepted unless another limit is given.</summary>
    public const int DefaultMaxPacketBytes = 1024 * 1024;

    private readonly Stream _stream;
    private readonly OscStreamFraming _framing;
    private readonly int _maxPacketBytes;
    private readonly PipeReader _reader;
    private readonly SemaphoreSlim _sending = new(1, 1);

    /// <summary>Initializes a new instance of the <see cref="OscConnection"/> class.</summary>
    /// <param name="stream">The stream; it is disposed together with this object.</param>
    /// <param name="framing">How the other side tells packets apart.</param>
    /// <param name="maxPacketBytes">The largest packet accepted.</param>
    public OscConnection(
        Stream stream,
        OscStreamFraming framing = OscStreamFraming.Slip,
        int maxPacketBytes = DefaultMaxPacketBytes
    )
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxPacketBytes);
        _stream = stream;
        _framing = framing;
        _maxPacketBytes = maxPacketBytes;
        _reader = PipeReader.Create(stream, new StreamPipeReaderOptions(leaveOpen: true));
    }

    /// <summary>Connects to an OSC server over TCP.</summary>
    /// <param name="host">The host name or address.</param>
    /// <param name="port">The port.</param>
    /// <param name="framing">How the server tells packets apart.</param>
    /// <param name="ct">Cancels the attempt.</param>
    /// <returns>The connection.</returns>
    public static async Task<OscConnection> ConnectTcpAsync(
        string host,
        int port,
        OscStreamFraming framing = OscStreamFraming.Slip,
        CancellationToken ct = default
    )
    {
        Socket socket = new(SocketType.Stream, ProtocolType.Tcp);
        try
        {
            await socket.ConnectAsync(host, port, ct).ConfigureAwait(false);
        }
        catch
        {
            socket.Dispose();
            throw;
        }

        return FromSocket(socket, framing);
    }

    /// <summary>Sends a message or bundle.</summary>
    /// <param name="packet">The packet.</param>
    /// <param name="ct">Cancels the send. A send cancelled half way leaves the stream unusable.</param>
    /// <returns>When it is written.</returns>
    public async ValueTask SendAsync(OscPacket packet, CancellationToken ct = default)
    {
        int size = OscCodec.GetSize(packet);
        // SLIP at its longest escapes every byte, and has an END on either side.
        byte[] frame = ArrayPool<byte>.Shared.Rent(
            _framing is OscStreamFraming.Slip ? (size * 2) + 2 : size + sizeof(int)
        );
        try
        {
            int length =
                _framing is OscStreamFraming.Slip
                    ? Slip.Write(OscCodec.Encode(packet), frame)
                    : WriteWithLength(packet, size, frame);
            await _sending.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                await _stream.WriteAsync(frame.AsMemory(0, length), ct).ConfigureAwait(false);
                await _stream.FlushAsync(ct).ConfigureAwait(false);
            }
            finally
            {
                _ = _sending.Release();
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(frame);
        }
    }

    /// <summary>Sends a typed protocol message.</summary>
    /// <typeparam name="TMessage">The message type.</typeparam>
    /// <param name="message">The message.</param>
    /// <param name="ct">Cancels the send. A send cancelled half way leaves the stream unusable.</param>
    /// <returns>When it is written.</returns>
    public ValueTask SendAsync<TMessage>(TMessage message, CancellationToken ct = default)
        where TMessage : IOscMessage<TMessage>
    {
        ArgumentNullException.ThrowIfNull(message);
        return SendAsync(message.ToOsc(), ct);
    }

    /// <summary>Every packet received, until the other side ends the stream. Unreadable packets are left out.</summary>
    /// <param name="ct">Cancels the reading.</param>
    /// <returns>The packets.</returns>
    /// <exception cref="InvalidDataException">A packet is larger than accepted, or its size is negative.</exception>
    public async IAsyncEnumerable<OscPacket> ReadAllAsync(
        [EnumeratorCancellation] CancellationToken ct = default
    )
    {
        while (true)
        {
            ReadResult result = await _reader.ReadAsync(ct).ConfigureAwait(false);
            ReadOnlySequence<byte> rest = result.Buffer;
            while (TryTakeFrame(ref rest, out byte[] frame))
            {
                if (OscCodec.TryDecode(frame, out OscPacket? packet))
                {
                    yield return packet;
                }
            }

            _reader.AdvanceTo(rest.Start, rest.End);
            if (result.IsCompleted)
            {
                yield break;
            }
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await _reader.CompleteAsync().ConfigureAwait(false);
        await _stream.DisposeAsync().ConfigureAwait(false);
        _sending.Dispose();
    }

    internal static OscConnection FromSocket(Socket socket, OscStreamFraming framing)
    {
        // Control messages are small and wanted at once; collecting them into segments only delays them.
        socket.NoDelay = true;
        return new OscConnection(new NetworkStream(socket, ownsSocket: true), framing);
    }

    private static int WriteWithLength(OscPacket packet, int size, Span<byte> frame)
    {
        BinaryPrimitives.WriteInt32BigEndian(frame, size);
        return sizeof(int) + OscCodec.Encode(packet, frame[sizeof(int)..]);
    }

    private bool TryTakeFrame(ref ReadOnlySequence<byte> rest, out byte[] frame) =>
        _framing is OscStreamFraming.Slip
            ? Slip.TryRead(ref rest, _maxPacketBytes, out frame)
            : TryTakeSized(ref rest, out frame);

    private bool TryTakeSized(ref ReadOnlySequence<byte> rest, out byte[] frame)
    {
        frame = [];
        SequenceReader<byte> reader = new(rest);
        if (!reader.TryReadBigEndian(out int size))
        {
            return false;
        }

        if (size < 0 || size > _maxPacketBytes)
        {
            throw new InvalidDataException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"An OSC packet of {size} bytes arrived; at most {_maxPacketBytes} are accepted."
                )
            );
        }

        if (!reader.TryReadExact(size, out ReadOnlySequence<byte> packet))
        {
            return false;
        }

        frame = packet.ToArray();
        rest = reader.UnreadSequence;
        return true;
    }
}
