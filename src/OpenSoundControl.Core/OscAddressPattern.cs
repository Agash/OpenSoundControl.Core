using System.Buffers;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace OpenSoundControl.Core;

/// <summary>
/// An OSC address pattern: <c>?</c> one character, <c>*</c> any run of characters within a part, <c>[abc]</c>,
/// <c>[a-z]</c> and <c>[!a-z]</c> character sets, <c>{foo,bar}</c> alternatives, and OSC 1.1's <c>//</c>, which matches
/// any number of parts. Only <c>//</c> matches across a <c>/</c>.
/// </summary>
public sealed class OscAddressPattern
{
    private const int StackLimit = 256;
    private static readonly SearchValues<char> _special = SearchValues.Create("?*[{");

    private readonly ImmutableArray<Step> _steps;

    private OscAddressPattern(string pattern, ImmutableArray<Step> steps)
    {
        Pattern = pattern;
        _steps = steps;
    }

    private enum StepKind
    {
        /// <summary>One of some texts; a single one for plain text.</summary>
        Text,

        /// <summary>One character that is in a set, or not in it.</summary>
        Character,

        /// <summary>Any run of characters within a part.</summary>
        Run,

        /// <summary>A slash, any number of parts, and a slash when there are any.</summary>
        Parts,
    }

    /// <summary>Gets the pattern text.</summary>
    public string Pattern { get; }

    /// <summary>Whether the text uses any pattern syntax.</summary>
    /// <param name="address">An address or pattern.</param>
    /// <returns>Whether it is a pattern.</returns>
    public static bool IsPattern(string address)
    {
        ArgumentNullException.ThrowIfNull(address);
        return address.AsSpan().ContainsAny(_special)
            || address.Contains("//", StringComparison.Ordinal);
    }

    /// <summary>Reads a pattern.</summary>
    /// <param name="pattern">The pattern, starting with <c>/</c>.</param>
    /// <returns>The pattern.</returns>
    /// <exception cref="FormatException">The text does not start with <c>/</c>, or leaves a bracket open.</exception>
    public static OscAddressPattern Parse(string pattern) =>
        TryParse(pattern, out OscAddressPattern? parsed)
            ? parsed
            : throw new FormatException(
                $"An OSC address pattern starts with '/' and closes every '[' and '{{': '{pattern}'."
            );

    /// <summary>Reads a pattern, when the text is one.</summary>
    /// <param name="pattern">The pattern, starting with <c>/</c>.</param>
    /// <param name="parsed">The pattern.</param>
    /// <returns>Whether it is one.</returns>
    public static bool TryParse(string pattern, [NotNullWhen(true)] out OscAddressPattern? parsed)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        parsed = null;
        if (pattern is not ['/', ..])
        {
            return false;
        }

        ImmutableArray<Step>.Builder steps = ImmutableArray.CreateBuilder<Step>();
        ReadOnlySpan<char> rest = pattern;
        while (!rest.IsEmpty)
        {
            if (Step.Read(ref rest) is not { } step)
            {
                return false;
            }

            steps.Add(step);
        }

        parsed = new OscAddressPattern(pattern, steps.ToImmutable());
        return true;
    }

    /// <summary>Whether an address matches.</summary>
    /// <param name="address">The address.</param>
    /// <returns>Whether it matches.</returns>
    /// <remarks>
    /// Patterns arrive from the network, so the time is bounded by the length of the pattern times that of the address:
    /// each step turns the positions reached so far into the next ones, without backtracking.
    /// </remarks>
    public bool IsMatch(string address)
    {
        ArgumentNullException.ThrowIfNull(address);
        int size = address.Length + 1;
        Span<bool> reached = size <= StackLimit ? stackalloc bool[size] : new bool[size];
        Span<bool> next = size <= StackLimit ? stackalloc bool[size] : new bool[size];
        reached.Clear();
        reached[0] = true;
        foreach (Step step in _steps)
        {
            next.Clear();
            step.Advance(address, reached, next);
            next.CopyTo(reached);
        }

        return reached[^1];
    }

    /// <inheritdoc/>
    public override string ToString() => Pattern;

    private sealed record Step(StepKind Kind, ImmutableArray<string> Texts, bool IsNegated = false)
    {
        public static Step? Read(ref ReadOnlySpan<char> rest)
        {
            if (rest.StartsWith("//"))
            {
                rest = rest.TrimStart('/');
                return new Step(StepKind.Parts, []);
            }

            switch (rest[0])
            {
                case '*':
                    rest = rest.TrimStart('*');
                    return new Step(StepKind.Run, []);
                case '?':
                    rest = rest[1..];
                    return new Step(StepKind.Character, [string.Empty], IsNegated: true);
                case '[':
                    if (ReadTo(']', ref rest) is not { } set)
                    {
                        return null;
                    }

                    bool isNegated = set is ['!', ..];
                    return new Step(StepKind.Character, [isNegated ? set[1..] : set], isNegated);
                case '{':
                    return ReadTo('}', ref rest) is { } texts
                        ? new Step(StepKind.Text, [.. texts.Split(',')])
                        : null;
                default:
                    int length = PlainLength(rest);
                    Step plain = new(StepKind.Text, [rest[..length].ToString()]);
                    rest = rest[length..];
                    return plain;
            }
        }

        public void Advance(ReadOnlySpan<char> text, ReadOnlySpan<bool> from, Span<bool> to)
        {
            // Whether a run, or a run of parts, that started earlier still goes on.
            bool isOpen = false;
            for (int at = 0; at < from.Length; at++)
            {
                switch (Kind)
                {
                    case StepKind.Text when from[at]:
                        foreach (string option in Texts)
                        {
                            if (text[at..].StartsWith(option))
                            {
                                to[at + option.Length] = true;
                            }
                        }

                        break;
                    case StepKind.Character when from[at] && at < text.Length && Accepts(text[at]):
                        to[at + 1] = true;
                        break;
                    case StepKind.Run:
                        isOpen = from[at] || (isOpen && text[at - 1] != '/');
                        to[at] = isOpen;
                        break;
                    case StepKind.Parts:
                        isOpen |= from[at] && at < text.Length && text[at] == '/';
                        if (isOpen && at < text.Length && text[at] == '/')
                        {
                            to[at + 1] = true;
                        }

                        break;
                }
            }
        }

        private static int PlainLength(ReadOnlySpan<char> rest)
        {
            int special = rest.IndexOfAny(_special);
            int parts = rest.IndexOf("//");
            int length = special < 0 ? rest.Length : special;
            return parts < 0 ? length : Math.Min(length, parts);
        }

        private static string? ReadTo(char close, ref ReadOnlySpan<char> rest)
        {
            int end = rest.IndexOf(close);
            if (end < 0)
            {
                return null;
            }

            string inside = rest[1..end].ToString();
            rest = rest[(end + 1)..];
            return inside;
        }

        private bool Accepts(char character)
        {
            string set = Texts[0];
            bool isIn = false;
            for (int i = 0; i < set.Length; i++)
            {
                if (i + 2 < set.Length && set[i + 1] == '-')
                {
                    isIn |= character >= set[i] && character <= set[i + 2];
                    i += 2;
                }
                else
                {
                    isIn |= set[i] == character;
                }
            }

            return character != '/' && isIn != IsNegated;
        }
    }
}
