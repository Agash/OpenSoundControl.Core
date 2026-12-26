using System.Diagnostics.CodeAnalysis;

namespace OpenSoundControl.Core.Tests;

/// <summary>A typed protocol message, as a protocol library declares one.</summary>
internal sealed record SmileMessage(float Value) : IOscMessage<SmileMessage>
{
    public static string Address => "/avatar/parameters/Smile";

    public static bool TryRead(OscMessage message, [NotNullWhen(true)] out SmileMessage? value)
    {
        value =
            message.Arguments is [var first] && first.TryGetSingle(out float smile)
                ? new SmileMessage(smile)
                : null;
        return value is not null;
    }

    public OscMessage ToOsc() => new(Address, Value);
}
