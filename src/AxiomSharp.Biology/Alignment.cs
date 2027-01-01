namespace AxiomSharp.Biology;

/// <summary>Which parts of the two sequences an alignment has to cover.</summary>
public enum AlignmentKind
{
    /// <summary>Both sequences from the first to the last letter (Needleman and Wunsch).</summary>
    Global,

    /// <summary>The best pair of segments (Smith and Waterman).</summary>
    Local,

    /// <summary>Both sequences completely, gaps before and after the overlap cost nothing.</summary>
    SemiGlobal,
}

/// <summary>Scores of pairs of letters.</summary>
public sealed class ScoreMatrix<TLetter>
    where TLetter : struct
{
    private readonly Func<TLetter, TLetter, Rational> _score;

    /// <summary>The matrix given by a function of the two letters.</summary>
    public ScoreMatrix(Func<TLetter, TLetter, Rational> score) => _score = score ?? throw new ArgumentNullException(nameof(score));

    /// <summary>The score of pairing <paramref name="first"/> with <paramref name="second"/>.</summary>
    public Rational this[TLetter first, TLetter second] => _score(first, second);
}

/// <summary>
/// Scores of an alignment: pairs by a matrix, a gap of length $k$ by $\text{open}+(k-1)\cdot\text{extend}$. Gap scores are
/// not positive; larger totals are better.
/// </summary>
public sealed record Scoring<TLetter>(ScoreMatrix<TLetter> Matrix, Rational GapOpen, Rational GapExtend)
    where TLetter : struct;

/// <summary>Scores that only distinguish equal and different letters.</summary>
public sealed record Scoring(Rational Match, Rational Mismatch, Rational GapOpen, Rational GapExtend)
{
    /// <summary>One score for a match, one for a mismatch and one for every letter of a gap.</summary>
    public static Scoring Simple(Rational match, Rational mismatch, Rational gap) => new(match, mismatch, gap, gap);

    /// <summary>Affine gaps: opening a gap and every further letter of it have their own score.</summary>
    public static Scoring Affine(Rational match, Rational mismatch, Rational gapOpen, Rational gapExtend) => new(match, mismatch, gapOpen, gapExtend);

    /// <summary>The same scores as a matrix over an alphabet.</summary>
    public Scoring<TLetter> Over<TLetter>()
        where TLetter : struct
        => new(new ScoreMatrix<TLetter>((a, b) => EqualityComparer<TLetter>.Default.Equals(a, b) ? Match : Mismatch), GapOpen, GapExtend);
}

/// <summary>One column of an alignment; a missing letter is a gap.</summary>
public readonly record struct AlignmentColumn<TLetter>(TLetter? First, TLetter? Second)
    where TLetter : struct;

/// <summary>One alignment.</summary>
/// <param name="Columns">The columns from left to right.</param>
/// <param name="FirstStart">Position (from $0$) of the first column in the first sequence; only a local alignment starts inside.</param>
/// <param name="SecondStart">The same in the second sequence.</param>
public sealed record PairwiseAlignment<TLetter>(ImmutableArray<AlignmentColumn<TLetter>> Columns, int FirstStart, int SecondStart)
    where TLetter : struct
{
    /// <summary>The two rows, one above the other, with <c>-</c> for gaps.</summary>
    public override string ToString()
        => string.Concat(Columns.Select(c => Letter(c.First))) + Environment.NewLine + string.Concat(Columns.Select(c => Letter(c.Second)));

    private static string Letter(TLetter? letter) => letter is not { } l ? "-" : l.ToString() == nameof(AminoAcid.Stop) ? "*" : l.ToString()!;
}

/// <summary>The optimal alignments of two sequences.</summary>
public sealed class AlignmentResult<TLetter>
    where TLetter : struct
{
    private readonly AlignmentTable<TLetter> _table;

    internal AlignmentResult(AlignmentTable<TLetter> table) => _table = table;

    /// <summary>The optimal score.</summary>
    public Rational Score => _table.Score;

    /// <summary>The number of different optimal alignments.</summary>
    public BigInteger Count => _table.Count;

    /// <summary>All optimal alignments, built while they are enumerated.</summary>
    public IEnumerable<PairwiseAlignment<TLetter>> All => _table.Alignments();

    /// <summary>One optimal alignment.</summary>
    public PairwiseAlignment<TLetter> Best => All.First();

    /// <summary>
    /// The table of the recurrence: entry $(i,j)$ is the best score of an alignment ending after $i$ letters of the first and
    /// $j$ letters of the second sequence, <c>null</c> where there is none.
    /// </summary>
    public Rational?[,] Table() => _table.Best();
}

/// <summary>Optimal pairwise alignment by dynamic programming with three states (pair, gap in the second, gap in the first).</summary>
public static class Alignment
{
    /// <summary>Optimal alignments with equal and different letters scored by <paramref name="scoring"/>.</summary>
    public static AlignmentResult<TLetter> Align<TLetter>(IReadOnlyList<TLetter> first, IReadOnlyList<TLetter> second, Scoring scoring, AlignmentKind kind = AlignmentKind.Global)
        where TLetter : struct
    {
        ArgumentNullException.ThrowIfNull(scoring);
        return Align(first, second, scoring.Over<TLetter>(), kind);
    }

    /// <summary>
    /// Optimal alignments. A local alignment has no beginning or end of score $\le 0$ to spare and pairs letters in its first and
    /// last column; so does the overlap of a semi-global one.
    /// </summary>
    /// <exception cref="ArgumentException">A gap score is positive.</exception>
    public static AlignmentResult<TLetter> Align<TLetter>(IReadOnlyList<TLetter> first, IReadOnlyList<TLetter> second, Scoring<TLetter> scoring, AlignmentKind kind = AlignmentKind.Global)
        where TLetter : struct
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(scoring);
        if (scoring.GapOpen > Rational.Zero || scoring.GapExtend > Rational.Zero)
        {
            throw new ArgumentException("Gap scores must not be positive.", nameof(scoring));
        }

        var table = new AlignmentTable<TLetter>(first, second, scoring, kind);
        Steps.Add($"{kind} alignment: each entry is the best of a pair, a gap in the second and a gap in the first sequence", Expression.Constant(table.Score), "dynamic programming");
        return new AlignmentResult<TLetter>(table);
    }

    /// <summary>The smallest number of letters to insert, delete or replace to turn one sequence into the other.</summary>
    public static int EditDistance<TLetter>(IReadOnlyList<TLetter> first, IReadOnlyList<TLetter> second)
        where TLetter : struct
        => -(int)Align(first, second, Scoring.Simple(0, -1, -1)).Score.Numerator;
}

internal sealed class AlignmentTable<TLetter>
    where TLetter : struct
{
    // states: a pair, a letter of the first above a gap, a letter of the second below a gap; Start is the empty alignment
    private const int Pair = 0, InFirst = 1, InSecond = 2, Start = 3;

    private readonly IReadOnlyList<TLetter> _a, _b;
    private readonly AlignmentKind _kind;
    private readonly Rational?[,,] _value;
    private readonly BigInteger[,,] _count;
    private readonly List<(int I, int J, int State)>?[,,] _from;
    private readonly List<(int I, int J, int State)> _ends = [];

    public AlignmentTable(IReadOnlyList<TLetter> a, IReadOnlyList<TLetter> b, Scoring<TLetter> scoring, AlignmentKind kind)
    {
        (_a, _b, _kind) = (a, b, kind);
        int n = a.Count, m = b.Count;
        _value = new Rational?[n + 1, m + 1, 3];
        _count = new BigInteger[n + 1, m + 1, 3];
        _from = new List<(int, int, int)>?[n + 1, m + 1, 3];
        Rational? best = null;
        if (kind == AlignmentKind.Local)
        {
            // the best value first: an alignment is not continued behind it
            best = Fill(scoring, null);
        }

        best = Fill(scoring, best);
        if (kind == AlignmentKind.Global)
        {
            best = n == 0 && m == 0 ? Rational.Zero : Max(Enumerable.Range(0, 3).Select(s => _value[n, m, s]));
        }
        else if (kind == AlignmentKind.SemiGlobal)
        {
            best = n == 0 || m == 0 ? Rational.Zero : Max(Ends().Select(e => _value[e.I, e.J, Pair]));
        }

        Score = best ?? Rational.Zero;
        if (kind == AlignmentKind.Global && n == 0 && m == 0 || kind == AlignmentKind.SemiGlobal && (n == 0 || m == 0)
            || kind == AlignmentKind.Local && best is null)
        {
            Count = BigInteger.One;
            return;
        }

        var candidates = kind switch
        {
            AlignmentKind.Global => Enumerable.Range(0, 3).Select(s => (I: n, J: m, State: s)),
            AlignmentKind.SemiGlobal => Ends(),
            _ => from i in Enumerable.Range(1, n) from j in Enumerable.Range(1, m) select (I: i, J: j, State: Pair),
        };
        _ends.AddRange(candidates.Where(e => _value[e.I, e.J, e.State] == Score));
        foreach (var (i, j, s) in _ends)
        {
            Count += _count[i, j, s];
        }
    }

    public Rational Score { get; }

    public BigInteger Count { get; }

    public Rational?[,] Best()
    {
        var result = new Rational?[_a.Count + 1, _b.Count + 1];
        for (var i = 0; i <= _a.Count; i++)
        {
            for (var j = 0; j <= _b.Count; j++)
            {
                result[i, j] = i == 0 && j == 0 ? Rational.Zero : Max(Enumerable.Range(0, 3).Select(s => _value[i, j, s]));
            }
        }

        return result;
    }

    private IEnumerable<(int I, int J, int State)> Ends()
        => Enumerable.Range(1, _a.Count).Select(i => (I: i, J: _b.Count, State: Pair))
            .Concat(Enumerable.Range(1, Math.Max(0, _b.Count - 1)).Select(j => (I: _a.Count, J: j, State: Pair)));

    private static Rational? Max(IEnumerable<Rational?> values)
    {
        Rational? best = null;
        foreach (var v in values)
        {
            if (v is { } x && (best is not { } y || x > y))
            {
                best = x;
            }
        }

        return best;
    }

    private Rational? Fill(Scoring<TLetter> scoring, Rational? localBest)
    {
        int n = _a.Count, m = _b.Count;
        Rational? best = null;
        var options = new (int State, Rational Value)[4];
        for (var i = 0; i <= n; i++)
        {
            for (var j = 0; j <= m; j++)
            {
                for (var state = 0; state < 3; state++)
                {
                    int pi = state == InSecond ? i : i - 1, pj = state == InFirst ? j : j - 1;
                    _value[i, j, state] = null;
                    _count[i, j, state] = 0;
                    _from[i, j, state] = null;
                    if (pi < 0 || pj < 0)
                    {
                        continue;
                    }

                    var used = 0;
                    var starts = _kind switch
                    {
                        AlignmentKind.Global => pi == 0 && pj == 0,
                        AlignmentKind.SemiGlobal => state == Pair && (pi == 0 || pj == 0),
                        _ => state == Pair,
                    };
                    if (starts)
                    {
                        options[used++] = (Start, state == Pair ? Rational.Zero : scoring.GapOpen);
                    }

                    for (var previous = 0; previous < 3; previous++)
                    {
                        if (_value[pi, pj, previous] is not { } v
                            || (_kind == AlignmentKind.Local && (v <= Rational.Zero || (previous == Pair && v == localBest))))
                        {
                            continue;
                        }

                        var gap = previous == state ? scoring.GapExtend : scoring.GapOpen;
                        options[used++] = (previous, state == Pair ? v : v + gap);
                    }

                    if (used == 0)
                    {
                        continue;
                    }

                    var top = options[0].Value;
                    for (var k = 1; k < used; k++)
                    {
                        top = options[k].Value > top ? options[k].Value : top;
                    }

                    var from = new List<(int, int, int)>();
                    for (var k = 0; k < used; k++)
                    {
                        if (options[k].Value == top)
                        {
                            from.Add((pi, pj, options[k].State));
                            _count[i, j, state] += options[k].State == Start ? BigInteger.One : _count[pi, pj, options[k].State];
                        }
                    }

                    var value = state == Pair ? top + scoring.Matrix[_a[i - 1], _b[j - 1]] : top;
                    _value[i, j, state] = value;
                    _from[i, j, state] = from;
                    if (state == Pair && value > Rational.Zero && (best is not { } b || value > b))
                    {
                        best = value;
                    }
                }
            }
        }

        return best;
    }

    public IEnumerable<PairwiseAlignment<TLetter>> Alignments()
    {
        if (_ends.Count == 0)
        {
            var columns = _kind == AlignmentKind.SemiGlobal
                ? [.. _a.Select(x => new AlignmentColumn<TLetter>(x, null)), .. _b.Select(y => new AlignmentColumn<TLetter>(null, y))]
                : ImmutableArray<AlignmentColumn<TLetter>>.Empty;
            yield return new PairwiseAlignment<TLetter>(columns, 0, 0);
            yield break;
        }

        foreach (var end in _ends)
        {
            // depth first without recursion: each entry holds a cell and the columns behind it as a linked list
            var stack = new Stack<(int I, int J, int State, Node? Tail)>();
            stack.Push((end.I, end.J, end.State, null));
            while (stack.TryPop(out var cell))
            {
                var (i, j, state, tail) = cell;
                var node = new Node(new AlignmentColumn<TLetter>(state == InSecond ? null : _a[i - 1], state == InFirst ? null : _b[j - 1]), tail);
                foreach (var (pi, pj, previous) in _from[i, j, state]!)
                {
                    if (previous == Start)
                    {
                        yield return Build(node, pi, pj, end.I, end.J);
                    }
                    else
                    {
                        stack.Push((pi, pj, previous, node));
                    }
                }
            }
        }
    }

    private PairwiseAlignment<TLetter> Build(Node head, int i, int j, int endI, int endJ)
    {
        var columns = ImmutableArray.CreateBuilder<AlignmentColumn<TLetter>>();
        if (_kind == AlignmentKind.SemiGlobal)
        {
            columns.AddRange(Enumerable.Range(0, i).Select(k => new AlignmentColumn<TLetter>(_a[k], null)));
            columns.AddRange(Enumerable.Range(0, j).Select(k => new AlignmentColumn<TLetter>(null, _b[k])));
        }

        for (Node? node = head; node is not null; node = node.Next)
        {
            columns.Add(node.Column);
        }

        if (_kind == AlignmentKind.SemiGlobal)
        {
            columns.AddRange(Enumerable.Range(endI, _a.Count - endI).Select(k => new AlignmentColumn<TLetter>(_a[k], null)));
            columns.AddRange(Enumerable.Range(endJ, _b.Count - endJ).Select(k => new AlignmentColumn<TLetter>(null, _b[k])));
        }

        return new PairwiseAlignment<TLetter>(columns.ToImmutable(), _kind == AlignmentKind.Local ? i : 0, _kind == AlignmentKind.Local ? j : 0);
    }

    private sealed record Node(AlignmentColumn<TLetter> Column, Node? Next);
}
