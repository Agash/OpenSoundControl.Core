using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;

namespace OpenSoundControl.Core;

/// <summary>Accepts OSC connections over TCP on one port, on loopback unless another address is given.</summary>
public sealed class OscTcpListener : IDisposable
{
    private readonly TcpListener _listener;
    private readonly OscStreamFraming _framing;

    /// <summary>Initializes a new instance of the <see cref="OscTcpListener"/> class and opens its port.</summary>
    /// <param name="port">The port; 0 picks a free one.</param>
    /// <param name="bind">The local address; loopback by default, so nothing listens beyond this machine unasked.</param>
    /// <param name="framing">How clients tell packets apart.</param>
    public OscTcpListener(
        int port,
        IPAddress? bind = null,
        OscStreamFraming framing = OscStreamFraming.Slip
    )
    {
        _framing = framing;
        _listener = new TcpListener(bind ?? IPAddress.Loopback, port);
        _listener.Start();
        Port = _listener.LocalEndpoint is IPEndPoint bound ? bound.Port : port;
    }

    /// <summary>Gets the port it listens on.</summary>
    public int Port { get; }

    /// <summary>Every connection made, until cancelled. The caller disposes each.</summary>
    /// <param name="ct">Ends the accepting.</param>
    /// <returns>The connections.</returns>
    public async IAsyncEnumerable<OscConnection> AcceptAllAsync(
        [EnumeratorCancellation] CancellationToken ct = default
    )
    {
        while (!ct.IsCancellationRequested)
        {
            Socket socket;
            try
            {
                socket = await _listener.AcceptSocketAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                // Deliberately not logged: this is how the caller ends the accepting.
                yield break;
            }

            yield return OscConnection.FromSocket(socket, _framing);
        }
    }

    /// <inheritdoc/>
    public void Dispose() => _listener.Dispose();
}
