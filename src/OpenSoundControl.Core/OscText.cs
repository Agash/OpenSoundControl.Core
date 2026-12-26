namespace OpenSoundControl.Core;

/// <summary>What text an OSC string can carry.</summary>
internal static class OscText
{
    // A null ends an OSC string, so one inside would move everything after it.
    public static string Checked(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Contains('\0', StringComparison.Ordinal)
            ? throw new ArgumentException(
                "An OSC string cannot contain a null character.",
                nameof(text)
            )
            : text;
    }

    public static string CheckedAddress(string address)
    {
        _ = Checked(address);
        return address is ['/', ..]
            ? address
            : throw new ArgumentException(
                $"An OSC address starts with '/': '{address}'.",
                nameof(address)
            );
    }
}
