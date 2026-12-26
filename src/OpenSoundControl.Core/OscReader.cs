using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Text;

namespace OpenSoundControl.Core;

/// <summary>Reads one message. Sizes come from the sender, so each is checked against what is left before it is used.</summary>
internal ref struct OscReader
{
    private ReadOnlySpan<byte> _rest;

    private OscReader(ReadOnlySpan<byte> bytes) => _rest = bytes;

    public static OscPacket? ReadPacket(ReadOnlySpan<byte> bytes, int depth) =>
        bytes.StartsWith(OscFormat.BundleTag)
            ? ReadBundle(bytes, depth)
            : new OscReader(bytes).ReadMessage();

    private static OscBundle? ReadBundle(ReadOnlySpan<byte> bytes, int depth)
    {
        if (bytes.Length < OscFormat.BundleHeaderSize || depth > OscFormat.MaxDepth)
        {
            return null;
        }

        OscTimeTag timeTag = new(
            BinaryPrimitives.ReadUInt64BigEndian(bytes[OscFormat.BundleTag.Length..])
        );
        ImmutableArray<OscPacket>.Builder elements = ImmutableArray.CreateBuilder<OscPacket>();
        ReadOnlySpan<byte> rest = bytes[OscFormat.BundleHeaderSize..];
        while (BinaryPrimitives.TryReadInt32BigEndian(rest, out int size))
        {
            rest = rest[sizeof(int)..];
            if (size < 0 || size > rest.Length)
            {
                // Where the next element starts is unknown from here on.
                break;
            }

            if (ReadPacket(rest[..size], depth + 1) is { } element)
            {
                elements.Add(element);
            }

            rest = rest[size..];
        }

        return new OscBundle(timeTag, elements.ToImmutable());
    }

    private static OscArgument ReadFourBytes(byte tag, ReadOnlySpan<byte> bytes) =>
        (char)tag switch
        {
            'i' => BinaryPrimitives.ReadInt32BigEndian(bytes),
            'f' => BinaryPrimitives.ReadSingleBigEndian(bytes),
            'c' => OscArgument.FromCharacter((char)(bytes[^1] & 0x7F)),
            'r' => OscColor.FromBits(BinaryPrimitives.ReadUInt32BigEndian(bytes)),
            _ => OscMidiMessage.FromBits(BinaryPrimitives.ReadUInt32BigEndian(bytes)),
        };

    private static OscArgument ReadEightBytes(byte tag, ReadOnlySpan<byte> bytes) =>
        (char)tag switch
        {
            'h' => BinaryPrimitives.ReadInt64BigEndian(bytes),
            'd' => BinaryPrimitives.ReadDoubleBigEndian(bytes),
            _ => new OscTimeTag(BinaryPrimitives.ReadUInt64BigEndian(bytes)),
        };

    private OscMessage? ReadMessage()
    {
        if (!TryReadText(out string? address) || address is not ['/', ..])
        {
            return null;
        }

        // Some old senders leave the type tags out; without them the arguments cannot be read.
        if (_rest.IsEmpty || _rest[0] != (byte)',')
        {
            return new OscMessage(address);
        }

        if (!TryReadPadded(out ReadOnlySpan<byte> tags))
        {
            return null;
        }

        tags = tags[1..];
        return TryReadArguments(ref tags, depth: 0, out OscArgument[]? arguments)
            ? new OscMessage(address, ImmutableCollectionsMarshal.AsImmutableArray(arguments))
            : null;
    }

    // Reads up to the end of the tags, or of the array when the depth says it is in one.
    private bool TryReadArguments(
        ref ReadOnlySpan<byte> tags,
        int depth,
        [NotNullWhen(true)] out OscArgument[]? arguments
    )
    {
        arguments = null;
        List<OscArgument> read = [with(tags.Length)];
        while (!tags.IsEmpty)
        {
            byte tag = tags[0];
            tags = tags[1..];
            if (tag == (byte)']')
            {
                arguments = depth > 0 ? [.. read] : null;
                return depth > 0;
            }

            if (tag == (byte)'[')
            {
                if (
                    depth == OscFormat.MaxDepth
                    || !TryReadArguments(ref tags, depth + 1, out OscArgument[]? items)
                )
                {
                    return false;
                }

                read.Add(OscArgument.FromArray(items));
            }
            else if (TryReadArgument(tag, out OscArgument argument))
            {
                read.Add(argument);
            }
            else
            {
                return false;
            }
        }

        arguments = depth == 0 ? [.. read] : null;
        return depth == 0;
    }

    private bool TryReadArgument(byte tag, out OscArgument argument)
    {
        switch ((char)tag)
        {
            case 'N':
                argument = OscArgument.Nil;
                return true;
            case 'I':
                argument = OscArgument.Impulse;
                return true;
            case 'T' or 'F':
                argument = tag == (byte)'T';
                return true;
            case 's' or 'S' when TryReadText(out string? text):
                argument =
                    tag == (byte)'s' ? OscArgument.FromString(text) : OscArgument.FromSymbol(text);
                return true;
            case 'b' when TryReadBlob(out ReadOnlySpan<byte> blob):
                argument = OscArgument.FromBlob(blob);
                return true;
            case 'i' or 'f' or 'c' or 'r' or 'm' when TryTake(4, out ReadOnlySpan<byte> four):
                argument = ReadFourBytes(tag, four);
                return true;
            case 'h' or 'd' or 't' when TryTake(8, out ReadOnlySpan<byte> eight):
                argument = ReadEightBytes(tag, eight);
                return true;
            default:
                argument = default;
                return false;
        }
    }

    private bool TryTake(int size, out ReadOnlySpan<byte> taken)
    {
        bool isThere = size >= 0 && size <= _rest.Length;
        taken = isThere ? _rest[..size] : [];
        _rest = isThere ? _rest[size..] : _rest;
        return isThere;
    }

    // The last value of a packet may lack its padding; some senders leave it out.
    private void SkipPadding(int size) => _rest = _rest[Math.Min(-size & 3, _rest.Length)..];

    private bool TryReadBlob(out ReadOnlySpan<byte> blob)
    {
        blob = [];
        if (
            !TryTake(sizeof(int), out ReadOnlySpan<byte> size)
            || !TryTake(BinaryPrimitives.ReadInt32BigEndian(size), out blob)
        )
        {
            return false;
        }

        SkipPadding(blob.Length);
        return true;
    }

    private bool TryReadText([NotNullWhen(true)] out string? text)
    {
        bool isRead = TryReadPadded(out ReadOnlySpan<byte> bytes);
        text = isRead ? Encoding.UTF8.GetString(bytes) : null;
        return isRead;
    }

    private bool TryReadPadded(out ReadOnlySpan<byte> text)
    {
        int end = _rest.IndexOf((byte)0);
        if (end < 0)
        {
            text = [];
            return false;
        }

        _ = TryTake(end + 1, out ReadOnlySpan<byte> terminated);
        SkipPadding(terminated.Length);
        text = terminated[..end];
        return true;
    }
}
