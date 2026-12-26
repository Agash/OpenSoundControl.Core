using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.InteropServices;

namespace OpenSoundControl.Core;

/// <summary>
/// One OSC argument. The common .NET types convert to it implicitly. Numeric reads convert between the number types, so
/// an <c>i</c> reads as a float. The default value is <see cref="Nil"/>.
/// </summary>
public readonly struct OscArgument : IEquatable<OscArgument>
{
    private readonly string? _text;
    private readonly byte[]? _blob;
    private readonly OscArgument[]? _items;

    private OscArgument(OscType type, long bits = 0)
    {
        Type = type;
        Bits = bits;
    }

    private OscArgument(OscType type, string text)
    {
        Type = type;
        _text = OscText.Checked(text);
    }

    private OscArgument(byte[] blob)
    {
        Type = OscType.Blob;
        _blob = blob;
    }

    private OscArgument(OscArgument[] items)
    {
        Type = OscType.Array;
        _items = items;
    }

    /// <summary>Gets the <c>N</c> argument.</summary>
    public static OscArgument Nil => default;

    /// <summary>Gets the <c>I</c> argument.</summary>
    public static OscArgument Impulse { get; } = new(OscType.Impulse);

    /// <summary>Gets the argument's type.</summary>
    public OscType Type { get; }

    internal ReadOnlySpan<byte> Blob => _blob;

    internal ReadOnlySpan<OscArgument> Items => _items;

    internal string Text => _text ?? string.Empty;

    // Every number, boolean, color, character, MIDI message and time tag fits these bits; a double is stored as its own.
    internal long Bits { get; }

    internal double Real => BitConverter.Int64BitsToDouble(Bits);

    /// <summary>Converts to an <c>i</c> argument.</summary>
    /// <param name="value">The value.</param>
    public static implicit operator OscArgument(int value) => FromInt32(value);

    /// <summary>Converts to an <c>f</c> argument.</summary>
    /// <param name="value">The value.</param>
    public static implicit operator OscArgument(float value) => FromSingle(value);

    /// <summary>Converts to an <c>s</c> argument.</summary>
    /// <param name="value">The value.</param>
    public static implicit operator OscArgument(string value) => FromString(value);

    /// <summary>Converts to an <c>h</c> argument.</summary>
    /// <param name="value">The value.</param>
    public static implicit operator OscArgument(long value) => FromInt64(value);

    /// <summary>Converts to a <c>d</c> argument.</summary>
    /// <param name="value">The value.</param>
    public static implicit operator OscArgument(double value) => FromDouble(value);

    /// <summary>Converts to a <c>T</c> or <c>F</c> argument.</summary>
    /// <param name="value">The value.</param>
    public static implicit operator OscArgument(bool value) => FromBoolean(value);

    /// <summary>Converts to a <c>t</c> argument.</summary>
    /// <param name="value">The value.</param>
    public static implicit operator OscArgument(OscTimeTag value) => FromOscTimeTag(value);

    /// <summary>Converts to an <c>r</c> argument.</summary>
    /// <param name="value">The value.</param>
    public static implicit operator OscArgument(OscColor value) => FromOscColor(value);

    /// <summary>Converts to an <c>m</c> argument.</summary>
    /// <param name="value">The value.</param>
    public static implicit operator OscArgument(OscMidiMessage value) => FromOscMidiMessage(value);

    /// <summary>Whether two arguments have the same type and value.</summary>
    /// <param name="left">One argument.</param>
    /// <param name="right">The other.</param>
    public static bool operator ==(OscArgument left, OscArgument right) => left.Equals(right);

    /// <summary>Whether two arguments differ in type or value.</summary>
    /// <param name="left">One argument.</param>
    /// <param name="right">The other.</param>
    public static bool operator !=(OscArgument left, OscArgument right) => !left.Equals(right);

    /// <summary>An <c>i</c> argument.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The argument.</returns>
    public static OscArgument FromInt32(int value) => new(OscType.IntegerNumber, value);

    /// <summary>An <c>f</c> argument.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The argument.</returns>
    public static OscArgument FromSingle(float value) =>
        new(OscType.FloatNumber, BitConverter.DoubleToInt64Bits(value));

    /// <summary>An <c>s</c> argument.</summary>
    /// <param name="value">The value, without null characters.</param>
    /// <returns>The argument.</returns>
    public static OscArgument FromString(string value) => new(OscType.Text, value);

    /// <summary>An <c>S</c> argument.</summary>
    /// <param name="value">The symbol, without null characters.</param>
    /// <returns>The argument.</returns>
    public static OscArgument FromSymbol(string value) => new(OscType.Symbol, value);

    /// <summary>A <c>b</c> argument.</summary>
    /// <param name="value">The bytes.</param>
    /// <returns>The argument.</returns>
    public static OscArgument FromBlob(ReadOnlySpan<byte> value) => new(value.ToArray());

    /// <summary>An <c>h</c> argument.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The argument.</returns>
    public static OscArgument FromInt64(long value) => new(OscType.LongInteger, value);

    /// <summary>A <c>d</c> argument.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The argument.</returns>
    public static OscArgument FromDouble(double value) =>
        new(OscType.DoubleFloat, BitConverter.DoubleToInt64Bits(value));

    /// <summary>A <c>t</c> argument.</summary>
    /// <param name="value">The time tag.</param>
    /// <returns>The argument.</returns>
    public static OscArgument FromOscTimeTag(OscTimeTag value) =>
        new(OscType.TimeTag, unchecked((long)value.Value));

    /// <summary>A <c>T</c> or <c>F</c> argument.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The argument.</returns>
    public static OscArgument FromBoolean(bool value) => new(OscType.Boolean, value ? 1 : 0);

    /// <summary>A <c>c</c> argument.</summary>
    /// <param name="value">The ASCII character.</param>
    /// <returns>The argument.</returns>
    public static OscArgument FromCharacter(char value) =>
        char.IsAscii(value)
            ? new(OscType.Character, value)
            : throw new ArgumentOutOfRangeException(
                nameof(value),
                value,
                "An OSC character is an ASCII character."
            );

    /// <summary>An <c>r</c> argument.</summary>
    /// <param name="value">The color.</param>
    /// <returns>The argument.</returns>
    public static OscArgument FromOscColor(OscColor value) => new(OscType.Color, value.Bits);

    /// <summary>An <c>m</c> argument.</summary>
    /// <param name="value">The MIDI message.</param>
    /// <returns>The argument.</returns>
    public static OscArgument FromOscMidiMessage(OscMidiMessage value) =>
        new(OscType.Midi, value.Bits);

    /// <summary>An array argument, <c>[</c> to <c>]</c>.</summary>
    /// <param name="items">The array's arguments.</param>
    /// <returns>The argument.</returns>
    public static OscArgument FromArray(params ReadOnlySpan<OscArgument> items) =>
        new(items.ToArray());

    /// <summary>Reads an integer: <c>i</c>, <c>h</c> within range, or a boolean as 0 or 1.</summary>
    /// <param name="value">The value.</param>
    /// <returns>Whether the argument is one.</returns>
    public bool TryGetInt32(out int value)
    {
        bool isRead = TryGetInt64(out long wide) && wide is >= int.MinValue and <= int.MaxValue;
        value = isRead ? (int)wide : 0;
        return isRead;
    }

    /// <summary>Reads a 64-bit integer: <c>h</c>, <c>i</c> or a boolean as 0 or 1.</summary>
    /// <param name="value">The value.</param>
    /// <returns>Whether the argument is one.</returns>
    public bool TryGetInt64(out long value)
    {
        bool isRead = Type is OscType.LongInteger or OscType.IntegerNumber or OscType.Boolean;
        value = isRead ? Bits : 0;
        return isRead;
    }

    /// <summary>Reads a float from any number or boolean, rounded to the nearest one.</summary>
    /// <param name="value">The value.</param>
    /// <returns>Whether the argument is one.</returns>
    public bool TryGetSingle(out float value)
    {
        bool isRead = TryGetDouble(out double real);
        value = (float)real;
        return isRead;
    }

    /// <summary>Reads a double from any number or boolean, rounded to the nearest one.</summary>
    /// <param name="value">The value.</param>
    /// <returns>Whether the argument is one.</returns>
    public bool TryGetDouble(out double value)
    {
        if (Type is OscType.FloatNumber or OscType.DoubleFloat)
        {
            value = Real;
            return true;
        }

        bool isRead = TryGetInt64(out long integer);
        value = integer;
        return isRead;
    }

    /// <summary>Reads a string or a symbol.</summary>
    /// <param name="value">The value.</param>
    /// <returns>Whether the argument is one.</returns>
    public bool TryGetString([NotNullWhen(true)] out string? value)
    {
        value = _text;
        return value is not null;
    }

    /// <summary>Reads a boolean: <c>T</c> or <c>F</c>, or an integer, true unless it is 0.</summary>
    /// <param name="value">The value.</param>
    /// <returns>Whether the argument is one.</returns>
    public bool TryGetBoolean(out bool value)
    {
        bool isRead = TryGetInt64(out long integer);
        value = integer != 0;
        return isRead;
    }

    /// <summary>Reads a blob.</summary>
    /// <param name="value">The bytes.</param>
    /// <returns>Whether the argument is one.</returns>
    public bool TryGetBlob(out ImmutableArray<byte> value)
    {
        value = ImmutableCollectionsMarshal.AsImmutableArray(_blob ?? []);
        return _blob is not null;
    }

    /// <summary>Reads a time tag.</summary>
    /// <param name="value">The time tag.</param>
    /// <returns>Whether the argument is one.</returns>
    public bool TryGetTimeTag(out OscTimeTag value)
    {
        bool isRead = Type is OscType.TimeTag;
        value = isRead ? new OscTimeTag(unchecked((ulong)Bits)) : default;
        return isRead;
    }

    /// <summary>Reads a character.</summary>
    /// <param name="value">The character.</param>
    /// <returns>Whether the argument is one.</returns>
    public bool TryGetCharacter(out char value)
    {
        bool isRead = Type is OscType.Character;
        value = isRead ? (char)Bits : default;
        return isRead;
    }

    /// <summary>Reads a color.</summary>
    /// <param name="value">The color.</param>
    /// <returns>Whether the argument is one.</returns>
    public bool TryGetColor(out OscColor value)
    {
        bool isRead = Type is OscType.Color;
        value = isRead ? OscColor.FromBits((uint)Bits) : default;
        return isRead;
    }

    /// <summary>Reads a MIDI message.</summary>
    /// <param name="value">The MIDI message.</param>
    /// <returns>Whether the argument is one.</returns>
    public bool TryGetMidi(out OscMidiMessage value)
    {
        bool isRead = Type is OscType.Midi;
        value = isRead ? OscMidiMessage.FromBits((uint)Bits) : default;
        return isRead;
    }

    /// <summary>Reads an array.</summary>
    /// <param name="value">The array's arguments.</param>
    /// <returns>Whether the argument is one.</returns>
    public bool TryGetArray(out ImmutableArray<OscArgument> value)
    {
        value = ImmutableCollectionsMarshal.AsImmutableArray(_items ?? []);
        return _items is not null;
    }

    /// <inheritdoc/>
    public bool Equals(OscArgument other) =>
        Type == other.Type
        && Bits == other.Bits
        && string.Equals(_text, other._text, StringComparison.Ordinal)
        && Blob.SequenceEqual(other.Blob)
        && Items.SequenceEqual(other.Items);

    /// <inheritdoc/>
    public override bool Equals([NotNullWhen(true)] object? obj) =>
        obj is OscArgument other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(Type);
        hash.Add(Bits);
        hash.Add(_text, StringComparer.Ordinal);
        hash.AddBytes(Blob);
        foreach (OscArgument item in Items)
        {
            hash.Add(item);
        }

        return hash.ToHashCode();
    }

    /// <inheritdoc/>
    public override string ToString() =>
        Type switch
        {
            OscType.IntegerNumber or OscType.LongInteger => Bits.ToString(
                CultureInfo.InvariantCulture
            ),
            OscType.FloatNumber => ((float)Real).ToString(CultureInfo.InvariantCulture),
            OscType.DoubleFloat => Real.ToString(CultureInfo.InvariantCulture),
            OscType.Text or OscType.Symbol => Text,
            OscType.Character => ((char)Bits).ToString(),
            OscType.Blob => string.Create(CultureInfo.InvariantCulture, $"blob[{Blob.Length}]"),
            OscType.TimeTag => new OscTimeTag(unchecked((ulong)Bits)).ToString(),
            OscType.Boolean => Bits != 0 ? "true" : "false",
            OscType.Color => OscColor.FromBits((uint)Bits).ToString(),
            OscType.Midi => OscMidiMessage.FromBits((uint)Bits).ToString(),
            OscType.Array => $"[{string.Join(", ", _items ?? [])}]",
            OscType.Impulse => "impulse",
            _ => "nil",
        };
}
