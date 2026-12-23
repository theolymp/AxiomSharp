using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Topology;

/// <summary>
/// A topology on a finite set $X$ (at most 62 points): a family $\tau$ of open sets with $\emptyset, X \in \tau$ that is closed under
/// unions and intersections. Internally every subset is a bit mask, so all operations are exact and fast.
/// </summary>
/// <typeparam name="T">Point type (compared with its default equality).</typeparam>
public sealed class FiniteTopology<T> where T : notnull
{
    private readonly T[] _points;
    private readonly Dictionary<T, int> _index;
    private readonly HashSet<ulong> _open;
    private readonly ulong _all;

    /// <summary>Creates a topology and verifies the axioms.</summary>
    /// <exception cref="ArgumentException">The family is not a topology on the points.</exception>
    public FiniteTopology(IEnumerable<T> points, IEnumerable<IEnumerable<T>> openSets)
    {
        _points = points.Distinct().ToArray();
        if (_points.Length is 0 or > 62)
        {
            throw new ArgumentException("A finite topology needs 1 to 62 points.");
        }

        _index = new Dictionary<T, int>();
        for (var i = 0; i < _points.Length; i++)
        {
            _index[_points[i]] = i;
        }

        _all = (1UL << _points.Length) - 1;
        _open = openSets.Select(ToMask).ToHashSet();
        if (!_open.Contains(0UL))
        {
            throw new ArgumentException("The empty set must be open.");
        }

        if (!_open.Contains(_all))
        {
            throw new ArgumentException("The whole space must be open.");
        }

        var list = _open.ToArray();
        foreach (var a in list)
        {
            foreach (var b in list)
            {
                if (!_open.Contains(a | b) || !_open.Contains(a & b))
                {
                    throw new ArgumentException("The family is not closed under unions and intersections.");
                }
            }
        }
    }

    private FiniteTopology(T[] points, HashSet<ulong> open)
    {
        _points = points;
        _index = new Dictionary<T, int>();
        for (var i = 0; i < _points.Length; i++)
        {
            _index[_points[i]] = i;
        }

        _all = (1UL << _points.Length) - 1;
        _open = open;
    }

    /// <summary>The discrete topology: every subset is open.</summary>
    public static FiniteTopology<T> Discrete(IEnumerable<T> points)
    {
        var p = points.Distinct().ToArray();
        if (p.Length is 0 or > 20)
        {
            throw new ArgumentException("The discrete topology is enumerated explicitly: 1 to 20 points.");
        }

        var all = new HashSet<ulong>();
        for (ulong m = 0; m < 1UL << p.Length; m++)
        {
            all.Add(m);
        }

        return new FiniteTopology<T>(p, all);
    }

    /// <summary>The indiscrete topology $\{\emptyset, X\}$.</summary>
    public static FiniteTopology<T> Indiscrete(IEnumerable<T> points)
    {
        var p = points.Distinct().ToArray();
        if (p.Length is 0 or > 62)
        {
            throw new ArgumentException("1 to 62 points.");
        }

        return new FiniteTopology<T>(p, [0UL, (1UL << p.Length) - 1]);
    }

    /// <summary>
    /// The coarsest topology containing the given <paramref name="subbasis"/>: all finite intersections form a basis,
    /// all unions of basis sets are open.
    /// </summary>
    public static FiniteTopology<T> Generate(IEnumerable<T> points, IEnumerable<IEnumerable<T>> subbasis)
    {
        var proto = new FiniteTopology<T>(points.Distinct().ToArray(), [0UL]);
        var all = proto._all;
        var sets = new HashSet<ulong> { all };
        foreach (var s in subbasis)
        {
            sets.Add(proto.ToMask(s));
        }

        Close(sets, (a, b) => a & b);
        sets.Add(0UL);
        Close(sets, (a, b) => a | b);
        return new FiniteTopology<T>(proto._points, sets);
    }

    private static void Close(HashSet<ulong> sets, Func<ulong, ulong, ulong> op)
    {
        bool changed;
        do
        {
            changed = false;
            var arr = sets.ToArray();
            foreach (var a in arr)
            {
                foreach (var b in arr)
                {
                    changed |= sets.Add(op(a, b));
                }
            }
        } while (changed);
    }

    private ulong ToMask(IEnumerable<T> set)
    {
        ulong m = 0;
        foreach (var x in set)
        {
            if (!_index.TryGetValue(x, out var i))
            {
                throw new ArgumentException($"Point '{x}' is not in the space.");
            }

            m |= 1UL << i;
        }
        return m;
    }

    private HashSet<T> ToSet(ulong m)
    {
        var s = new HashSet<T>();
        for (var i = 0; i < _points.Length; i++)
        {
            if ((m >> i & 1) == 1)
            {
                s.Add(_points[i]);
            }
        }

        return s;
    }

    /// <summary>The points of the space.</summary>
    public IReadOnlyList<T> Points => _points;

    /// <summary>All open sets.</summary>
    public IReadOnlyList<IReadOnlySet<T>> OpenSets => _open.OrderBy(m => m).Select(m => (IReadOnlySet<T>)ToSet(m)).ToList();

    /// <summary>Number of open sets.</summary>
    public int OpenSetCount => _open.Count;

    /// <summary>True if <paramref name="set"/> is open.</summary>
    public bool IsOpen(IEnumerable<T> set) => _open.Contains(ToMask(set));

    /// <summary>True if the complement of <paramref name="set"/> is open.</summary>
    public bool IsClosed(IEnumerable<T> set) => _open.Contains(~ToMask(set) & _all);

    private ulong InteriorMask(ulong a) => _open.Where(o => (o & ~a) == 0).Aggregate(0UL, (s, o) => s | o);
    private ulong ClosureMask(ulong a) => ~InteriorMask(~a & _all) & _all;

    /// <summary>Interior: the union of all open subsets of the set.</summary>
    public ISet<T> Interior(IEnumerable<T> set) => ToSet(InteriorMask(ToMask(set)));

    /// <summary>Closure: the smallest closed superset.</summary>
    public ISet<T> Closure(IEnumerable<T> set) => ToSet(ClosureMask(ToMask(set)));

    /// <summary>Boundary $\overline A \setminus A^\circ$.</summary>
    public ISet<T> Boundary(IEnumerable<T> set)
    {
        var a = ToMask(set);
        return ToSet(ClosureMask(a) & ~InteriorMask(a));
    }

    private IEnumerable<ulong> Clopen() => _open.Where(o => _open.Contains(~o & _all));

    /// <summary>A space is connected if its only clopen subsets are $\emptyset$ and $X$.</summary>
    public bool IsConnected() => Clopen().Count() == 2;

    /// <summary>
    /// Connected components. In a finite space the component of $x$ is the smallest clopen set containing $x$.
    /// </summary>
    public IReadOnlyList<IReadOnlySet<T>> ConnectedComponents()
    {
        var clopen = Clopen().ToArray();
        var result = new HashSet<ulong>();
        for (var i = 0; i < _points.Length; i++)
        {
            result.Add(clopen.Where(c => (c >> i & 1) == 1).Aggregate(_all, (s, c) => s & c));
        }

        return result.OrderBy(m => m).Select(m => (IReadOnlySet<T>)ToSet(m)).ToList();
    }

    /// <summary>Kolmogorov ($T_0$): distinct points are distinguished by an open set containing exactly one of them.</summary>
    public bool IsT0() => Pairs().All(p => _open.Any(o => ((o >> p.i & 1) ^ (o >> p.j & 1)) == 1));

    /// <summary>Fréchet ($T_1$): for $x \ne y$ some open set contains $x$ but not $y$ (and vice versa); equivalently points are closed.</summary>
    public bool IsT1() => Pairs().All(p =>
        _open.Any(o => (o >> p.i & 1) == 1 && (o >> p.j & 1) == 0) && _open.Any(o => (o >> p.j & 1) == 1 && (o >> p.i & 1) == 0));

    /// <summary>Hausdorff ($T_2$): distinct points have disjoint open neighbourhoods.</summary>
    public bool IsT2() => Pairs().All(p =>
        _open.Any(a => (a >> p.i & 1) == 1 && _open.Any(b => (b >> p.j & 1) == 1 && (a & b) == 0)));

    private IEnumerable<(int i, int j)> Pairs()
    {
        for (var i = 0; i < _points.Length; i++)
        {
            for (var j = i + 1; j < _points.Length; j++)
            {
                yield return (i, j);
            }
        }
    }

    /// <summary>The subspace topology on <paramref name="subset"/>: open sets are $U \cap S$.</summary>
    public FiniteTopology<T> Subspace(IEnumerable<T> subset)
    {
        var s = subset.Distinct().ToArray();
        var sm = ToMask(s);
        return new FiniteTopology<T>(s, _open.Select(o => ToSet(o & sm)));
    }

    /// <summary>$f$ is continuous iff the preimage of every open set of the codomain is open.</summary>
    public bool IsContinuous<TU>(FiniteTopology<TU> codomain, Func<T, TU> f) where TU : notnull
    {
        foreach (var v in codomain.OpenSets)
        {
            var pre = _points.Where(p => v.Contains(f(p)));
            if (!IsOpen(pre))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>$f$ is a homeomorphism iff it is a continuous bijection with continuous inverse.</summary>
    public bool IsHomeomorphism<TU>(FiniteTopology<TU> codomain, Func<T, TU> f) where TU : notnull
    {
        var images = _points.Select(f).ToList();
        if (images.Distinct().Count() != _points.Length || images.Count != codomain._points.Length)
        {
            return false;
        }

        if (!images.All(codomain._index.ContainsKey))
        {
            return false;
        }

        var inverse = new Dictionary<TU, T>();
        for (var i = 0; i < images.Count; i++)
        {
            inverse[images[i]] = _points[i];
        }

        return IsContinuous(codomain, f) && codomain.IsContinuous(this, y => inverse[y]);
    }

    /// <inheritdoc />
    public override string ToString() => $"FiniteTopology({_points.Length} points, {_open.Count} open sets)";
}
