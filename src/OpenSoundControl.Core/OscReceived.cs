using System.Net;

namespace OpenSoundControl.Core;

/// <summary>A packet received over UDP, with where it came from.</summary>
/// <param name="Packet">The message or bundle; <see cref="OscPacket.Flatten"/> gives the messages of either.</param>
/// <param name="Sender">The sender's address.</param>
public readonly record struct OscReceived(OscPacket Packet, IPEndPoint Sender);
