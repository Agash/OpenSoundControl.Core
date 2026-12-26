using System.Runtime.InteropServices;

namespace OpenSoundControl.Core;

/// <summary>An OSC <c>r</c> argument: a color with 8 bits a channel.</summary>
/// <param name="Red">The red channel.</param>
/// <param name="Green">The green channel.</param>
/// <param name="Blue">The blue channel.</param>
/// <param name="Alpha">The alpha channel; 255 is opaque.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct OscColor(byte Red, byte Green, byte Blue, byte Alpha = byte.MaxValue)
{
    internal uint Bits => ((uint)Red << 24) | ((uint)Green << 16) | ((uint)Blue << 8) | Alpha;

    /// <inheritdoc/>
    public override string ToString() => $"#{Red:X2}{Green:X2}{Blue:X2}{Alpha:X2}";

    internal static OscColor FromBits(uint bits) =>
        new((byte)(bits >> 24), (byte)(bits >> 16), (byte)(bits >> 8), (byte)bits);
}
