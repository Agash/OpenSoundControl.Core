using System.Buffers.Binary;

namespace OpenSoundControl.Core.Tests;

[TestClass]
public sealed class OscCodecTests
{
    public static IEnumerable<OscArgument> EveryType =>
        [
            -7,
            0.5f,
            "héllo",
            OscArgument.FromBlob([1, 2, 3, 4, 5]),
            long.MaxValue,
            Math.PI,
            new OscTimeTag(0x83AA_7E80_8000_0000),
            true,
            false,
            OscArgument.Nil,
            OscArgument.Impulse,
            OscArgument.FromSymbol("symbol"),
            OscArgument.FromCharacter('x'),
            new OscColor(1, 2, 3, 4),
            new OscMidiMessage(0, 0x90, 60, 127),
            OscArgument.FromArray(1, OscArgument.FromArray("nested", true), 2.5f),
        ];

    // The packets of the specification's own examples (OSC 1.0 examples page).
    [TestMethod]
    public void Encode_SpecificationExample_GivesItsBytes()
    {
        byte[] frequency = [.. "/oscillator/4/frequency\0,f\0\0"u8, 0x43, 0xDC, 0, 0];
        byte[] foo =
        [
            .. "/foo\0\0\0\0,iisff\0\0"u8,
            .. (ReadOnlySpan<byte>)[0, 0, 0x03, 0xE8, 0xFF, 0xFF, 0xFF, 0xFF],
            .. "hello\0\0\0"u8,
            .. (ReadOnlySpan<byte>)[0x3F, 0x9D, 0xF3, 0xB6, 0x40, 0xB5, 0xB2, 0x2D],
        ];

        Assert.AreSequenceEqual(
            frequency,
            OscCodec.Encode(new OscMessage("/oscillator/4/frequency", 440f))
        );
        Assert.AreSequenceEqual(
            foo,
            OscCodec.Encode(new OscMessage("/foo", 1000, -1, "hello", 1.234f, 5.678f))
        );
    }

    [TestMethod]
    public void TryDecode_EveryType_RoundTrips()
    {
        OscMessage sent = new("/all/types", [.. EveryType]);

        Assert.IsTrue(OscCodec.TryDecode(OscCodec.Encode(sent), out OscPacket? read));
        Assert.AreEqual(sent, read);
        Assert.AreEqual(sent.GetHashCode(), read.GetHashCode());
    }

    [TestMethod]
    public void TryDecode_NestedBundle_KeepsTimeTagsAndOrder()
    {
        OscBundle sent = new(
            OscTimeTag.Immediately,
            new OscMessage("/a"),
            new OscBundle(new OscTimeTag(5), new OscMessage("/b"), new OscMessage("/c")),
            new OscMessage("/d")
        );

        Assert.IsTrue(OscCodec.TryDecode(OscCodec.Encode(sent), out OscPacket? read));
        Assert.AreEqual(sent, read);
        Assert.AreSequenceEqual(
            ["/a", "/b", "/c", "/d"],
            read.Flatten().Select(static message => message.Address)
        );
    }

    [TestMethod]
    public void TryDecode_MessageWithUnknownTagInBundle_KeepsTheOthers()
    {
        byte[] packet = OscCodec.Encode(
            new OscBundle(
                OscTimeTag.Immediately,
                new OscMessage("/a", 1),
                new OscMessage("/b", 0.5f),
                new OscMessage("/c", 1)
            )
        );
        packet[Array.IndexOf(packet, (byte)'f')] = (byte)'q';

        Assert.IsTrue(OscCodec.TryDecode(packet, out OscPacket? read));
        Assert.AreSequenceEqual(
            ["/a", "/c"],
            read.Flatten().Select(static message => message.Address)
        );
    }

    // Sizes near int.MaxValue overflow when they are added to an offset.
    [TestMethod]
    [DataRow(int.MaxValue)]
    [DataRow(int.MaxValue - 3)]
    [DataRow(int.MinValue)]
    [DataRow(-1)]
    [DataRow(9)]
    public void TryDecode_WrongSize_ReadsNothingFromIt(int size)
    {
        byte[] bundle = OscCodec.Encode(new OscBundle(default, new OscMessage("/a", 1)));
        BinaryPrimitives.WriteInt32BigEndian(bundle.AsSpan(16), size);
        byte[] blob = OscCodec.Encode(new OscMessage("/a", OscArgument.FromBlob([1, 2, 3, 4])));
        BinaryPrimitives.WriteInt32BigEndian(blob.AsSpan(8), size);

        Assert.IsTrue(OscCodec.TryDecode(bundle, out OscPacket? read));
        Assert.IsEmpty(read.Flatten());
        Assert.IsFalse(OscCodec.TryDecode(blob, out _));
    }

    [TestMethod]
    public void TryDecode_AnyTruncationOrChangedByte_DoesNotThrow()
    {
        byte[] packet = OscCodec.Encode(
            new OscBundle(default, new OscMessage("/all", [.. EveryType]), new OscMessage("/b"))
        );

        for (int at = 0; at < packet.Length; at++)
        {
            _ = OscCodec.TryDecode(packet.AsSpan(0, at), out _);
            byte before = packet[at];
            foreach (byte value in (ReadOnlySpan<byte>)[0, 0x7F, 0x80, 0xFF, (byte)'[', (byte)']'])
            {
                packet[at] = value;
                _ = OscCodec.TryDecode(packet, out _);
            }

            packet[at] = before;
        }
    }

    [TestMethod]
    public void TryDecode_NestedTooDeep_IsNotRead()
    {
        byte[] arrays = [.. "/a\0\0,"u8, .. Enumerable.Repeat((byte)'[', 60_002), 0];
        OscPacket bundles = new OscMessage("/a");
        for (int i = 0; i < 100; i++)
        {
            bundles = new OscBundle(default, bundles);
        }

        Assert.IsFalse(OscCodec.TryDecode(arrays, out _));
        Assert.IsTrue(OscCodec.TryDecode(OscCodec.Encode(bundles), out OscPacket? read));
        Assert.IsEmpty(read.Flatten());
    }

    [TestMethod]
    public void TryDecode_MessageWithoutTypeTags_HasNoArguments()
    {
        Assert.IsTrue(OscCodec.TryDecode("/old\0\0\0\0"u8, out OscPacket? bare));
        Assert.IsTrue(OscCodec.TryDecode("/old\0\0\0\0\0\0\0\x1"u8, out OscPacket? untagged));
        Assert.AreEqual(new OscMessage("/old"), bare);
        Assert.AreEqual(new OscMessage("/old"), untagged);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("no slash\0\0\0\0")]
    [DataRow("/unterminated")]
    [DataRow("/a\0\0,]\0\0")]
    [DataRow("/a\0\0,[\0\0")]
    public void TryDecode_NoPacket_IsRefused(string packet) =>
        Assert.IsFalse(OscCodec.TryDecode(System.Text.Encoding.ASCII.GetBytes(packet), out _));

    [TestMethod]
    public void Message_AddressOrTextOscCannotCarry_IsRefused()
    {
        _ = Assert.ThrowsExactly<ArgumentException>(static () => new OscMessage("no/slash"));
        _ = Assert.ThrowsExactly<ArgumentException>(static () => OscArgument.FromString("a\0b"));
        _ = Assert.ThrowsExactly<ArgumentOutOfRangeException>(static () =>
            OscArgument.FromCharacter('é')
        );
    }
}
