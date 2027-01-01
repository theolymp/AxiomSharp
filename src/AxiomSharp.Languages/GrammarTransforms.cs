namespace AxiomSharp.Languages;

/// <summary>The stages of cleaning a grammar.</summary>
public enum GrammarStage
{
    /// <summary>A new start symbol, so that the start occurs on no right-hand side.</summary>
    NewStart,

    /// <summary>Letters in long rules get their own nonterminal.</summary>
    SeparateTerminals,

    /// <summary>Rules with more than two symbols are split.</summary>
    Binarize,

    /// <summary>Rules for the empty word are removed; only the start may keep one.</summary>
    RemoveEmptyRules,

    /// <summary>Rules $A\to B$ are removed.</summary>
    RemoveUnitRules,

    /// <summary>Nonterminals that derive no word are removed.</summary>
    RemoveUnproductive,

    /// <summary>Nonterminals that the start does not reach are removed.</summary>
    RemoveUnreachable,
}

/// <summary>The grammar after a stage.</summary>
public sealed record GrammarStep<T>(GrammarStage Stage, Grammar<T> Grammar)
    where T : notnull;

/// <summary>A grammar of the same language and the stages that led to it.</summary>
public sealed partial record GrammarTransformation<T>(Grammar<T> Grammar, ImmutableArray<GrammarStep<T>> Steps)
    where T : notnull;

public sealed partial class Grammar<T>
{
    /// <summary>Removes unproductive and then unreachable nonterminals. The language and all parse trees stay the same.</summary>
    public GrammarTransformation<T> RemoveUseless() => Transform(GrammarStage.RemoveUnproductive, GrammarStage.RemoveUnreachable);

    /// <summary>Removes empty rules, unit rules and useless nonterminals. The language stays the same.</summary>
    public GrammarTransformation<T> Clean() => Transform(GrammarStage.NewStart, GrammarStage.RemoveEmptyRules, GrammarStage.RemoveUnitRules,
        GrammarStage.RemoveUnproductive, GrammarStage.RemoveUnreachable);

    /// <summary>
    /// The Chomsky normal form: rules $A\to BC$ and $A\to a$, and $S\to\varepsilon$ if the empty word belongs to the
    /// language. Binarising comes before the removal of empty rules, so the size grows at most quadratically.
    /// </summary>
    public GrammarTransformation<T> ChomskyNormalForm() => Transform(GrammarStage.NewStart, GrammarStage.SeparateTerminals, GrammarStage.Binarize,
        GrammarStage.RemoveEmptyRules, GrammarStage.RemoveUnitRules, GrammarStage.RemoveUnproductive, GrammarStage.RemoveUnreachable);

    private GrammarTransformation<T> Transform(params ReadOnlySpan<GrammarStage> stages)
    {
        var grammar = this;
        var steps = ImmutableArray.CreateBuilder<GrammarStep<T>>();
        foreach (var stage in stages)
        {
            grammar = stage switch
            {
                GrammarStage.NewStart => grammar.WithNewStart(),
                GrammarStage.SeparateTerminals => grammar.WithSeparateTerminals(),
                GrammarStage.Binarize => grammar.Binarized(),
                GrammarStage.RemoveEmptyRules => grammar.WithoutEmptyRules(),
                GrammarStage.RemoveUnitRules => grammar.WithoutUnitRules(),
                GrammarStage.RemoveUnproductive => grammar.Keeping(grammar.Productive()),
                _ => grammar.Keeping(grammar.Reachable()),
            };
            steps.Add(new(stage, grammar));
            Core.Expressions.Steps.Add($"{stage}: {grammar.Rules.Length} rules", rule: "grammar transformation");
        }

        return new(grammar, steps.ToImmutable());
    }

    // a name that no nonterminal has yet
    private static Nonterminal Fresh(HashSet<string> taken, string stem)
    {
        var name = stem;
        for (var i = 1; !taken.Add(name); i++)
        {
            name = stem + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return Nonterminal.New(name);
    }

    private HashSet<string> Names() => [.. Nonterminals.Select(n => n.Name)];

    private Grammar<T> WithNewStart()
    {
        if (!Rules.Any(r => r.Body.Any(s => ReferenceEquals(s.Nonterminal, Start))))
        {
            return this;
        }

        var start = Fresh(Names(), Start.Name + "'");
        return new(start, Rules.Prepend(new(start, [Start])));
    }

    private Grammar<T> WithSeparateTerminals()
    {
        var taken = Names();
        var letters = new Dictionary<T, Nonterminal>();
        var rules = Rules.Select(r => r.Body.Length < 2 ? r : new GrammarRule<T>(r.Head, [.. r.Body.Select(s =>
        {
            if (!s.IsTerminal)
            {
                return s;
            }

            if (!letters.TryGetValue(s.Terminal, out var n))
            {
                letters[s.Terminal] = n = Fresh(taken, $"T_{s.Terminal}");
            }

            return (GrammarSymbol<T>)n;
        })])).ToList();
        return new(Start, rules.Concat(letters.Select(p => new GrammarRule<T>(p.Value, [p.Key]))));
    }

    private Grammar<T> Binarized()
    {
        var taken = Names();
        var rules = new List<GrammarRule<T>>();
        foreach (var rule in Rules)
        {
            var (head, body) = (rule.Head, rule.Body);
            while (body.Length > 2)
            {
                var next = Fresh(taken, $"{rule.Head.Name}_");
                rules.Add(new(head, [body[0], next]));
                (head, body) = (next, body.RemoveAt(0));
            }

            rules.Add(new(head, body));
        }

        return new(Start, rules);
    }

    /// <summary>The nonterminals that derive the empty word.</summary>
    public ImmutableHashSet<Nonterminal> Nullable() => Closure(s => !s.IsTerminal, []);

    private ImmutableHashSet<Nonterminal> Productive() => Closure(_ => true, []);

    // the least set of nonterminals with a rule whose symbols are all admitted terminals or members of the set
    private ImmutableHashSet<Nonterminal> Closure(Func<GrammarSymbol<T>, bool> admitted, ImmutableHashSet<Nonterminal> set)
    {
        bool terminalsCount = admitted(default);
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var rule in Rules)
            {
                if (!set.Contains(rule.Head) && rule.Body.All(s => s.Nonterminal is { } n ? set.Contains(n) : terminalsCount))
                {
                    set = set.Add(rule.Head);
                    changed = true;
                }
            }
        }

        return set;
    }

    private ImmutableHashSet<Nonterminal> Reachable()
    {
        var seen = new HashSet<Nonterminal> { Start };
        var work = new Stack<Nonterminal>([Start]);
        while (work.TryPop(out var head))
        {
            foreach (var symbol in Rules.Where(r => ReferenceEquals(r.Head, head)).SelectMany(r => r.Body))
            {
                if (symbol.Nonterminal is { } n && seen.Add(n))
                {
                    work.Push(n);
                }
            }
        }

        return [.. seen];
    }

    private Grammar<T> Keeping(ImmutableHashSet<Nonterminal> keep) =>
        new(Start, Rules.Where(r => keep.Contains(r.Head) && r.Body.All(s => s.Nonterminal is not { } n || keep.Contains(n))));

    private Grammar<T> WithoutEmptyRules()
    {
        var nullable = Nullable();
        var rules = new List<GrammarRule<T>>();
        foreach (var rule in Rules)
        {
            var bodies = new List<ImmutableArray<GrammarSymbol<T>>> { ImmutableArray<GrammarSymbol<T>>.Empty };
            foreach (var symbol in rule.Body)
            {
                var optional = symbol.Nonterminal is { } n && nullable.Contains(n);
                bodies = [.. bodies.SelectMany(b => optional ? new[] { b.Add(symbol), b } : [b.Add(symbol)]).Distinct(BodyComparer.Instance)];
                if (bodies.Count > 4096)
                {
                    throw new StateLimitException($"Removing the empty rules of {rule.Head} gives more than 4096 rules; use ChomskyNormalForm, which splits long rules first.");
                }
            }

            rules.AddRange(bodies.Where(b => !b.IsEmpty).Select(b => new GrammarRule<T>(rule.Head, b)));
        }

        if (nullable.Contains(Start))
        {
            rules.Add(new(Start, []));
        }

        return new(Start, rules);
    }

    private Grammar<T> WithoutUnitRules()
    {
        static bool IsUnit(GrammarRule<T> r) => r.Body.Length == 1 && !r.Body[0].IsTerminal;

        var rules = new List<GrammarRule<T>>();
        foreach (var head in Nonterminals)
        {
            var reached = new List<Nonterminal> { head };
            for (var i = 0; i < reached.Count; i++)
            {
                reached.AddRange(Rules.Where(r => ReferenceEquals(r.Head, reached[i]) && IsUnit(r))
                    .Select(r => r.Body[0].Nonterminal!).Where(n => !reached.Contains(n)).ToList());
            }

            rules.AddRange(reached.SelectMany(n => Rules.Where(r => ReferenceEquals(r.Head, n) && !IsUnit(r))).Select(r => new GrammarRule<T>(head, r.Body)));
        }

        return new(Start, rules);
    }

    private sealed class BodyComparer : IEqualityComparer<ImmutableArray<GrammarSymbol<T>>>
    {
        public static readonly BodyComparer Instance = new();

        public bool Equals(ImmutableArray<GrammarSymbol<T>> x, ImmutableArray<GrammarSymbol<T>> y) => x.SequenceEqual(y);

        public int GetHashCode(ImmutableArray<GrammarSymbol<T>> obj) => obj.Aggregate(0, HashCode.Combine);
    }
}
