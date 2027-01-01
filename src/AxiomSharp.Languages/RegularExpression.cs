using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace AxiomSharp.Languages;

/// <summary>The outermost operation of a regular expression.</summary>
public enum RegularKind
{
    /// <summary>No word.</summary>
    Empty,

    /// <summary>The empty word.</summary>
    EmptyWord,

    /// <summary>One letter.</summary>
    Letter,

    /// <summary>One of the parts.</summary>
    Union,

    /// <summary>The parts one after another.</summary>
    Concatenation,

    /// <summary>Any number of repetitions.</summary>
    Star,
}

/// <summary>Regular expressions: the constructors and the letter notation.</summary>
public static class Regular
{
    /// <summary>One letter.</summary>
    public static RegularExpression<TSymbol> Letter<TSymbol>(TSymbol symbol)
        where TSymbol : notnull => new(RegularKind.Letter, symbol, []);

    /// <summary>The empty language.</summary>
    public static RegularExpression<TSymbol> Empty<TSymbol>()
        where TSymbol : notnull => new(RegularKind.Empty, default, []);

    /// <summary>The language of the empty word.</summary>
    public static RegularExpression<TSymbol> EmptyWord<TSymbol>()
        where TSymbol : notnull => new(RegularKind.EmptyWord, default, []);

    /// <summary>The letters of a word one after another.</summary>
    public static RegularExpression<TSymbol> Word<TSymbol>(params IEnumerable<TSymbol> word)
        where TSymbol : notnull
        => word.Select(Letter).Aggregate((RegularExpression<TSymbol>?)null, (a, b) => a is null ? b : a * b) ?? EmptyWord<TSymbol>();

    /// <summary>One of the letters; no letter gives the empty language.</summary>
    public static RegularExpression<TSymbol> AnyOf<TSymbol>(params IEnumerable<TSymbol> letters)
        where TSymbol : notnull
        => letters.Select(Letter).Aggregate((RegularExpression<TSymbol>?)null, (a, b) => a is null ? b : a + b) ?? Empty<TSymbol>();

    /// <summary>
    /// The usual notation for letters: <c>|</c> union, juxtaposition, postfix <c>*</c>, <c>+</c>, <c>?</c>, <c>{n}</c>, brackets,
    /// <c>ε</c> or <c>()</c> for the empty word, <c>∅</c> for the empty language and <c>\</c> before a special character.
    /// </summary>
    /// <exception cref="FormatException">The text is not an expression; the message names the position.</exception>
    public static RegularExpression<char> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var at = 0;
        var depth = 0;
        FormatException Error(string what) => new($"{what} at position {at + 1} of \"{text}\".");

        RegularExpression<char> Alternatives()
        {
            if (++depth > 500)
            {
                throw Error("Too deeply nested");
            }

            var result = Sequence();
            while (at < text.Length && text[at] == '|')
            {
                at++;
                result += Sequence();
            }

            depth--;
            return result;
        }

        RegularExpression<char> Sequence()
        {
            RegularExpression<char>? result = null;
            while (at < text.Length && text[at] is not ('|' or ')'))
            {
                var next = Postfix();
                result = result is null ? next : result * next;
            }

            return result ?? EmptyWord<char>();
        }

        RegularExpression<char> Postfix()
        {
            var result = Atom();
            while (at < text.Length)
            {
                switch (text[at])
                {
                    case '*':
                        result = result.Star();
                        break;
                    case '+':
                        result = result.Plus();
                        break;
                    case '?':
                        result = result.Optional();
                        break;
                    case '{':
                        var close = text.IndexOf('}', at);
                        if (close < 0 || !int.TryParse(text.AsSpan(at + 1, close - at - 1), NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n > 1000)
                        {
                            throw Error("Expected an exponent {n} with n up to 1000");
                        }

                        result = result.Power(n);
                        at = close;
                        break;
                    default:
                        return result;
                }

                at++;
            }

            return result;
        }

        RegularExpression<char> Atom()
        {
            var c = text[at];
            switch (c)
            {
                case '(':
                    at++;
                    var inner = Alternatives();
                    if (at >= text.Length || text[at] != ')')
                    {
                        throw Error("Missing )");
                    }

                    at++;
                    return inner;
                case 'ε':
                    at++;
                    return EmptyWord<char>();
                case '∅':
                    at++;
                    return Empty<char>();
                case '\\':
                    if (++at >= text.Length)
                    {
                        throw Error("Missing character after \\");
                    }

                    return Letter(text[at++]);
                case '*' or '+' or '?' or '{' or '}':
                    throw Error($"Unexpected {c}");
                default:
                    at++;
                    return Letter(c);
            }
        }

        var expression = Alternatives();
        return at == text.Length ? expression : throw Error("Unexpected )");
    }
}

/// <summary>
/// A regular expression over letters of any type: <c>a + b</c> is the union, <c>a * b</c> the concatenation,
/// <see cref="Star"/>, <see cref="Plus"/>, <see cref="Optional"/> and <see cref="Power"/> repeat. Equality compares the form; use
/// <see cref="EquivalentTo"/> for the language.
/// </summary>
public sealed class RegularExpression<TSymbol> : IEquatable<RegularExpression<TSymbol>>
    where TSymbol : notnull
{
    private const int SizeCap = 1_000_000_000;
    private readonly TSymbol? _symbol;
    private readonly int _hash;

    internal RegularExpression(RegularKind kind, TSymbol? symbol, ImmutableArray<RegularExpression<TSymbol>> parts)
    {
        Kind = kind;
        _symbol = symbol;
        Parts = parts;
        long size = 1;
        var hash = default(HashCode);
        hash.Add(kind);
        hash.Add(symbol);
        foreach (var part in parts)
        {
            size += part.Size;
            hash.Add(part._hash);
        }

        Size = (int)Math.Min(size, SizeCap);
        _hash = hash.ToHashCode();
        Nullable = kind switch
        {
            RegularKind.EmptyWord or RegularKind.Star => true,
            RegularKind.Union => parts.Any(p => p.Nullable),
            RegularKind.Concatenation => parts.All(p => p.Nullable),
            _ => false,
        };
    }

    /// <summary>The outermost operation.</summary>
    public RegularKind Kind { get; }

    /// <summary>The operands.</summary>
    public ImmutableArray<RegularExpression<TSymbol>> Parts { get; }

    /// <summary>The letter of <see cref="RegularKind.Letter"/>.</summary>
    public TSymbol Symbol => Kind == RegularKind.Letter ? _symbol! : throw new InvalidOperationException("Not a letter.");

    /// <summary>The number of operations and letters.</summary>
    public int Size { get; }

    /// <summary>Whether the empty word belongs to the language.</summary>
    public bool Nullable { get; }

    /// <summary>Union.</summary>
    public static RegularExpression<TSymbol> operator +(RegularExpression<TSymbol> left, RegularExpression<TSymbol> right) => Combine(RegularKind.Union, left, right);

    /// <summary>Concatenation.</summary>
    public static RegularExpression<TSymbol> operator *(RegularExpression<TSymbol> left, RegularExpression<TSymbol> right) => Combine(RegularKind.Concatenation, left, right);

    /// <summary>Union, as <c>this + other</c>.</summary>
    public RegularExpression<TSymbol> Add(RegularExpression<TSymbol> other) => this + other;

    /// <summary>Concatenation, as <c>this * other</c>.</summary>
    public RegularExpression<TSymbol> Multiply(RegularExpression<TSymbol> other) => this * other;

    /// <summary>Any number of repetitions, also none.</summary>
    public RegularExpression<TSymbol> Star() => new(RegularKind.Star, default, [this]);

    /// <summary>At least one repetition: <c>x x*</c>.</summary>
    public RegularExpression<TSymbol> Plus() => this * Star();

    /// <summary>The empty word or one repetition.</summary>
    public RegularExpression<TSymbol> Optional() => Regular.EmptyWord<TSymbol>() + this;

    /// <summary>Exactly <paramref name="count"/> repetitions.</summary>
    public RegularExpression<TSymbol> Power(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, 1000);
        if ((long)Size * count > 1_000_000)
        {
            throw new StateLimitException("The power would have more than a million letters and operations.");
        }

        var result = Regular.EmptyWord<TSymbol>();
        for (var i = 0; i < count; i++)
        {
            result = i == 0 ? this : result * this;
        }

        return result;
    }

    /// <summary>
    /// Applies laws that hold in every Kleene algebra until nothing changes: units and zero, idempotence, <c>(x*)* = x*</c>,
    /// <c>(ε|x)* = x*</c>, <c>x* x* = x*</c>, <c>ε | x x* = x*</c> and <c>ε</c> or <c>x</c> absorbed by <c>x*</c>. It does not find a
    /// shortest expression.
    /// </summary>
    public RegularExpression<TSymbol> Simplify()
    {
        var done = new Dictionary<RegularExpression<TSymbol>, RegularExpression<TSymbol>>(ReferenceEqualityComparer.Instance);
        RegularExpression<TSymbol> Visit(RegularExpression<TSymbol> e)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            return e.Parts.IsEmpty ? e : done.TryGetValue(e, out var known) ? known : done[e] = Rewrite(e.Kind, [.. e.Parts.Select(Visit)]);
        }

        return Visit(this);
    }

    // one node whose parts are already simple
    internal static RegularExpression<TSymbol> Rewrite(RegularKind kind, IReadOnlyList<RegularExpression<TSymbol>> parts)
    {
        if (kind == RegularKind.Star)
        {
            var x = parts[0];
            if (x.Kind is RegularKind.Empty or RegularKind.EmptyWord)
            {
                return Regular.EmptyWord<TSymbol>();
            }

            if (x.Kind == RegularKind.Union && x.Parts.Any(p => p.Kind is RegularKind.EmptyWord or RegularKind.Star))
            {
                return Rewrite(kind, [Rewrite(RegularKind.Union, [.. x.Parts.Where(p => p.Kind != RegularKind.EmptyWord).Select(p => p.Kind == RegularKind.Star ? p.Parts[0] : p)])]);
            }

            return x.Kind == RegularKind.Star ? x : x.Star();
        }

        var list = new List<RegularExpression<TSymbol>>();
        foreach (var p in parts.SelectMany(p => p.Kind == kind ? p.Parts : [p]))
        {
            if (kind == RegularKind.Concatenation)
            {
                if (p.Kind == RegularKind.Empty)
                {
                    return Regular.Empty<TSymbol>();
                }

                if (p.Kind == RegularKind.EmptyWord || (p.Kind == RegularKind.Star && list.Count > 0 && list[^1].Equals(p)))
                {
                    continue;
                }
            }
            else if (p.Kind == RegularKind.Empty || list.Contains(p))
            {
                continue;
            }

            list.Add(p);
        }

        if (kind == RegularKind.Union)
        {
            var stars = list.Where(p => p.Kind == RegularKind.Star).ToList();
            list.RemoveAll(p => stars.Any(s => s.Parts[0].Equals(p)));

            // ε | x x*  and  ε | x* x  are x*
            var emptyWord = list.FindIndex(p => p.Kind == RegularKind.EmptyWord);
            var plus = list.FindIndex(p => p.PlusBase() is not null);
            if (emptyWord >= 0 && plus >= 0)
            {
                list[plus] = list[plus].PlusBase()!;
                return Rewrite(kind, list);
            }

            if (list.Any(p => p.Kind != RegularKind.EmptyWord && p.Nullable))
            {
                list.RemoveAll(p => p.Kind == RegularKind.EmptyWord);
            }
        }

        return list.Count switch
        {
            0 => kind == RegularKind.Union ? Regular.Empty<TSymbol>() : Regular.EmptyWord<TSymbol>(),
            1 => list[0],
            _ => new(kind, default, [.. list]),
        };
    }

    // x* if this is x x* or x* x
    private RegularExpression<TSymbol>? PlusBase()
    {
        if (Kind != RegularKind.Concatenation)
        {
            return null;
        }

        static bool Matches(RegularExpression<TSymbol> star, IEnumerable<RegularExpression<TSymbol>> rest)
            => star.Kind == RegularKind.Star && rest.SequenceEqual(star.Parts[0].Kind == RegularKind.Concatenation ? star.Parts[0].Parts : [star.Parts[0]]);

        return Matches(Parts[^1], Parts.Take(Parts.Length - 1)) ? Parts[^1] : Matches(Parts[0], Parts.Skip(1)) ? Parts[0] : null;
    }

    /// <summary>The letters that occur, in order of first occurrence.</summary>
    public IReadOnlyList<TSymbol> Letters()
    {
        var seen = new HashSet<TSymbol>();
        var result = new List<TSymbol>();
        var visited = new HashSet<RegularExpression<TSymbol>>(ReferenceEqualityComparer.Instance);
        var open = new Stack<RegularExpression<TSymbol>>([this]);
        while (open.TryPop(out var e))
        {
            if (!visited.Add(e))
            {
                continue;
            }

            if (e.Kind == RegularKind.Letter && seen.Add(e._symbol!))
            {
                result.Add(e._symbol!);
            }

            for (var i = e.Parts.Length - 1; i >= 0; i--)
            {
                open.Push(e.Parts[i]);
            }
        }

        return result;
    }

    /// <summary>
    /// The position automaton (Glushkov): one start state and one state per occurrence of a letter. Without an alphabet the
    /// letters of the expression form it.
    /// </summary>
    /// <exception cref="ArgumentException">A letter of the expression is missing in the given alphabet.</exception>
    /// <exception cref="StateLimitException">More letter occurrences than the limit allows.</exception>
    public FiniteAutomaton<TSymbol> ToAutomaton(IEnumerable<TSymbol>? alphabet = null, LanguageLimit? limit = null)
    {
        var bound = LanguageLimit.Or(limit);
        ImmutableArray<TSymbol> letters = [.. alphabet ?? Letters()];
        var index = letters.Select((s, k) => (s, k)).ToDictionary(x => x.s, x => x.k);
        var positions = new List<int>();
        var follow = new List<HashSet<int>>();
        long moves = 0;
        void Follow(int position, List<int> targets)
        {
            var before = follow[position].Count;
            follow[position].UnionWith(targets);
            moves += follow[position].Count - before;

            // the moves can be quadratic in the positions; allow a hundred per state of the limit
            bound.Check((int)Math.Min(moves / 100, int.MaxValue));
        }


        (List<int> First, List<int> Last, bool Nullable) Visit(RegularExpression<TSymbol> e)
        {
            bound.Cancellation.ThrowIfCancellationRequested();
            RuntimeHelpers.EnsureSufficientExecutionStack();
            switch (e.Kind)
            {
                case RegularKind.Letter:
                    positions.Add(index.TryGetValue(e._symbol!, out var k) ? k : throw new ArgumentException($"The letter {e._symbol} is not in the alphabet.", nameof(alphabet)));
                    follow.Add([]);
                    bound.Check(positions.Count);
                    return ([positions.Count - 1], [positions.Count - 1], false);
                case RegularKind.Union:
                    var parts = e.Parts.Select(Visit).ToList();
                    return ([.. parts.SelectMany(p => p.First)], [.. parts.SelectMany(p => p.Last)], e.Nullable);
                case RegularKind.Concatenation:
                    List<int> first = [], last = [];
                    var open = true;
                    foreach (var part in e.Parts)
                    {
                        var next = Visit(part);
                        foreach (var p in last)
                        {
                            Follow(p, next.First);
                        }

                        if (open)
                        {
                            first.AddRange(next.First);
                        }

                        open &= next.Nullable;
                        last = next.Nullable ? [.. last, .. next.Last] : next.Last;
                    }

                    return (first, last, e.Nullable);
                case RegularKind.Star:
                    var inner = Visit(e.Parts[0]);
                    foreach (var p in inner.Last)
                    {
                        Follow(p, inner.First);
                    }

                    return (inner.First, inner.Last, true);
                default:
                    return ([], [], e.Nullable);
            }
        }

        var whole = Visit(this);
        var builder = new AutomatonBuilder<TSymbol>(letters);
        var start = builder.Add(whole.Nullable);
        var states = positions.Select((_, i) => builder.Add(whole.Last.Contains(i))).ToList();
        builder.Start(start);
        foreach (var p in whole.First)
        {
            builder.On(start, states[p], letters[positions[p]]);
        }

        for (var p = 0; p < positions.Count; p++)
        {
            foreach (var q in follow[p])
            {
                builder.On(states[p], states[q], letters[positions[q]]);
            }
        }

        return builder.Build();
    }

    /// <summary>Whether the word belongs to the language.</summary>
    public bool Matches(params IEnumerable<TSymbol> word)
    {
        ImmutableArray<TSymbol> letters = [.. word];
        return ToAutomaton(Letters().Concat(letters).Distinct()).Accepts(letters);
    }

    /// <summary>Whether both denote the same language over the letters of both, else a shortest word in exactly one.</summary>
    public LanguageComparison<TSymbol> EquivalentTo(RegularExpression<TSymbol> other, LanguageLimit? limit = null)
    {
        ArgumentNullException.ThrowIfNull(other);
        ImmutableArray<TSymbol> letters = [.. Letters().Concat(other.Letters()).Distinct()];
        return ToAutomaton(letters, limit).EquivalentTo(other.ToAutomaton(letters, limit), limit);
    }

    /// <summary>Equality of the form.</summary>
    public bool Equals(RegularExpression<TSymbol>? other)
        => ReferenceEquals(this, other) || (other is not null && other._hash == _hash && other.Kind == Kind && other.Size == Size
            && EqualityComparer<TSymbol>.Default.Equals(other._symbol, _symbol) && other.Parts.SequenceEqual(Parts));

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as RegularExpression<TSymbol>);

    /// <inheritdoc/>
    public override int GetHashCode() => _hash;

    /// <summary>The usual notation with as few brackets as needed; <see cref="Regular.Parse"/> reads it back.</summary>
    public override string ToString() => Print(latex: false);

    /// <summary>LaTeX with <c>\mid</c> for the union.</summary>
    public string ToLatex() => Print(latex: true);

    private static RegularExpression<TSymbol> Combine(RegularKind kind, RegularExpression<TSymbol> left, RegularExpression<TSymbol> right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        ImmutableArray<RegularExpression<TSymbol>> parts =
            [.. left.Kind == kind ? left.Parts : [left], .. right.Kind == kind ? right.Parts : [right]];
        return new(kind, default, parts);
    }

    private string Print(bool latex)
    {
        var text = new StringBuilder();

        // level: 0 union, 1 concatenation, 2 operand of a postfix operator
        void Write(RegularExpression<TSymbol> e, int level)
        {
            RuntimeHelpers.EnsureSufficientExecutionStack();
            if (text.Length > 1_000_000)
            {
                throw new StateLimitException("The expression is too long to print.");
            }

            var plusOrOptional = e.Kind == RegularKind.Union && e.Parts.Length == 2 && e.Parts[0].Kind == RegularKind.EmptyWord;
            var own = e.Kind == RegularKind.Union ? (plusOrOptional ? 2 : 0) : e.Kind == RegularKind.Concatenation ? 1 : 2;
            var brackets = own < level;
            if (brackets)
            {
                text.Append(latex ? "\\left(" : "(");
            }

            switch (e.Kind)
            {
                case RegularKind.Empty:
                    text.Append(latex ? "\\emptyset " : "∅");
                    break;
                case RegularKind.EmptyWord:
                    text.Append(latex ? "\\varepsilon " : "ε");
                    break;
                case RegularKind.Letter:
                    var letter = Convert.ToString(e._symbol, CultureInfo.InvariantCulture) ?? string.Empty;
                    if (letter.Length > 1)
                    {
                        letter = latex ? $"\\mathrm{{{letter}}}" : $"⟨{letter}⟩";
                    }
                    else if ("|*+?(){}\\ε∅".Contains(letter, StringComparison.Ordinal))
                    {
                        letter = latex && letter == "\\" ? "\\backslash " : "\\" + letter;
                    }

                    text.Append(letter);
                    break;
                case RegularKind.Union when plusOrOptional:
                    // a postfix operator after another one still needs brackets
                    Write(e.Parts[1], IsPostfix(e.Parts[1]) ? 3 : 2);
                    text.Append(latex ? "^{?}" : "?");
                    break;
                case RegularKind.Union:
                    for (var i = 0; i < e.Parts.Length; i++)
                    {
                        text.Append(i == 0 ? string.Empty : latex ? " \\mid " : "|");
                        Write(e.Parts[i], 1);
                    }

                    break;
                case RegularKind.Concatenation:
                    foreach (var part in e.Parts)
                    {
                        Write(part, 2);
                    }

                    break;
                default:
                    Write(e.Parts[0], 2);
                    text.Append(latex ? "^{*}" : "*");
                    break;
            }

            if (brackets)
            {
                text.Append(latex ? "\\right)" : ")");
            }
        }

        static bool IsPostfix(RegularExpression<TSymbol> e) => e.Kind == RegularKind.Union && e.Parts.Length == 2 && e.Parts[0].Kind == RegularKind.EmptyWord;

        Write(this, 0);
        return text.ToString();
    }
}
