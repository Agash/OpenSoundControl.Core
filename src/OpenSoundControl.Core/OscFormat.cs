namespace OpenSoundControl.Core;

/// <summary>What the reader and the writer share about the format.</summary>
internal static class OscFormat
{
    /// <summary>The size of a bundle before its elements: the tag and the time tag.</summary>
    public const int BundleHeaderSize = 16;

    /// <summary>How deep bundles or arrays may be nested in a packet that is read, so none can exhaust the stack.</summary>
    public const int MaxDepth = 32;

    public static ReadOnlySpan<byte> BundleTag => "#bundle\0"u8;

    /// <summary>The bytes a type takes, for the types whose size does not depend on the value.</summary>
    public static int FixedSize(OscType type) =>
        type switch
        {
            OscType.IntegerNumber
            or OscType.FloatNumber
            or OscType.Character
            or OscType.Color
            or OscType.Midi => 4,
            OscType.LongInteger or OscType.DoubleFloat or OscType.TimeTag => 8,
            _ => 0,
        };

    public static byte TagOf(OscArgument argument) =>
        argument.Type switch
        {
            OscType.IntegerNumber => (byte)'i',
            OscType.FloatNumber => (byte)'f',
            OscType.Text => (byte)'s',
            OscType.Blob => (byte)'b',
            OscType.LongInteger => (byte)'h',
            OscType.DoubleFloat => (byte)'d',
            OscType.TimeTag => (byte)'t',
            OscType.Boolean => argument.Bits != 0 ? (byte)'T' : (byte)'F',
            OscType.Impulse => (byte)'I',
            OscType.Symbol => (byte)'S',
            OscType.Character => (byte)'c',
            OscType.Color => (byte)'r',
            OscType.Midi => (byte)'m',
            OscType.Array => (byte)'[',
            _ => (byte)'N',
        };
}
