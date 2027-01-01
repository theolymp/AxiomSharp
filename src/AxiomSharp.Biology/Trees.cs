using System.Globalization;
using System.Text;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Biology;

/// <summary>A unit of descent: a species, a sequence, a language. Taxa are compared as objects.</summary>
public sealed class Taxon
{
    private Taxon(string? name)
    {
        BiologyMath.Named(name, "a taxon");
        Name = name;
    }

    /// <summary>A taxon named after the variable that receives it.</summary>
    [CapturesName]
    public static Taxon New(string? name = null) => new(name);

    /// <summary>The name, the label in the Newick notation.</summary>
    public string Name { get; }

    /// <summary>This taxon as a leaf on a branch of the given length.</summary>
    public DescentEdge At(Rational length) => DescentTree.Leaf(this).At(length);

    /// <inheritdoc/>
    public override string ToString() => Name;
}

/// <summary>A branch of a tree: the subtree below it and, if known, its length.</summary>
public readonly record struct DescentEdge
{
    internal DescentEdge(DescentTree child, Rational? length) => (Child, Length) = (child, length);

    /// <summary>The subtree.</summary>
    public DescentTree Child { get; }

    /// <summary>The length, or <c>null</c> for a branch without one.</summary>
    public Rational? Length { get; }

    /// <summary>A branch without length.</summary>
    public static implicit operator DescentEdge(DescentTree child) => new(child, null);

    /// <summary>A leaf on a branch without length.</summary>
    public static implicit operator DescentEdge(Taxon taxon) => new(DescentTree.Leaf(taxon), null);
}

/// <summary>
/// A tree of descent: a leaf with a taxon, or a node with branches. It is written with a root; distances between taxa do not
/// depend on where the root is. Every taxon occurs once.
/// </summary>
public sealed class DescentTree
{
    private const int MaxDepth = 2000;

    private DescentTree(Taxon? taxon, ImmutableArray<DescentEdge> children)
    {
        Taxon = taxon;
        Children = children;
        Taxa = taxon is null ? [.. children.SelectMany(c => c.Child.Taxa)] : [taxon];
        Depth = children.IsEmpty ? 1 : 1 + children.Max(c => c.Child.Depth);
    }

    /// <summary>The taxon of a leaf, <c>null</c> at an inner node.</summary>
    public Taxon? Taxon { get; }

    /// <summary>The branches, empty at a leaf.</summary>
    public ImmutableArray<DescentEdge> Children { get; }

    /// <summary>The taxa of the leaves, from left to right.</summary>
    public ImmutableArray<Taxon> Taxa { get; }

    private int Depth { get; }

    /// <summary>The leaf of a taxon.</summary>
    public static DescentTree Leaf(Taxon taxon)
    {
        ArgumentNullException.ThrowIfNull(taxon);
        return new(taxon, []);
    }

    /// <summary>A node above the given branches, at least two.</summary>
    public static DescentTree Join(params ReadOnlySpan<DescentEdge> branches)
    {
        if (branches.Length < 2)
        {
            throw new ArgumentException("A node has at least two branches.", nameof(branches));
        }

        var seen = new HashSet<Taxon>();
        var depth = 0;
        foreach (var branch in branches)
        {
            ArgumentNullException.ThrowIfNull(branch.Child, nameof(branches));
            depth = Math.Max(depth, branch.Child.Depth);
            foreach (var taxon in branch.Child.Taxa)
            {
                if (!seen.Add(taxon))
                {
                    throw new ArgumentException($"{taxon} occurs twice.", nameof(branches));
                }
            }
        }

        return depth >= MaxDepth
            ? throw new NotSupportedException($"A tree has at most {MaxDepth} levels.")
            : new(null, [.. branches]);
    }

    /// <summary>This tree below a branch of the given length.</summary>
    public DescentEdge At(Rational length)
        => length < Rational.Zero
            ? throw new ArgumentOutOfRangeException(nameof(length), $"The branch above {this} has a negative length {length}.")
            : new(this, length);

    /// <summary>The sum of the lengths on the path between two taxa.</summary>
    /// <exception cref="InvalidOperationException">A branch on the path has no length.</exception>
    public Rational Distance(Taxon a, Taxon b)
    {
        Contains(a, nameof(a));
        Contains(b, nameof(b));
        if (ReferenceEquals(a, b))
        {
            return Rational.Zero;
        }

        var node = this;
        while (true)
        {
            var below = node.Children.FirstOrDefault(c => c.Child.Taxa.Contains(a) && c.Child.Taxa.Contains(b));
            if (below.Child is null)
            {
                return node.Down(a) + node.Down(b);
            }

            node = below.Child;
        }
    }

    /// <summary>The distances between all taxa along the branches.</summary>
    public DistanceMatrix Distances() => new(Taxa, Distance);

    /// <summary>The smallest number of changes of a character observed at the leaves (Fitch, and Hartigan for nodes with more
    /// than two branches), with states at the inner nodes that attain it.</summary>
    public Parsimony<TState> Fitch<TState>(Func<Taxon, TState> observed)
        where TState : notnull
    {
        ArgumentNullException.ThrowIfNull(observed);
        var order = new List<TState>();
        var sets = new Dictionary<DescentTree, List<TState>>();
        var changes = 0;
        Up(this);
        var states = new Dictionary<DescentTree, TState>();
        Down(this, sets[this][0]);
        return new(this, changes, states);

        void Up(DescentTree node)
        {
            if (node.Taxon is { } taxon)
            {
                var state = observed(taxon) ?? throw new ArgumentException($"No state is observed for {taxon}.", nameof(observed));
                if (!order.Contains(state))
                {
                    order.Add(state);
                }

                sets[node] = [state];
                return;
            }

            foreach (var branch in node.Children)
            {
                Up(branch.Child);
            }

            var counts = order.Select(s => (State: s, Count: node.Children.Count(c => sets[c.Child].Contains(s)))).ToList();
            var most = counts.Max(c => c.Count);
            sets[node] = [.. counts.Where(c => c.Count == most).Select(c => c.State)];
            changes += node.Children.Length - most;
        }

        void Down(DescentTree node, TState above)
        {
            var state = sets[node].Contains(above) ? above : sets[node][0];
            states[node] = state;
            foreach (var branch in node.Children)
            {
                Down(branch.Child, state);
            }
        }
    }

    /// <summary>Fitch's count for aligned sequences, site by site.</summary>
    public SiteParsimony FitchBySite<TLetter>(Func<Taxon, BioSequence<TLetter>> observed)
        where TLetter : struct, Enum
    {
        ArgumentNullException.ThrowIfNull(observed);
        var sequences = Taxa.ToDictionary(t => t, t => observed(t) ?? throw new ArgumentException($"No sequence for {t}.", nameof(observed)));
        var length = sequences[Taxa[0]].Count;
        var other = Taxa.FirstOrDefault(t => sequences[t].Count != length);
        return other is not null
            ? throw new ArgumentException($"The sequences of {Taxa[0]} and {other} differ in length: align them first.", nameof(observed))
            : new SiteParsimony([.. Enumerable.Range(0, length).Select(i => Fitch(t => sequences[t][i]).Changes)]);
    }

    /// <summary>The smallest total cost of the changes on the tree, for any costs (Sankoff).</summary>
    /// <param name="states">All states that inner nodes may take.</param>
    /// <param name="cost">The cost of a change from the first state, nearer the root, to the second; not negative.</param>
    /// <param name="observed">The state of each taxon.</param>
    public SankoffParsimony<TState> Sankoff<TState>(IReadOnlyList<TState> states, Func<TState, TState, Rational> cost, Func<Taxon, TState> observed)
        where TState : notnull
    {
        ArgumentNullException.ThrowIfNull(states);
        ArgumentNullException.ThrowIfNull(cost);
        ArgumentNullException.ThrowIfNull(observed);
        var k = states.Count;
        if (k == 0 || states.Distinct().Count() != k)
        {
            throw new ArgumentException("The states are a non-empty list without repetitions.", nameof(states));
        }

        var price = new Rational[k, k];
        for (var i = 0; i < k; i++)
        {
            for (var j = 0; j < k; j++)
            {
                price[i, j] = cost(states[i], states[j]);
                if (price[i, j] < Rational.Zero)
                {
                    throw new ArgumentOutOfRangeException(nameof(cost), $"The change from {states[i]} to {states[j]} has a negative cost.");
                }
            }
        }

        // best[node][i]: the cost below the node with state i there, null if impossible
        var best = new Dictionary<DescentTree, Rational?[]>();
        var choice = new Dictionary<DescentTree, int[]>();
        Up(this);
        var root = Cheapest(i => best[this][i]);
        var result = new Dictionary<DescentTree, TState>();
        Down(this, root.Index);
        return new(this, root.Cost, result);

        (int Index, Rational Cost) Cheapest(Func<int, Rational?> of)
        {
            var (index, least) = (-1, Rational.Zero);
            for (var i = 0; i < k; i++)
            {
                if (of(i) is { } c && (index < 0 || c < least))
                {
                    (index, least) = (i, c);
                }
            }

            return (index, least);
        }

        void Up(DescentTree node)
        {
            var values = new Rational?[k];
            if (node.Taxon is { } taxon)
            {
                var state = observed(taxon);
                var at = Enumerable.Range(0, k).FirstOrDefault(i => EqualityComparer<TState>.Default.Equals(states[i], state), -1);
                if (at < 0)
                {
                    throw new ArgumentException($"The state {state} of {taxon} is not in the list of states.", nameof(observed));
                }

                values[at] = Rational.Zero;
            }
            else
            {
                foreach (var branch in node.Children)
                {
                    Up(branch.Child);
                    choice[branch.Child] = new int[k];
                }

                for (var i = 0; i < k; i++)
                {
                    var total = Rational.Zero;
                    foreach (var branch in node.Children)
                    {
                        var (j, least) = Cheapest(j => best[branch.Child][j] is { } below ? below + price[i, j] : null);
                        choice[branch.Child][i] = j;
                        total += least;
                    }

                    values[i] = total;
                }
            }

            best[node] = values;
        }

        void Down(DescentTree node, int state)
        {
            result[node] = states[state];
            foreach (var branch in node.Children)
            {
                Down(branch.Child, choice[branch.Child][state]);
            }
        }
    }

    /// <summary>The Newick notation. Lengths are exact: as decimals where they end, otherwise as fractions <c>p/q</c>, which
    /// only <see cref="Parse(string)"/> reads; use <see cref="ToNewick(int)"/> for other programs.</summary>
    public string ToNewick() => Write(null);

    /// <summary>The Newick notation with lengths rounded to a number of decimal places.</summary>
    public string ToNewick(int places)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(places);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(places, 1000);
        return Write(places);
    }

    /// <inheritdoc/>
    public override string ToString() => ToNewick();

    /// <summary>Reads the Newick notation; every leaf label becomes a new taxon. Labels of inner nodes and comments are
    /// skipped.</summary>
    /// <exception cref="FormatException">The text is no tree; the message names the position.</exception>
    public static DescentTree Parse(string newick) => NewickReader.Read(newick, null);

    /// <summary>Reads the Newick notation with the leaves resolved to the given taxa by name.</summary>
    /// <exception cref="FormatException">A leaf label is none of them.</exception>
    public static DescentTree Parse(string newick, params Taxon[] taxa)
    {
        ArgumentNullException.ThrowIfNull(taxa);
        var known = new Dictionary<string, Taxon>(StringComparer.Ordinal);
        foreach (var taxon in taxa)
        {
            ArgumentNullException.ThrowIfNull(taxon, nameof(taxa));
            if (!known.TryAdd(taxon.Name, taxon))
            {
                throw new ArgumentException($"Two taxa are called {taxon}.", nameof(taxa));
            }
        }

        return NewickReader.Read(newick, known);
    }

    internal static DescentTree Node(params DescentEdge[] branches) => Join(branches);

    private void Contains(Taxon taxon, string name)
    {
        ArgumentNullException.ThrowIfNull(taxon, name);
        if (!Taxa.Contains(taxon))
        {
            throw new ArgumentException($"{taxon} is not in the tree.", name);
        }
    }

    private Rational Down(Taxon taxon)
    {
        var (node, sum) = (this, Rational.Zero);
        while (node.Taxon is null)
        {
            var branch = node.Children.First(c => c.Child.Taxa.Contains(taxon));
            sum += branch.Length ?? throw new InvalidOperationException($"A branch above {taxon} has no length.");
            node = branch.Child;
        }

        return sum;
    }

    private string Write(int? places)
    {
        var text = new StringBuilder();
        Append(this);
        return text.Append(';').ToString();

        void Append(DescentTree node)
        {
            if (node.Taxon is { } taxon)
            {
                var quote = taxon.Name.Any(c => char.IsWhiteSpace(c) || "()[]':;,_".Contains(c));
                text.Append(quote ? $"'{taxon.Name.Replace("'", "''", StringComparison.Ordinal)}'" : taxon.Name);
                return;
            }

            text.Append('(');
            for (var i = 0; i < node.Children.Length; i++)
            {
                text.Append(i == 0 ? "" : ",");
                Append(node.Children[i].Child);
                if (node.Children[i].Length is { } length)
                {
                    text.Append(':').Append(Number(length, places));
                }
            }

            text.Append(')');
        }
    }

    private static string Number(Rational value, int? places)
    {
        var (n, d) = (BigInteger.Abs(value.Numerator), value.Denominator);
        var digits = places ?? 0;
        if (places is null)
        {
            var (rest, twos, fives) = (d, 0, 0);
            for (; rest.IsEven; rest /= 2)
            {
                twos++;
            }

            for (; (rest % 5).IsZero; rest /= 5)
            {
                fives++;
            }

            if (!rest.IsOne)
            {
                return value.Numerator.ToString(CultureInfo.InvariantCulture) + "/" + d.ToString(CultureInfo.InvariantCulture);
            }

            digits = Math.Max(twos, fives);
        }

        var scaled = (2 * n * BigInteger.Pow(10, digits) + d) / (2 * d);
        var text = scaled.ToString(CultureInfo.InvariantCulture).PadLeft(digits + 1, '0');
        var sign = value.Numerator.Sign < 0 && !scaled.IsZero ? "-" : "";
        return sign + (digits == 0 ? text : text[..^digits] + "." + text[^digits..]);
    }
}

/// <summary>The result of a count of changes on a tree.</summary>
public sealed class Parsimony<TState>
    where TState : notnull
{
    private readonly Dictionary<DescentTree, TState> _states;

    internal Parsimony(DescentTree tree, int changes, Dictionary<DescentTree, TState> states)
        => (Tree, Changes, _states) = (tree, changes, states);

    /// <summary>The tree.</summary>
    public DescentTree Tree { get; }

    /// <summary>The smallest number of changes.</summary>
    public int Changes { get; }

    /// <summary>The state of a node in one assignment with that number of changes.</summary>
    public TState StateAt(DescentTree node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return _states.TryGetValue(node, out var state) ? state : throw new ArgumentException("The node is not in the tree.", nameof(node));
    }
}

/// <summary>The result of Sankoff's recursion.</summary>
public sealed class SankoffParsimony<TState>
    where TState : notnull
{
    private readonly Dictionary<DescentTree, TState> _states;

    internal SankoffParsimony(DescentTree tree, Rational cost, Dictionary<DescentTree, TState> states)
        => (Tree, Cost, _states) = (tree, cost, states);

    /// <summary>The tree.</summary>
    public DescentTree Tree { get; }

    /// <summary>The smallest total cost.</summary>
    public Rational Cost { get; }

    /// <summary>The state of a node in one assignment with that cost.</summary>
    public TState StateAt(DescentTree node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return _states.TryGetValue(node, out var state) ? state : throw new ArgumentException("The node is not in the tree.", nameof(node));
    }
}

/// <summary>The smallest numbers of changes of aligned sequences, site by site.</summary>
public sealed class SiteParsimony
{
    internal SiteParsimony(ImmutableArray<int> sites) => Sites = sites;

    /// <summary>The number for each site.</summary>
    public ImmutableArray<int> Sites { get; }

    /// <summary>The total.</summary>
    public int Changes => Sites.Sum();
}

// the Newick notation: tree = subtree ';', subtree = [ '(' subtree [':' length] { ',' subtree [':' length] } ')' ] [label]
internal sealed class NewickReader
{
    private const int MaxDepth = 1998;

    private readonly string _text;
    private readonly Dictionary<string, Taxon>? _known;
    private readonly Dictionary<string, Taxon> _used = new(StringComparer.Ordinal);
    private int _at;

    private NewickReader(string text, Dictionary<string, Taxon>? known) => (_text, _known) = (text, known);

    public static DescentTree Read(string text, Dictionary<string, Taxon>? known)
    {
        ArgumentNullException.ThrowIfNull(text);
        var reader = new NewickReader(text, known);
        var tree = reader.Subtree(0);
        if (reader.Peek() == ':')
        {
            reader._at++;
            if (!reader.Length().IsZero)
            {
                throw reader.Error("a length above the root has no meaning here");
            }
        }

        reader.Expect(';');
        return reader.Peek() == '\0' ? tree : throw reader.Error("text after the ';'");
    }

    private DescentTree Subtree(int depth)
    {
        if (depth > MaxDepth)
        {
            throw Error($"more than {MaxDepth} levels");
        }

        if (Peek() != '(')
        {
            var name = Label();
            if (name.Length == 0)
            {
                throw Error("a leaf needs a label");
            }

            Taxon? taxon = null;
            if (_known is not null && !_known.TryGetValue(name, out taxon))
            {
                throw Error($"'{name}' is none of the given taxa");
            }

            taxon ??= Taxon.New(name);
            return _used.TryAdd(name, taxon) ? DescentTree.Leaf(taxon) : throw Error($"'{name}' occurs twice");
        }

        _at++;
        var branches = new List<DescentEdge>();
        while (true)
        {
            var child = Subtree(depth + 1);
            Rational? length = null;
            if (Peek() == ':')
            {
                _at++;
                length = Length();
            }

            branches.Add(new DescentEdge(child, length));
            if (Peek() != ',')
            {
                break;
            }

            _at++;
        }

        Expect(')');
        _ = Label();
        return branches.Count < 2 ? throw Error("a node has at least two branches") : DescentTree.Node([.. branches]);
    }

    // the next character that is not blank or part of a comment
    private char Peek()
    {
        while (_at < _text.Length)
        {
            if (char.IsWhiteSpace(_text[_at]))
            {
                _at++;
            }
            else if (_text[_at] == '[')
            {
                var end = _text.IndexOf(']', _at);
                _at = end < 0 ? throw Error("a comment is not closed") : end + 1;
            }
            else
            {
                return _text[_at];
            }
        }

        return '\0';
    }

    private void Expect(char c)
    {
        if (Peek() != c)
        {
            throw Error($"'{c}' expected");
        }

        _at++;
    }

    private string Label()
    {
        var name = new StringBuilder();
        if (Peek() == '\'')
        {
            for (_at++; _at < _text.Length; _at++)
            {
                if (_text[_at] != '\'')
                {
                    name.Append(_text[_at]);
                }
                else if (_at + 1 < _text.Length && _text[_at + 1] == '\'')
                {
                    name.Append(_text[_at++]);
                }
                else
                {
                    _at++;
                    return name.ToString();
                }
            }

            throw Error("a quoted label is not closed");
        }

        while (_at < _text.Length && !char.IsWhiteSpace(_text[_at]) && !"()[]':;,".Contains(_text[_at]))
        {
            name.Append(_text[_at] == '_' ? ' ' : _text[_at]);
            _at++;
        }

        return name.ToString();
    }

    // a decimal number with an optional power of ten, or a fraction p/q
    private Rational Length()
    {
        _ = Peek();
        var start = _at;
        while (_at < _text.Length && (char.IsAsciiDigit(_text[_at]) || "+-./eE".Contains(_text[_at])))
        {
            _at++;
        }

        var text = _text[start.._at];
        if (text.Contains('/'))
        {
            return Rational.TryParse(text, out var fraction) ? fraction : throw Error($"'{text}' is no length");
        }

        var e = text.IndexOfAny(['e', 'E']);
        var exponent = 0;
        if (e >= 0 && (!int.TryParse(text[(e + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out exponent) || Math.Abs((long)exponent) > 1000))
        {
            throw Error($"'{text}' is no length");
        }

        var mantissa = e < 0 ? text : text[..e];
        var point = mantissa.IndexOf('.');
        if (point >= 0)
        {
            exponent -= mantissa.Length - point - 1;
            mantissa = mantissa.Remove(point, 1);
        }

        if (!BigInteger.TryParse(mantissa, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var whole))
        {
            throw Error($"'{text}' is no length");
        }

        return exponent >= 0 ? new Rational(whole * BigInteger.Pow(10, exponent)) : new Rational(whole, BigInteger.Pow(10, -exponent));
    }

    private FormatException Error(string what) => new($"Newick, position {_at + 1}: {what}.");
}
