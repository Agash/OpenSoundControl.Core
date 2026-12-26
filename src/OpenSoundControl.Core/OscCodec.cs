using System.Diagnostics.CodeAnalysis;

namespace OpenSoundControl.Core;

/// <summary>
/// Reads and writes OSC packets: OSC 1.0 with all its argument types, which include those OSC 1.1 requires. A message
/// that cannot be read, or has a type tag OSC does not define, is discarded, as OSC 1.0 asks; the rest of its bundle
/// is kept.
/// </summary>
public static class OscCodec
{
    /// <summary>Encodes a packet.</summary>
    /// <param name="packet">The packet.</param>
    /// <returns>Its bytes.</returns>
    public static byte[] Encode(OscPacket packet)
    {
        byte[] bytes = new byte[GetSize(packet)];
        _ = Encode(packet, bytes);
        return bytes;
    }

    /// <summary>Encodes a packet into a buffer.</summary>
    /// <param name="packet">The packet.</param>
    /// <param name="destination">Where to write; at least <see cref="GetSize"/> bytes.</param>
    /// <returns>The number of bytes written.</returns>
    public static int Encode(OscPacket packet, Span<byte> destination)
    {
        ArgumentNullException.ThrowIfNull(packet);
        OscWriter writer = new(destination);
        writer.Write(packet);
        return writer.Written;
    }

    /// <summary>The size of a packet's encoding.</summary>
    /// <param name="packet">The packet.</param>
    /// <returns>The size in bytes, a multiple of four.</returns>
    public static int GetSize(OscPacket packet)
    {
        ArgumentNullException.ThrowIfNull(packet);
        return OscWriter.SizeOf(packet);
    }

    /// <summary>Decodes a packet.</summary>
    /// <param name="bytes">The packet's bytes.</param>
    /// <param name="packet">The message or bundle.</param>
    /// <returns>Whether the bytes are one.</returns>
    public static bool TryDecode(
        ReadOnlySpan<byte> bytes,
        [NotNullWhen(true)] out OscPacket? packet
    )
    {
        packet = OscReader.ReadPacket(bytes, depth: 0);
        return packet is not null;
    }
}
