using System.Globalization;
using System.Security;
using System.Text;

namespace AxiomSharp.Languages;

/// <summary>A node of a parse tree; a nonterminal without children derives the empty word.</summary>
public sealed partial record ParseTree<T>(GrammarSymbol<T> Symbol, ImmutableArray<ParseTree<T>> Children)
    where T : notnull
{
    /// <summary>The letters of the leaves from left to right.</summary>
    public IEnumerable<T> Yield() => Symbol.IsTerminal ? [Symbol.Terminal] : Children.SelectMany(c => c.Yield());

    /// <summary>One node per line, children indented.</summary>
    public override string ToString()
    {
        var text = new StringBuilder();
        Write(text, 0);
        return text.ToString().TrimEnd('\n');
    }

    private void Write(StringBuilder text, int depth)
    {
        text.Append(' ', 2 * depth).Append(Symbol).Append('\n');
        if (!Symbol.IsTerminal && Children.IsEmpty)
        {
            text.Append(' ', (2 * depth) + 2).Append("ε\n");
        }

        foreach (var child in Children)
        {
            child.Write(text, depth + 1);
        }
    }

    /// <summary>The tree as an SVG drawing, root on top, leaves from left to right.</summary>
    public string ToSvg()
    {
        const int Column = 40, Row = 50;
        var body = new StringBuilder();
        var (leaves, depth) = (0, 0);

        int Draw(string label, IReadOnlyList<ParseTree<T>>? children, int level)
        {
            depth = Math.Max(depth, level);
            var y = 20 + (Row * level);
            int x;
            if (children is null)
            {
                x = (Column / 2) + (Column * leaves++);
            }
            else
            {
                var places = children.Count == 0 ? [Draw("ε", null, level + 1)]
                    : children.Select(c => Draw(c.Symbol.ToString(), c.Symbol.IsTerminal ? null : c.Children, level + 1)).ToArray();
                x = (places[0] + places[^1]) / 2;
                foreach (var place in places)
                {
                    body.Append(CultureInfo.InvariantCulture, $"<line x1=\"{x}\" y1=\"{y + 10}\" x2=\"{place}\" y2=\"{y + Row - 10}\" stroke=\"currentColor\"/>");
                }
            }

            body.Append(CultureInfo.InvariantCulture, $"<text x=\"{x}\" y=\"{y}\" text-anchor=\"middle\" dominant-baseline=\"middle\">{SecurityElement.Escape(label)}</text>");
            return x;
        }

        Draw(Symbol.ToString(), Symbol.IsTerminal ? null : Children, 0);
        var (width, height) = (Column * Math.Max(1, leaves), 40 + (Row * depth));
        return string.Create(CultureInfo.InvariantCulture,
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{width}\" height=\"{height}\" viewBox=\"0 0 {width} {height}\" font-family=\"sans-serif\" font-size=\"14\" fill=\"currentColor\">{body}</svg>");
    }
}

/// <summary>A number of parse trees: a natural number or infinitely many.</summary>
public sealed record ParseCount
{
    private ParseCount(BigInteger? value) => _value = value;

    private readonly BigInteger? _value;

    /// <summary>Infinitely many, through a cycle $A\Rightarrow^+A$.</summary>
    public static ParseCount Infinite { get; } = new((BigInteger?)null);

    /// <summary>Whether there are infinitely many.</summary>
    public bool IsInfinite => _value is null;

    /// <summary>The number.</summary>
    /// <exception cref="InvalidOperationException">There are infinitely many.</exception>
    public BigInteger Value => _value ?? throw new InvalidOperationException("There are infinitely many parse trees.");

    /// <summary>A finite number.</summary>
    public static ParseCount Finite(BigInteger value) => new(value);

    /// <summary>The number or ∞.</summary>
    public override string ToString() => _value?.ToString(CultureInfo.InvariantCulture) ?? "∞";
}

/// <summary>The analysis of a word: whether it belongs to the language, one parse tree of least height, and the number of trees.</summary>
public sealed partial record GrammarParse<T>(ImmutableArray<T> Word, bool Accepted, ParseTree<T>? Tree, ParseCount Trees)
    where T : notnull;

/// <summary>What is known about the ambiguity of a grammar.</summary>
public enum AmbiguityStatus
{
    /// <summary>A word with two parse trees was found.</summary>
    Ambiguous,

    /// <summary>Proved unambiguous: the useful part of the grammar is LL(1).</summary>
    ProvedUnambiguous,

    /// <summary>No word up to the searched length has two trees and no proof applies. This is not unambiguity.</summary>
    NotDecided,
}

/// <summary>The answer on ambiguity; <paramref name="Witness"/> is a shortest word with two trees.</summary>
public sealed partial record AmbiguityCheck<T>(AmbiguityStatus Status, ImmutableArray<T>? Witness, int SearchedLength)
    where T : notnull;

/// <summary>How words were counted.</summary>
public enum WordCountMethod
{
    /// <summary>As parse trees of a grammar proved unambiguous.</summary>
    UnambiguousGrammar,

    /// <summary>By listing the distinct words.</summary>
    Enumeration,
}

/// <summary>A number of words of one length and how it was obtained.</summary>
public sealed record WordCount(BigInteger Count, WordCountMethod Method);

public sealed partial class Grammar<T>
{
    private const int ChartLimit = 20_000_000;

    /// <summary>Whether the word belongs to the language.</summary>
    public bool Accepts(params IEnumerable<T> word) => new Chart(this, [.. word]).Accepted;

    /// <summary>
    /// A tabular analysis in the manner of Cocke, Younger and Kasami that works on the rules as they are (no normal form):
    /// time $O(n^3|G|)$, memory $O(n^2|G|)$ for a word of length $n$. Trees are counted exactly.
    /// </summary>
    /// <exception cref="StateLimitException">$(n+1)^2|G|$ is above 20 million.</exception>
    public GrammarParse<T> Parse(params IEnumerable<T> word)
    {
        ImmutableArray<T> letters = [.. word];
        var chart = new Chart(this, letters);
        return chart.Accepted
            ? new(letters, true, chart.Tree(0, 0, letters.Length), chart.CountTrees())
            : new(letters, false, null, ParseCount.Finite(0));
    }

    /// <summary>Whether the language contains no word.</summary>
    public bool IsEmpty => !Productive().Contains(Start);

    /// <summary>Whether the language has finitely many words: in the Chomsky normal form no nonterminal reaches itself.</summary>
    public bool IsFinite
    {
        get
        {
            var clean = ChomskyNormalForm().Grammar;
            var done = new HashSet<Nonterminal>();
            var open = new HashSet<Nonterminal>();

            bool Acyclic(Nonterminal n)
            {
                if (done.Contains(n))
                {
                    return true;
                }

                if (!open.Add(n) || !clean.Rules.Where(r => r.Head == n).SelectMany(r => r.Body).All(s => s.Nonterminal is not { } m || Acyclic(m)))
                {
                    return false;
                }

                return done.Add(n);
            }

            return Acyclic(clean.Start);
        }
    }

    /// <summary>A shortest word of the language, null if it is empty.</summary>
    public ImmutableArray<T>? ShortestWord()
    {
        var best = new Dictionary<Nonterminal, ImmutableArray<T>>();
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var rule in Rules)
            {
                if (!rule.Body.All(s => s.Nonterminal is not { } n || best.ContainsKey(n)))
                {
                    continue;
                }

                ImmutableArray<T> word = [.. rule.Body.SelectMany(s => s.Nonterminal is { } n ? best[n] : [s.Terminal])];
                if (!best.TryGetValue(rule.Head, out var old) || word.Length < old.Length)
                {
                    best[rule.Head] = word;
                    changed = true;
                }
            }
        }

        return best.TryGetValue(Start, out var shortest) ? shortest : null;
    }

    /// <summary>The distinct words of at most <paramref name="maxLength"/> letters, shortest first.</summary>
    /// <exception cref="StateLimitException">More words (of all nonterminals together) than <paramref name="limit"/> allows.</exception>
    public ImmutableArray<ImmutableArray<T>> Words(int maxLength, LanguageLimit? limit = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxLength);
        var bound = LanguageLimit.Or(limit);

        // a word is kept as a string of letter numbers
        var letter = Terminals.Select((t, i) => (t, i)).ToDictionary(p => p.t, p => (char)p.i);
        var words = Nonterminals.ToDictionary(n => n, _ => new HashSet<string>(StringComparer.Ordinal));
        var total = 0;
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var rule in Rules)
            {
                var prefixes = new HashSet<string>(StringComparer.Ordinal) { "" };
                foreach (var symbol in rule.Body)
                {
                    var next = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var prefix in prefixes)
                    {
                        foreach (var tail in symbol.Nonterminal is { } n ? (IEnumerable<string>)words[n] : [letter[symbol.Terminal].ToString()])
                        {
                            if (prefix.Length + tail.Length <= maxLength && next.Add(prefix + tail))
                            {
                                bound.Check(next.Count);
                            }
                        }
                    }

                    prefixes = next;
                }

                foreach (var word in prefixes)
                {
                    if (words[rule.Head].Add(word))
                    {
                        bound.Check(++total);
                        changed = true;
                    }
                }
            }
        }

        return [.. words[Start].OrderBy(w => w.Length).ThenBy(w => w, StringComparer.Ordinal).Select(w => w.Select(c => Terminals[c]).ToImmutableArray())];
    }

    /// <summary>
    /// Whether the useful part of the grammar is LL(1): one letter of look-ahead chooses the rule. Such a grammar is
    /// unambiguous; the converse does not hold.
    /// </summary>
    public bool IsLl1()
    {
        var grammar = RemoveUseless().Grammar;
        var nullable = grammar.Nullable();
        var first = grammar.Nonterminals.ToDictionary(n => n, _ => new HashSet<int>());
        var follow = grammar.Nonterminals.ToDictionary(n => n, _ => new HashSet<int>());
        follow[grammar.Start].Add(-1); // the end of the word
        var number = grammar.Terminals.Select((t, i) => (t, i)).ToDictionary(p => p.t, p => p.i);

        // the letters that can begin the symbols from position k on, and whether they can all vanish
        (HashSet<int> Letters, bool Vanishes) Begin(ImmutableArray<GrammarSymbol<T>> body, int k)
        {
            var letters = new HashSet<int>();
            for (; k < body.Length; k++)
            {
                if (body[k].Nonterminal is not { } n)
                {
                    letters.Add(number[body[k].Terminal]);
                    return (letters, false);
                }

                letters.UnionWith(first[n]);
                if (!nullable.Contains(n))
                {
                    return (letters, false);
                }
            }

            return (letters, true);
        }

        static bool Grow(HashSet<int> set, HashSet<int> more)
        {
            var before = set.Count;
            set.UnionWith(more);
            return set.Count > before;
        }

        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var rule in grammar.Rules)
            {
                changed |= Grow(first[rule.Head], Begin(rule.Body, 0).Letters);
                for (var k = 0; k < rule.Body.Length; k++)
                {
                    if (rule.Body[k].Nonterminal is { } n)
                    {
                        var (letters, vanishes) = Begin(rule.Body, k + 1);
                        changed |= Grow(follow[n], letters);
                        changed |= vanishes && Grow(follow[n], follow[rule.Head]);
                    }
                }
            }
        }

        return grammar.Nonterminals.All(n =>
        {
            var taken = new HashSet<int>();
            return grammar.Rules.Where(r => r.Head == n).All(r =>
            {
                var (letters, vanishes) = Begin(r.Body, 0);
                if (vanishes)
                {
                    letters.UnionWith(follow[n]);
                }

                var disjoint = !taken.Overlaps(letters);
                taken.UnionWith(letters);
                return disjoint;
            });
        });
    }

    /// <summary>
    /// Ambiguity is undecidable for context-free grammars. This proves unambiguity where the grammar is LL(1), else
    /// looks for a word with two trees up to <paramref name="maxLength"/> and says <see cref="AmbiguityStatus.NotDecided"/>
    /// if there is none.
    /// </summary>
    public AmbiguityCheck<T> CheckAmbiguity(int maxLength = 8, LanguageLimit? limit = null)
    {
        if (IsLl1())
        {
            return new(AmbiguityStatus.ProvedUnambiguous, null, 0);
        }

        foreach (var word in Words(maxLength, limit))
        {
            var trees = new Chart(this, word).CountTrees();
            if (trees.IsInfinite || trees.Value > 1)
            {
                return new(AmbiguityStatus.Ambiguous, word, maxLength);
            }
        }

        return new(AmbiguityStatus.NotDecided, null, maxLength);
    }

    /// <summary>
    /// The number of words of one length. Parse trees are counted only if the grammar is proved unambiguous
    /// (<see cref="IsLl1"/>); otherwise the distinct words are listed, within the limit.
    /// </summary>
    public WordCount CountWords(int length, LanguageLimit? limit = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        if (!IsLl1())
        {
            return new(Words(length, limit).Count(w => w.Length == length), WordCountMethod.Enumeration);
        }

        var grammar = RemoveUseless().Grammar;
        if (grammar.IsEmpty)
        {
            return new(0, WordCountMethod.UnambiguousGrammar);
        }

        var shortest = new Dictionary<Nonterminal, int>();
        foreach (var n in grammar.Nonterminals)
        {
            shortest[n] = new Grammar<T>(n, grammar.Rules).ShortestWord()!.Value.Length;
        }

        var bound = LanguageLimit.Or(limit);
        var heads = new Dictionary<(Nonterminal, int), BigInteger>();
        var tails = new Dictionary<(GrammarRule<T>, int, int), BigInteger>();

        BigInteger Head(Nonterminal n, int size)
        {
            if (!heads.TryGetValue((n, size), out var count))
            {
                count = grammar.Rules.Where(r => r.Head == n).Aggregate(BigInteger.Zero, (sum, r) => sum + Tail(r, 0, size));
                heads[(n, size)] = count;
                bound.Cancellation.ThrowIfCancellationRequested();
            }

            return count;
        }

        // words of the given size derived from the symbols of the rule from position k on
        BigInteger Tail(GrammarRule<T> rule, int k, int size)
        {
            if (k == rule.Body.Length)
            {
                return size == 0 ? 1 : 0;
            }

            if (rule.Body[k].Nonterminal is not { } n)
            {
                return size > 0 ? Tail(rule, k + 1, size - 1) : 0;
            }

            if (!tails.TryGetValue((rule, k, size), out var count))
            {
                var rest = rule.Body.Skip(k + 1).Sum(s => s.Nonterminal is { } m ? shortest[m] : 1);
                for (var m = shortest[n]; m <= size - rest; m++)
                {
                    var after = Tail(rule, k + 1, size - m);
                    if (!after.IsZero)
                    {
                        count += Head(n, m) * after;
                    }
                }

                tails[(rule, k, size)] = count;
            }

            return count;
        }

        // shorter sizes first keeps the recursion flat
        for (var size = 0; size < length; size++)
        {
            foreach (var n in grammar.Nonterminals)
            {
                Head(n, size);
            }
        }

        return new(Head(grammar.Start, length), WordCountMethod.UnambiguousGrammar);
    }

    /// <summary>The automaton of a right-linear grammar, a state per nonterminal.</summary>
    /// <exception cref="InvalidOperationException">The grammar is not right-linear.</exception>
    public FiniteAutomaton<T> ToAutomaton()
    {
        var check = Check(GrammarShape.RightLinear);
        if (!check.Holds)
        {
            throw new InvalidOperationException($"The grammar is not right-linear: {check.Counterexample}");
        }

        var builder = new AutomatonBuilder<T>(Terminals);
        var states = Nonterminals.ToDictionary(n => n, n => builder.Add(name: n.Name));
        var end = builder.Add(accepting: true, name: "end");
        builder.Start(states[Start]);
        foreach (var rule in Rules)
        {
            var next = rule.Body.Length > 0 ? rule.Body[^1].Nonterminal : null;
            var letters = rule.Body.Length - (next is null ? 0 : 1);
            var (from, to) = (states[rule.Head], next is null ? end : states[next]);
            for (var i = 0; i < letters - 1; i++)
            {
                var middle = builder.Add();
                builder.On(from, middle, rule.Body[i].Terminal);
                from = middle;
            }

            if (letters == 0)
            {
                builder.Empty(from, to);
            }
            else
            {
                builder.On(from, to, rule.Body[letters - 1].Terminal);
            }
        }

        return builder.Build();
    }

    /// <summary>The right-linear grammar of an automaton, a nonterminal per state.</summary>
    public static Grammar<T> From(FiniteAutomaton<T> automaton)
    {
        ArgumentNullException.ThrowIfNull(automaton);
        var names = automaton.States.ToDictionary(s => s, s => Nonterminal.New(s.Name));
        var builder = new GrammarBuilder<T>();
        var starts = automaton.StartStates.ToList();
        var start = starts.Count == 1 ? names[starts[0]] : Nonterminal.New("S");
        if (starts.Count != 1)
        {
            foreach (var state in starts)
            {
                builder.Add(start, names[state]);
            }
        }

        foreach (var move in automaton.Transitions)
        {
            builder.Add(names[move.From], move.Symbol, names[move.To]);
        }

        foreach (var move in automaton.EmptyMoves)
        {
            builder.Add(names[move.From], names[move.To]);
        }

        foreach (var state in automaton.AcceptingStates)
        {
            builder.Add(names[state]);
        }

        return builder.Build(start);
    }

    // Which nonterminal, and which end of a rule, derives which part of the word. Spans are filled by length; the first
    // reason recorded for an entry uses only entries recorded before, so following the reasons gives a finite tree.
    private sealed class Chart
    {
        private readonly Grammar<T> _grammar;
        private readonly ImmutableArray<T> _word;
        private readonly int[] _heads;
        private readonly (int Symbol, T? Letter)[][] _bodies;
        private readonly List<int>[] _rulesOf;
        private readonly int[] _suffix; // first item of each rule's suffixes
        private readonly int _items;
        private readonly int[] _reason;

        public Chart(Grammar<T> grammar, ImmutableArray<T> word)
        {
            (_grammar, _word) = (grammar, word);
            var number = grammar.Nonterminals.Select((n, i) => (n, i)).ToDictionary(p => p.n, p => p.i);
            var rules = grammar.Rules;
            _heads = [.. rules.Select(r => number[r.Head])];
            _bodies = [.. rules.Select(r => r.Body.Select(s => s.Nonterminal is { } n ? (number[n], default(T)) : (-1, s.Terminal)).ToArray())];
            _rulesOf = [.. number.Values.Select(n => Enumerable.Range(0, rules.Length).Where(r => _heads[r] == n).ToList())];
            _suffix = new int[rules.Length];
            var items = number.Count;
            for (var r = 0; r < rules.Length; r++)
            {
                _suffix[r] = items;
                items += rules[r].Body.Length + 1;
            }

            _items = items;
            var cells = (long)(word.Length + 1) * (word.Length + 1) * items;
            if (cells > ChartLimit)
            {
                throw new StateLimitException($"A word of {word.Length} letters needs a table of {cells} entries, more than {ChartLimit}.");
            }

            _reason = new int[cells];
            Fill();
        }

        public bool Accepted => Has(0, 0, _word.Length);

        private int Key(int item, int i, int j) => (((i * (_word.Length + 1)) + j) * _items) + item;

        private bool Has(int item, int i, int j) => _reason[Key(item, i, j)] != 0;

        private bool Reads((int Symbol, T? Letter) symbol, int i, int m) =>
            symbol.Symbol >= 0 ? Has(symbol.Symbol, i, m) : m == i + 1 && EqualityComparer<T>.Default.Equals(_word[i], symbol.Letter);

        private void Fill()
        {
            for (var length = 0; length <= _word.Length; length++)
            {
                for (var i = 0; i + length <= _word.Length; i++)
                {
                    var j = i + length;
                    for (var changed = true; changed;)
                    {
                        changed = false;
                        for (var r = 0; r < _bodies.Length; r++)
                        {
                            var body = _bodies[r];
                            for (var k = body.Length; k >= 0; k--)
                            {
                                var key = Key(_suffix[r] + k, i, j);
                                if (_reason[key] != 0)
                                {
                                    continue;
                                }

                                if (k == body.Length)
                                {
                                    if (length == 0)
                                    {
                                        _reason[key] = 1;
                                        changed = true;
                                    }

                                    continue;
                                }

                                for (var m = i; m <= j; m++)
                                {
                                    if (Has(_suffix[r] + k + 1, m, j) && Reads(body[k], i, m))
                                    {
                                        _reason[key] = m + 1;
                                        changed = true;
                                        break;
                                    }
                                }
                            }

                            var head = Key(_heads[r], i, j);
                            if (_reason[head] == 0 && Has(_suffix[r], i, j))
                            {
                                _reason[head] = r + 1;
                                changed = true;
                            }
                        }
                    }
                }
            }
        }

        public ParseTree<T> Tree(int nonterminal, int i, int j)
        {
            var r = _reason[Key(nonterminal, i, j)] - 1;
            var children = ImmutableArray.CreateBuilder<ParseTree<T>>();
            var from = i;
            for (var k = 0; k < _bodies[r].Length; k++)
            {
                var m = _reason[Key(_suffix[r] + k, from, j)] - 1;
                var symbol = _bodies[r][k].Symbol;
                children.Add(symbol >= 0 ? Tree(symbol, from, m) : new(_word[from], []));
                from = m;
            }

            return new(_grammar.Nonterminals[nonterminal], children.ToImmutable());
        }

        // a sum over the derivable entries below the root; an entry that depends on itself means infinitely many trees
        public ParseCount CountTrees()
        {
            if (!Accepted)
            {
                return ParseCount.Finite(0);
            }

            var done = new Dictionary<int, BigInteger>();
            var open = new HashSet<int>();
            var work = new Stack<(int Item, int I, int J)>([(0, 0, _word.Length)]);
            while (work.TryPeek(out var node))
            {
                var key = Key(node.Item, node.I, node.J);
                if (done.ContainsKey(key))
                {
                    work.Pop();
                    continue;
                }

                var terms = Terms(node.Item, node.I, node.J);
                if (open.Add(key))
                {
                    foreach (var (a, b) in terms)
                    {
                        foreach (var child in new[] { a, b })
                        {
                            if (child is not { } c)
                            {
                                continue;
                            }

                            var next = Key(c.Item, c.I, c.J);
                            if (done.ContainsKey(next))
                            {
                                continue;
                            }

                            if (open.Contains(next))
                            {
                                return ParseCount.Infinite;
                            }

                            work.Push(c);
                        }
                    }

                    continue;
                }

                BigInteger Of((int Item, int I, int J)? child) => child is { } c ? done[Key(c.Item, c.I, c.J)] : BigInteger.One;

                // the end of a rule derives the empty word in one way
                var total = terms.Count == 0 ? BigInteger.One : terms.Aggregate(BigInteger.Zero, (sum, t) => sum + (Of(t.Left) * Of(t.Right)));
                done[key] = total;
                open.Remove(key);
                work.Pop();
            }

            return ParseCount.Finite(done[Key(0, 0, _word.Length)]);
        }

        // the alternatives of an entry, each a product of at most two entries
        private List<((int Item, int I, int J)? Left, (int Item, int I, int J)? Right)> Terms(int item, int i, int j)
        {
            var terms = new List<((int, int, int)?, (int, int, int)?)>();
            if (item < _rulesOf.Length)
            {
                terms.AddRange(_rulesOf[item].Where(r => Has(_suffix[r], i, j)).Select(r => (((int, int, int)?)(_suffix[r], i, j), ((int, int, int)?)null)));
                return terms;
            }

            var rule = Array.BinarySearch(_suffix, item);
            rule = rule >= 0 ? rule : ~rule - 1;
            var k = item - _suffix[rule];
            if (k == _bodies[rule].Length)
            {
                return terms;
            }

            var symbol = _bodies[rule][k];
            for (var m = i; m <= j; m++)
            {
                if (Has(item + 1, m, j) && Reads(symbol, i, m))
                {
                    terms.Add((symbol.Symbol >= 0 ? (symbol.Symbol, i, m) : null, (item + 1, m, j)));
                }
            }

            return terms;
        }
    }
}
