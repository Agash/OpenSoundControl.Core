using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace OpenSoundControl.Core;

/// <summary>An OSC bundle: packets that belong together, with one time tag.</summary>
/// <param name="TimeTag">
/// When they apply. OSC 1.0 asks the receiver to wait until then; OSC 1.1 leaves the meaning to the two sides, as some
/// senders state when the data was measured. This library hands the time tag on and does not wait.
/// </param>
/// <param name="Elements">The messages and bundles.</param>
public sealed record OscBundle(OscTimeTag TimeTag, params ImmutableArray<OscPacket> Elements)
    : OscPacket
{
    /// <summary>Gets the messages and bundles.</summary>
    public ImmutableArray<OscPacket> Elements
    {
        get;
        init => field = value.IsDefault ? [] : value;
    } = Elements.IsDefault ? [] : Elements;

    /// <inheritdoc/>
    public bool Equals([NotNullWhen(true)] OscBundle? other) =>
        other is not null
        && TimeTag == other.TimeTag
        && Elements.AsSpan().SequenceEqual(other.Elements.AsSpan());

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(TimeTag);
        foreach (OscPacket element in Elements)
        {
            hash.Add(element);
        }

        return hash.ToHashCode();
    }

    /// <inheritdoc/>
    public override string ToString() => $"#bundle {TimeTag} [{string.Join(", ", Elements)}]";
}
