using System.Globalization;

namespace OpenSoundControl.Core;

/// <summary>An OSC time tag, an NTP timestamp: seconds in the high 32 bits, their fraction in the low 32.</summary>
/// <param name="Value">The raw 64-bit value.</param>
public readonly record struct OscTimeTag(ulong Value)
{
    // The seconds count from 1900 and wrap in February 2036. As RFC 4330 section 3 has it, a value with the top bit
    // set lies before the wrap and one without lies after it, which covers 1968 to 2104.
    private static readonly DateTimeOffset _firstEra = new(1900, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _secondEra = _firstEra.AddSeconds(1L << 32);

    /// <summary>Gets the special value 1: process immediately.</summary>
    public static OscTimeTag Immediately { get; } = new(1);

    /// <summary>The time tag for an instant.</summary>
    /// <param name="time">The instant, between 1968 and 2104.</param>
    /// <returns>The time tag.</returns>
    public static OscTimeTag FromDateTimeOffset(DateTimeOffset time)
    {
        long ticks = (time - _firstEra).Ticks;
        ulong seconds = (ulong)(ticks / TimeSpan.TicksPerSecond);
        ulong rest = (ulong)(ticks % TimeSpan.TicksPerSecond);
        ulong fraction = ((rest << 32) + (TimeSpan.TicksPerSecond / 2)) / TimeSpan.TicksPerSecond;
        return new((seconds << 32) | fraction);
    }

    /// <summary>The instant the time tag names.</summary>
    /// <returns>The instant, or null for <see cref="Immediately"/>.</returns>
    public DateTimeOffset? ToDateTimeOffset()
    {
        if (this == Immediately)
        {
            return null;
        }

        ulong ticks = (((Value & uint.MaxValue) * TimeSpan.TicksPerSecond) + (1UL << 31)) >> 32;
        DateTimeOffset era = Value >> 63 == 0 ? _secondEra : _firstEra;
        return era.AddSeconds(Value >> 32).AddTicks((long)ticks);
    }

    /// <inheritdoc/>
    public override string ToString() =>
        ToDateTimeOffset()?.ToString("O", CultureInfo.InvariantCulture) ?? "immediately";
}
