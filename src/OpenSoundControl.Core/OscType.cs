namespace OpenSoundControl.Core;

/// <summary>An OSC argument's type, by its type tag.</summary>
public enum OscType
{
    /// <summary><c>N</c>: nil.</summary>
    Nil,

    /// <summary><c>i</c>: 32-bit integer.</summary>
    IntegerNumber,

    /// <summary><c>f</c>: 32-bit float.</summary>
    FloatNumber,

    /// <summary><c>s</c>: string.</summary>
    Text,

    /// <summary><c>b</c>: byte blob.</summary>
    Blob,

    /// <summary><c>h</c>: 64-bit integer.</summary>
    LongInteger,

    /// <summary><c>d</c>: 64-bit float.</summary>
    DoubleFloat,

    /// <summary><c>t</c>: time tag.</summary>
    TimeTag,

    /// <summary><c>T</c> or <c>F</c>: a boolean carried in the type tag alone.</summary>
    Boolean,

    /// <summary><c>I</c>: impulse (a bang, no value); OSC 1.0 calls it infinitum.</summary>
    Impulse,

    /// <summary><c>S</c>: a symbol, for systems that tell symbols from strings.</summary>
    Symbol,

    /// <summary><c>c</c>: an ASCII character.</summary>
    Character,

    /// <summary><c>r</c>: a 32-bit RGBA color.</summary>
    Color,

    /// <summary><c>m</c>: a MIDI message.</summary>
    Midi,

    /// <summary><c>[</c> to <c>]</c>: an array of arguments.</summary>
    Array,
}
