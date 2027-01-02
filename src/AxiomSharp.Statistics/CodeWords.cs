namespace AxiomSharp.Statistics;

/// <summary>
/// A code word: a finite sequence of digits $0,\dots,r-1$ with $r\le36$. Two words with the same digits are equal.
/// </summary>
public readonly struct CodeWord : IEquatable<CodeWord>
{
    private const string Symbols = "0123456789abcdefghijklmnopqrstuvwxyz";

    /// <summary>The largest number of digit values ($36$).</summary>
    public const int MaxRadix = 36;

    private readonly string? _text;

    private CodeWord(string text) => _text = text;

    /// <summary>The empty word (also the default value).</summary>
    public static CodeWord Empty => default;

    /// <summary>The number of digits.</summary>
    public int Length => _text?.Length ?? 0;

    /// <summary>The digit at a position.</summary>
    public int this[int index] => Symbols.IndexOf(Text[index]);

    private string Text => _text ?? "";

    /// <summary>The word of the digits, e.g. <c>CodeWord.Of(1, 0, 1)</c>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A digit is not in $0,\dots,35$.</exception>
    public static CodeWord Of(params ReadOnlySpan<int> digits)
    {
        var chars = new char[digits.Length];
        for (int i = 0; i < digits.Length; i++)
        {
            if ((uint)digits[i] >= MaxRadix)
            {
                throw new ArgumentOutOfRangeException(nameof(digits), digits[i], "A digit lies in 0..35.");
            }

            chars[i] = Symbols[digits[i]];
        }

        return new CodeWord(new string(chars));
    }

    /// <summary>Reads a word written with the digits <c>0-9</c> and <c>a-z</c> (for input from files or users).</summary>
    public static CodeWord Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        foreach (var c in text)
        {
            if (Symbols.IndexOf(c) < 0)
            {
                throw new FormatException($"'{c}' is not a digit of a code word.");
            }
        }

        return new CodeWord(text);
    }

    /// <summary>The word followed by another one.</summary>
    public static CodeWord operator +(CodeWord first, CodeWord second) => new(first.Text + second.Text);

    /// <summary>Whether the word begins with <paramref name="prefix"/>.</summary>
    public bool StartsWith(CodeWord prefix) => Text.StartsWith(prefix.Text, StringComparison.Ordinal);

    /// <summary>The word without its first <paramref name="count"/> digits.</summary>
    public CodeWord Skip(int count) => new(Text[count..]);

    /// <inheritdoc/>
    public bool Equals(CodeWord other) => string.Equals(Text, other.Text, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is CodeWord other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Text);

    /// <summary>Equality of the digits.</summary>
    public static bool operator ==(CodeWord a, CodeWord b) => a.Equals(b);

    /// <summary>Inequality of the digits.</summary>
    public static bool operator !=(CodeWord a, CodeWord b) => !a.Equals(b);

    /// <summary>The digits; the empty word prints as $\varepsilon$.</summary>
    public override string ToString() => Length == 0 ? "ε" : Text;
}

/// <summary>Whether a list of code words can be split back into words in only one way.</summary>
public enum Decodability
{
    /// <summary>Not decided (the value of a default result).</summary>
    Unknown = 0,

    /// <summary>Every sequence of words has exactly one parsing.</summary>
    UniquelyDecodable,

    /// <summary>Some sequence has two parsings; see the counterexample.</summary>
    Ambiguous,
}

/// <summary>The decision on unique decodability with a counterexample if there is one.</summary>
/// <param name="Status">The decision.</param>
/// <param name="Counterexample">A shortest word with two parsings, or null.</param>
/// <param name="First">The indices of the code words of one parsing.</param>
/// <param name="Second">The indices of the code words of another parsing.</param>
public sealed partial record DecodabilityResult(Decodability Status, CodeWord? Counterexample, ImmutableArray<int> First, ImmutableArray<int> Second);

/// <summary>Properties of a list of code words: Kraft sum, prefix freedom and unique decodability.</summary>
public static class CodeWordLists
{
    /// <summary>
    /// The Kraft sum $\sum_i r^{-\ell_i}$ of word lengths over $r$ digits. Every uniquely decodable code has a sum of at
    /// most $1$, and for lengths with a sum of at most $1$ a prefix code exists.
    /// </summary>
    public static Rational KraftSum(ReadOnlySpan<int> lengths, int radix = 2)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(radix, 2);
        var sum = Rational.Zero;
        foreach (var length in lengths)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(length, nameof(lengths));
            sum += new Rational(1, System.Numerics.BigInteger.Pow(radix, length));
        }

        return sum;
    }

    /// <summary>Whether no word is the beginning of another one (equal words count).</summary>
    public static bool IsPrefixFree(ReadOnlySpan<CodeWord> words)
    {
        for (int i = 0; i < words.Length; i++)
        {
            for (int j = 0; j < words.Length; j++)
            {
                if (i != j && words[j].StartsWith(words[i]))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Decides unique decodability by following the dangling suffixes: starting with two parsings whose first words
    /// differ, the part by which one parsing is ahead is a suffix of a code word, so only finitely many states exist.
    /// A state with nothing left over is an ambiguity; if none is reached, the code is uniquely decodable. The search is
    /// ordered by the length of the parsed word, so the counterexample is a shortest one.
    /// </summary>
    public static DecodabilityResult UniquelyDecodable(params ReadOnlySpan<CodeWord> words)
    {
        var list = words.ToArray();
        for (int i = 0; i < list.Length; i++)
        {
            // the empty word can be repeated any number of times
            if (list[i].Length == 0)
            {
                return new DecodabilityResult(Decodability.Ambiguous, list[i], [i], [i, i]);
            }
        }

        // state: the dangling suffix and the two parsings, the first one being ahead by the suffix
        var queue = new PriorityQueue<(CodeWord Suffix, ImmutableList<int> Ahead, ImmutableList<int> Behind), int>();
        for (int i = 0; i < list.Length; i++)
        {
            for (int j = 0; j < list.Length; j++)
            {
                if (i != j && list[i].StartsWith(list[j]))
                {
                    queue.Enqueue((list[i].Skip(list[j].Length), [i], [j]), list[i].Length);
                }
            }
        }

        var seen = new HashSet<CodeWord>();
        while (queue.TryDequeue(out var state, out var length))
        {
            var (rest, ahead, behind) = state;
            if (rest.Length == 0)
            {
                var word = ahead.Aggregate(CodeWord.Empty, (w, i) => w + list[i]);
                return new DecodabilityResult(Decodability.Ambiguous, word, [.. ahead], [.. behind]);
            }

            if (!seen.Add(rest))
            {
                continue;
            }

            for (int i = 0; i < list.Length; i++)
            {
                if (rest.StartsWith(list[i]))
                {
                    // the shorter parsing catches up but stays behind
                    queue.Enqueue((rest.Skip(list[i].Length), ahead, behind.Add(i)), length);
                }
                else if (list[i].StartsWith(rest))
                {
                    // the shorter parsing overtakes
                    var over = list[i].Skip(rest.Length);
                    queue.Enqueue((over, behind.Add(i), ahead), length + over.Length);
                }
            }
        }

        return new DecodabilityResult(Decodability.UniquelyDecodable, null, [], []);
    }
}
