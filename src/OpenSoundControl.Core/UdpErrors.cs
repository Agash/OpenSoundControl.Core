using System.Net.Sockets;

namespace OpenSoundControl.Core;

/// <summary>Keeps answers about closed ports away from UDP sockets.</summary>
internal static class UdpErrors
{
    // SIO_UDP_CONNRESET. While it is on, which is the default on Windows, a datagram to a port nobody listens on makes
    // a later call on the socket fail with ConnectionReset.
    private const int ConnectionReset = unchecked((int)0x9800000C);

    public static void Ignore(Socket socket)
    {
        if (OperatingSystem.IsWindows())
        {
            _ = socket.IOControl(ConnectionReset, [0, 0, 0, 0], optionOutValue: null);
        }
    }
}
