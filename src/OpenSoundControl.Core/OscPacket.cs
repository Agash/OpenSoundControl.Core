namespace OpenSoundControl.Core;

/// <summary>What one OSC packet carries: an <see cref="OscMessage"/> or an <see cref="OscBundle"/>.</summary>
public closed record OscPacket
{
    /// <summary>The packet's messages in the order they are sent, those of bundles within bundles included.</summary>
    /// <returns>The messages.</returns>
    public IEnumerable<OscMessage> Flatten() =>
        this switch
        {
            OscMessage message => [message],
            OscBundle bundle => bundle.Elements.SelectMany(static element => element.Flatten()),
        };
}
