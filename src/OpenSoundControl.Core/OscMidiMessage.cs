using System.Runtime.InteropServices;

namespace OpenSoundControl.Core;

/// <summary>An OSC <c>m</c> argument: a MIDI message with the port it belongs to.</summary>
/// <param name="Port">The port id.</param>
/// <param name="Status">The status byte.</param>
/// <param name="Data1">The first data byte.</param>
/// <param name="Data2">The second data byte.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct OscMidiMessage(byte Port, byte Status, byte Data1, byte Data2)
{
    internal uint Bits => ((uint)Port << 24) | ((uint)Status << 16) | ((uint)Data1 << 8) | Data2;

    /// <inheritdoc/>
    public override string ToString() => $"midi {Port:X2} {Status:X2} {Data1:X2} {Data2:X2}";

    internal static OscMidiMessage FromBits(uint bits) =>
        new((byte)(bits >> 24), (byte)(bits >> 16), (byte)(bits >> 8), (byte)bits);
}
