using System.Diagnostics.CodeAnalysis;

namespace OpenSoundControl.Core;

/// <summary>
/// A typed message of a protocol on OSC (a VMC or VRChat message, say): its fixed address, and how it is read from and
/// written to an <see cref="OscMessage"/>. Static members let a router dispatch to it without reflection.
/// </summary>
/// <typeparam name="TSelf">The message type.</typeparam>
public interface IOscMessage<TSelf>
    where TSelf : IOscMessage<TSelf>
{
    /// <summary>Gets the address the message is sent on.</summary>
    static abstract string Address { get; }

    /// <summary>Reads the message, when the arguments fit.</summary>
    /// <param name="message">The OSC message.</param>
    /// <param name="value">The typed message.</param>
    /// <returns>Whether it was this message.</returns>
    static abstract bool TryRead(OscMessage message, [NotNullWhen(true)] out TSelf? value);

    /// <summary>The OSC message to send.</summary>
    /// <returns>The message.</returns>
    OscMessage ToOsc();
}
