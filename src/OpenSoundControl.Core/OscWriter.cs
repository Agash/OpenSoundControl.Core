using System.Buffers.Binary;
using System.Text;

namespace OpenSoundControl.Core;

/// <summary>Writes packets into a buffer of the size <see cref="SizeOf(OscPacket)"/> gives.</summary>
internal ref struct OscWriter(Span<byte> destination)
{
    private readonly Span<byte> _destination = destination;

    public int Written { get; private set; }

    public static int SizeOf(OscPacket packet) =>
        packet switch
        {
            OscMessage message => SizeOf(message.Address)
                + Align(TagCount(message.Arguments.AsSpan()) + 2)
                + SizeOf(message.Arguments.AsSpan()),
            OscBundle bundle => OscFormat.BundleHeaderSize
                + bundle.Elements.Sum(static element => sizeof(int) + SizeOf(element)),
        };

    public void Write(OscPacket packet)
    {
        switch (packet)
        {
            case OscMessage message:
                WriteText(message.Address);
                WriteTags(message.Arguments.AsSpan());
                WriteValues(message.Arguments.AsSpan());
                break;
            case OscBundle bundle:
                OscFormat.BundleTag.CopyTo(Take(OscFormat.BundleTag.Length));
                BinaryPrimitives.WriteUInt64BigEndian(Take(sizeof(ulong)), bundle.TimeTag.Value);
                foreach (OscPacket element in bundle.Elements)
                {
                    Span<byte> size = Take(sizeof(int));
                    int start = Written;
                    Write(element);
                    BinaryPrimitives.WriteInt32BigEndian(size, Written - start);
                }

                break;
        }
    }

    private static int Align(int size) => (size + 3) & ~3;

    // At least one null ends a string, then nulls up to a multiple of four.
    private static int SizeOf(string text) => Align(Encoding.UTF8.GetByteCount(text) + 1);

    private static int TagCount(ReadOnlySpan<OscArgument> arguments)
    {
        int count = arguments.Length;
        foreach (OscArgument argument in arguments)
        {
            count += argument.Type is OscType.Array ? TagCount(argument.Items) + 1 : 0;
        }

        return count;
    }

    private static int SizeOf(ReadOnlySpan<OscArgument> arguments)
    {
        int size = 0;
        foreach (OscArgument argument in arguments)
        {
            size += argument.Type switch
            {
                OscType.Text or OscType.Symbol => SizeOf(argument.Text),
                OscType.Blob => sizeof(int) + Align(argument.Blob.Length),
                OscType.Array => SizeOf(argument.Items),
                _ => OscFormat.FixedSize(argument.Type),
            };
        }

        return size;
    }

    private static int WriteTags(ReadOnlySpan<OscArgument> arguments, Span<byte> tags)
    {
        int at = 0;
        foreach (OscArgument argument in arguments)
        {
            tags[at++] = OscFormat.TagOf(argument);
            if (argument.Type is OscType.Array)
            {
                at += WriteTags(argument.Items, tags[at..]);
                tags[at++] = (byte)']';
            }
        }

        return at;
    }

    private Span<byte> Take(int size)
    {
        Span<byte> taken = _destination.Slice(Written, size);
        Written += size;
        return taken;
    }

    private void WriteText(string text)
    {
        Span<byte> bytes = Take(SizeOf(text));
        bytes[Encoding.UTF8.GetBytes(text, bytes)..].Clear();
    }

    private void WriteTags(ReadOnlySpan<OscArgument> arguments)
    {
        Span<byte> tags = Take(Align(TagCount(arguments) + 2));
        tags.Clear();
        tags[0] = (byte)',';
        _ = WriteTags(arguments, tags[1..]);
    }

    private void WriteValues(ReadOnlySpan<OscArgument> arguments)
    {
        foreach (OscArgument argument in arguments)
        {
            switch (argument.Type)
            {
                case OscType.FloatNumber:
                    BinaryPrimitives.WriteSingleBigEndian(
                        Take(sizeof(float)),
                        (float)argument.Real
                    );
                    break;
                case OscType.IntegerNumber or OscType.Character or OscType.Color or OscType.Midi:
                    BinaryPrimitives.WriteInt32BigEndian(
                        Take(sizeof(int)),
                        unchecked((int)argument.Bits)
                    );
                    break;
                case OscType.LongInteger or OscType.DoubleFloat or OscType.TimeTag:
                    BinaryPrimitives.WriteInt64BigEndian(Take(sizeof(long)), argument.Bits);
                    break;
                case OscType.Text or OscType.Symbol:
                    WriteText(argument.Text);
                    break;
                case OscType.Blob:
                    BinaryPrimitives.WriteInt32BigEndian(Take(sizeof(int)), argument.Blob.Length);
                    Span<byte> bytes = Take(Align(argument.Blob.Length));
                    argument.Blob.CopyTo(bytes);
                    bytes[argument.Blob.Length..].Clear();
                    break;
                case OscType.Array:
                    WriteValues(argument.Items);
                    break;
                default:
                    // Nil, impulse and booleans are complete with their tag.
                    break;
            }
        }
    }
}
