namespace AxiomSharp.Languages;

/// <summary>A nonterminal of a grammar. It is an object; the name is only for display.</summary>
public sealed class Nonterminal
{
    private Nonterminal(string name) => Name = name;

    /// <summary>The label.</summary>
    public string Name { get; }

    /// <summary>A new nonterminal, named after the variable it is assigned to: <c>var sum = Nonterminal.New();</c>.</summary>
    [CapturesName]
    public static Nonterminal New(string? name = null) => new(name ?? "N");

    /// <summary>The label.</summary>
    public override string ToString() => Name;
}

/// <summary>One symbol of a right-hand side: a terminal letter or a nonterminal.</summary>
public readonly struct GrammarSymbol<T> : IEquatable<GrammarSymbol<T>>
    where T : notnull
{
    private readonly T? _terminal;

    /// <summary>A terminal.</summary>
    public GrammarSymbol(T terminal)
    {
        ArgumentNullException.ThrowIfNull(terminal);
        _terminal = terminal;
    }

    /// <summary>A nonterminal.</summary>
    public GrammarSymbol(Nonterminal nonterminal)
    {
        ArgumentNullException.ThrowIfNull(nonterminal);
        Nonterminal = nonterminal;
    }

    /// <summary>The nonterminal, null for a terminal.</summary>
    public Nonterminal? Nonterminal { get; }

    /// <summary>Whether this is a letter of the language.</summary>
    public bool IsTerminal => Nonterminal is null;

    /// <summary>The letter.</summary>
    /// <exception cref="InvalidOperationException">The symbol is a nonterminal.</exception>
    public T Terminal => Nonterminal is null && _terminal is not null ? _terminal : throw new InvalidOperationException($"{this} is not a terminal.");

    /// <summary>A terminal.</summary>
    public static implicit operator GrammarSymbol<T>(T terminal) => new(terminal);

    /// <summary>A nonterminal.</summary>
    public static implicit operator GrammarSymbol<T>(Nonterminal nonterminal) => new(nonterminal);

    /// <summary>The same letter or the same nonterminal.</summary>
    public bool Equals(GrammarSymbol<T> other) =>
        ReferenceEquals(Nonterminal, other.Nonterminal) && (Nonterminal is not null || EqualityComparer<T>.Default.Equals(_terminal, other._terminal));

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is GrammarSymbol<T> other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => Nonterminal?.GetHashCode() ?? _terminal?.GetHashCode() ?? 0;

    /// <summary>Equal symbols.</summary>
    public static bool operator ==(GrammarSymbol<T> a, GrammarSymbol<T> b) => a.Equals(b);

    /// <summary>Different symbols.</summary>
    public static bool operator !=(GrammarSymbol<T> a, GrammarSymbol<T> b) => !a.Equals(b);

    /// <summary>The letter or the name.</summary>
    public override string ToString() => Nonterminal?.Name ?? _terminal?.ToString() ?? "";
}

/// <summary>A right-hand side, written as a collection: <c>['a', s, 'b']</c>; <c>[]</c> is the empty word.</summary>
[System.Runtime.CompilerServices.CollectionBuilder(typeof(RightHandSides), nameof(RightHandSides.Create))]
public sealed class Sentence<T> : IEnumerable<GrammarSymbol<T>>
    where T : notnull
{
    internal Sentence(ImmutableArray<GrammarSymbol<T>> symbols) => Symbols = symbols;

    /// <summary>The symbols from left to right.</summary>
    public ImmutableArray<GrammarSymbol<T>> Symbols { get; }

    /// <summary>Either of two right-hand sides.</summary>
    public static Alternatives<T> operator |(Sentence<T> a, Sentence<T> b) => new([a, b]);

    /// <summary>The symbols.</summary>
    public IEnumerator<GrammarSymbol<T>> GetEnumerator() => ((IEnumerable<GrammarSymbol<T>>)Symbols).GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>The symbols separated by spaces, ε for the empty word.</summary>
    public override string ToString() => Symbols.IsEmpty ? "ε" : string.Join(' ', Symbols);
}

/// <summary>The alternatives of a nonterminal, written <c>[['a', s], []]</c> or with <c>|</c>.</summary>
[System.Runtime.CompilerServices.CollectionBuilder(typeof(RightHandSides), nameof(RightHandSides.Choose))]
public sealed class Alternatives<T> : IEnumerable<Sentence<T>>
    where T : notnull
{
    internal Alternatives(ImmutableArray<Sentence<T>> sentences) => Sentences = sentences;

    /// <summary>The right-hand sides.</summary>
    public ImmutableArray<Sentence<T>> Sentences { get; }

    /// <summary>One more alternative.</summary>
    public static Alternatives<T> operator |(Alternatives<T> a, Sentence<T> b) => new(a.Sentences.Add(b));

    /// <summary>The right-hand sides.</summary>
    public IEnumerator<Sentence<T>> GetEnumerator() => ((IEnumerable<Sentence<T>>)Sentences).GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>The alternatives separated by bars.</summary>
    public override string ToString() => string.Join(" | ", Sentences);
}

/// <summary>Builds right-hand sides; used by collection expressions.</summary>
public static class RightHandSides
{
    /// <summary>One right-hand side.</summary>
    public static Sentence<T> Create<T>(ReadOnlySpan<GrammarSymbol<T>> symbols)
        where T : notnull => new([.. symbols]);

    /// <summary>Alternatives.</summary>
    public static Alternatives<T> Choose<T>(ReadOnlySpan<Sentence<T>> sentences)
        where T : notnull => new([.. sentences]);

    /// <summary>One right-hand side, for the places where a collection expression has no target type: <c>Of&lt;char&gt;('a', s) | []</c>.</summary>
    public static Sentence<T> Of<T>(params ReadOnlySpan<GrammarSymbol<T>> symbols)
        where T : notnull => new([.. symbols]);
}

/// <summary>A rule $A\to\beta$.</summary>
public sealed partial record GrammarRule<T>(Nonterminal Head, ImmutableArray<GrammarSymbol<T>> Body)
    where T : notnull
{
    /// <summary>The rule with an arrow.</summary>
    public override string ToString() => $"{Head} → {(Body.IsEmpty ? "ε" : string.Join(' ', Body))}";

    /// <summary>The same head and the same symbols.</summary>
    public bool Equals(GrammarRule<T>? other) => other is not null && ReferenceEquals(Head, other.Head) && Body.SequenceEqual(other.Body);

    /// <inheritdoc/>
    public override int GetHashCode() => Body.Aggregate(Head.GetHashCode(), HashCode.Combine);
}

/// <summary>Collects the rules of a grammar: <c>g[s] = [['a', s, 'b'], []];</c>.</summary>
public sealed class GrammarBuilder<T>
    where T : notnull
{
    private readonly List<GrammarRule<T>> _rules = [];

    /// <summary>The alternatives of a nonterminal; assigning adds them to those already there.</summary>
    public Alternatives<T> this[Nonterminal head]
    {
        get => new([.. _rules.Where(r => ReferenceEquals(r.Head, head)).Select(r => new Sentence<T>(r.Body))]);
        set
        {
            ArgumentNullException.ThrowIfNull(head);
            ArgumentNullException.ThrowIfNull(value);
            foreach (var sentence in value.Sentences)
            {
                Add(head, [.. sentence.Symbols]);
            }
        }
    }

    /// <summary>One rule; without symbols the rule for the empty word.</summary>
    public GrammarBuilder<T> Add(Nonterminal head, params ReadOnlySpan<GrammarSymbol<T>> body)
    {
        ArgumentNullException.ThrowIfNull(head);
        _rules.Add(new(head, [.. body]));
        return this;
    }

    /// <summary>The grammar with the start symbol.</summary>
    public Grammar<T> Build(Nonterminal start)
    {
        ArgumentNullException.ThrowIfNull(start);
        return new(start, _rules);
    }
}

/// <summary>How the rules of a grammar are shaped.</summary>
public enum GrammarShape
{
    /// <summary>At most one nonterminal per right-hand side.</summary>
    Linear,

    /// <summary>Linear, the nonterminal last.</summary>
    RightLinear,

    /// <summary>Linear, the nonterminal first.</summary>
    LeftLinear,
}

/// <summary>Whether a grammar has a shape; <paramref name="Counterexample"/> is a rule that does not fit.</summary>
public sealed record ShapeCheck<T>(GrammarShape Shape, bool Holds, GrammarRule<T>? Counterexample)
    where T : notnull
{
    /// <summary>The answer with its reason.</summary>
    public override string ToString() => Holds ? $"{Shape}: yes" : $"{Shape}: no, {Counterexample}";
}

/// <summary>
/// A context-free grammar $G=(N,\Sigma,P,S)$: every rule replaces one nonterminal, whatever stands around it.
/// The language is the set of terminal words derivable from the start symbol $S$.
/// </summary>
/// <example><code>
/// var s = Nonterminal.New();
/// var g = new GrammarBuilder&lt;char&gt;();
/// g[s] = [['a', s, 'b'], []];          // aⁿbⁿ
/// var grammar = g.Build(s);
/// </code></example>
public sealed partial class Grammar<T> : IMathFormattable
    where T : notnull
{
    internal Grammar(Nonterminal start, IEnumerable<GrammarRule<T>> rules)
    {
        Start = start;
        Rules = [.. rules.Distinct()];
        Nonterminals = [.. new[] { start }.Concat(Rules.SelectMany(r => r.Body.Where(s => !s.IsTerminal).Select(s => s.Nonterminal!).Prepend(r.Head))).Distinct()];
        Terminals = [.. Rules.SelectMany(r => r.Body).Where(s => s.IsTerminal).Select(s => s.Terminal).Distinct()];
    }

    /// <summary>The start symbol.</summary>
    public Nonterminal Start { get; }

    /// <summary>The nonterminals, the start symbol first, then in the order of the rules.</summary>
    public ImmutableArray<Nonterminal> Nonterminals { get; }

    /// <summary>The letters that occur in rules.</summary>
    public ImmutableArray<T> Terminals { get; }

    /// <summary>The rules without repetitions.</summary>
    public ImmutableArray<GrammarRule<T>> Rules { get; }

    /// <summary>The number of symbols in all rules, heads included: the size $|G|$.</summary>
    public int Size => Rules.Sum(r => r.Body.Length + 1);

    /// <summary>The alternatives of a nonterminal.</summary>
    public Alternatives<T> this[Nonterminal head] => new([.. Rules.Where(r => ReferenceEquals(r.Head, head)).Select(r => new Sentence<T>(r.Body))]);

    /// <summary>Whether all rules have the shape, else the first rule that does not.</summary>
    public ShapeCheck<T> Check(GrammarShape shape)
    {
        var bad = Rules.FirstOrDefault(r =>
        {
            var positions = Enumerable.Range(0, r.Body.Length).Where(i => !r.Body[i].IsTerminal).ToList();
            return positions.Count > 1 || (positions.Count == 1
                && ((shape == GrammarShape.RightLinear && positions[0] != r.Body.Length - 1) || (shape == GrammarShape.LeftLinear && positions[0] != 0)));
        });
        return new(shape, bad is null, bad);
    }

    /// <summary>
    /// Whether the rules show that the language is regular: all right-linear or all left-linear. The converse does not
    /// hold, a grammar that is neither may still generate a regular language (that question is undecidable).
    /// </summary>
    public bool HasRegularShape => Check(GrammarShape.RightLinear).Holds || Check(GrammarShape.LeftLinear).Holds;

    /// <summary>One line per nonterminal, <c>s → a s b | ε</c>.</summary>
    public override string ToString() =>
        string.Join('\n', Nonterminals.Where(n => Rules.Any(r => ReferenceEquals(r.Head, n))).Select(n => $"{n} → {this[n]}"));

    /// <summary>The rules as an aligned LaTeX array.</summary>
    public string ToLatex() => @"\begin{aligned} " + string.Join(@" \\ ", Nonterminals.Where(n => Rules.Any(r => ReferenceEquals(r.Head, n))).Select(n =>
        $@"\mathit{{{n}}} &\to " + string.Join(@" \mid ", this[n].Sentences.Select(s => s.Symbols.IsEmpty ? @"\varepsilon"
            : string.Join(@"\,", s.Symbols.Select(x => x.IsTerminal ? $@"\mathtt{{{x}}}" : $@"\mathit{{{x}}}")))))) + @" \end{aligned}";
}
