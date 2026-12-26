using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace OpenSoundControl.Core;

/// <summary>An OSC message: an address and its arguments.</summary>
/// <param name="Address">The address, starting with <c>/</c>; a sender may also give an address pattern.</param>
/// <param name="Arguments">The arguments.</param>
public sealed record OscMessage(string Address, params ImmutableArray<OscArgument> Arguments)
    : OscPacket
{
    /// <summary>Gets the address, starting with <c>/</c>; a sender may also give an address pattern.</summary>
    public string Address
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = OscText.CheckedAddress(value);
        }
    } = OscText.CheckedAddress(Address);

    /// <summary>Gets the arguments.</summary>
    public ImmutableArray<OscArgument> Arguments
    {
        get;
        init => field = value.IsDefault ? [] : value;
    } = Arguments.IsDefault ? [] : Arguments;

    /// <inheritdoc/>
    public bool Equals([NotNullWhen(true)] OscMessage? other) =>
        other is not null
        && string.Equals(Address, other.Address, StringComparison.Ordinal)
        && Arguments.AsSpan().SequenceEqual(other.Arguments.AsSpan());

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        HashCode hash = default;
        hash.Add(Address, StringComparer.Ordinal);
        foreach (OscArgument argument in Arguments)
        {
            hash.Add(argument);
        }

        return hash.ToHashCode();
    }

    /// <inheritdoc/>
    public override string ToString() =>
        Arguments.IsEmpty ? Address : $"{Address} {string.Join(' ', Arguments)}";
}
