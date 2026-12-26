namespace OpenSoundControl.Core;

/// <summary>How packets are told apart in a stream (TCP, a serial port, a file).</summary>
public enum OscStreamFraming
{
    /// <summary>SLIP (RFC 1055) with an END on both sides of a packet, as OSC 1.1 requires.</summary>
    Slip,

    /// <summary>The packet's size as an int32 before it, as OSC 1.0 describes.</summary>
    LengthPrefix,
}
