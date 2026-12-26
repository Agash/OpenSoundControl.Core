using System.Buffers;
using System.Globalization;

namespace OpenSoundControl.Core;

/// <summary>SLIP framing (RFC 1055), with an END before each packet as well, which OSC 1.1 asks for.</summary>
internal static class Slip
{
    private const byte End = 0xC0;
    private const byte Escape = 0xDB;
    private const byte EscapedEnd = 0xDC;
    private const byte EscapedEscape = 0xDD;

    public static int Write(ReadOnlySpan<byte> packet, Span<byte> frame)
    {
        int at = 0;
        frame[at++] = End;
        foreach (byte value in packet)
        {
            if (value is End or Escape)
            {
                frame[at++] = Escape;
                frame[at++] = value == End ? EscapedEnd : EscapedEscape;
            }
            else
            {
                frame[at++] = value;
            }
        }

        frame[at++] = End;
        return at;
    }

    // Two ENDs in a row have an empty frame between them, which is no packet.
    public static bool TryRead(ref ReadOnlySequence<byte> rest, int maxBytes, out byte[] packet)
    {
        SequenceReader<byte> reader = new(rest);
        while (reader.TryReadTo(out ReadOnlySequence<byte> frame, End))
        {
            rest = reader.UnreadSequence;
            if (!frame.IsEmpty)
            {
                packet = Unescape(frame.ToArray());
                return packet.Length <= maxBytes ? true : throw TooLarge(maxBytes);
            }
        }

        packet = [];
        return rest.Length <= (long)maxBytes * 2 ? false : throw TooLarge(maxBytes);
    }

    private static InvalidDataException TooLarge(int maxBytes) =>
        new(
            string.Create(
                CultureInfo.InvariantCulture,
                $"An OSC packet larger than the {maxBytes} bytes accepted arrived."
            )
        );

    private static byte[] Unescape(byte[] frame)
    {
        int at = 0;
        for (int i = 0; i < frame.Length; i++)
        {
            bool isEscaped = frame[i] == Escape && i + 1 < frame.Length;
            if (isEscaped)
            {
                i++;
            }

            // RFC 1055 keeps a byte that follows an ESC without being one of the two it defines.
            frame[at++] = (isEscaped, frame[i]) switch
            {
                (true, EscapedEnd) => End,
                (true, EscapedEscape) => Escape,
                _ => frame[i],
            };
        }

        return frame[..at];
    }
}
