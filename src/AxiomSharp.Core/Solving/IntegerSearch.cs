#nullable enable

using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// Polynomial equations and inequalities in integer unknowns. Bounds follow from the constraints (interval propagation, for
/// $ax^2 + bxy + cy^2 + \dots$ with $b^2 - 4ac \lt 0$ from the discriminant); then all cases are checked, so the list is complete.
/// A quadratic equation with a square $b^2 - 4ac \ne 0$ is solved by the divisors of a number, and residues can prove that
/// there is no solution. A positive $b^2 - 4ac$ that is not a square gives families of solutions (Pell's equation), and so do
/// parabolas and pairs of lines. Without bounds otherwise only small numbers are searched, and the result is marked as incomplete.
/// </summary>
internal sealed partial class IntegerSearch
{
    private const int MaxCases = 100_000, MaxListed = 1000, SmallNumbers = 100;

    // stands for infinity: no value of a constraint gets near it
    private static readonly BigInteger Infinity = BigInteger.One << 4096;

    // min <= sum c x^e <= max
    private sealed record Constraint((BigInteger C, int[] E)[] Terms, BigInteger Min, BigInteger Max)
    {
        public bool IsEquation => Min.IsZero && Max.IsZero;
    }

    private sealed class LimitException : Exception;

    private readonly List<Constraint> _constraints = [];
    private readonly List<Condition> _others = [];          // checked at the points only
    private readonly IReadOnlyList<VariableExpression> _unknowns;
    private readonly int _n;
    private int _cases;

    private IntegerSearch(IReadOnlyList<VariableExpression> unknowns) => (_unknowns, _n) = (unknowns, unknowns.Count);

    // ---- entry points -------------------------------------------------------------------------------

    public static SystemDispatch.Outcome? Solve(IReadOnlyList<Expression> equations, IReadOnlyList<VariableExpression> unknowns, IReadOnlyList<Condition> conditions)
    {
        if (Create(equations, unknowns, conditions) is not { } search)
        {
            return null;
        }

        if (search.Obstruction() is { } modulus)
        {
            Steps.Add($"No choice of remainders modulo {modulus} satisfies the equations, so there is no integer solution", rule: "residues");
            return new([], SolutionStatus.Complete, SolutionMethod.Residues) { Description = "Residues modulo " + modulus };
        }
        if (search.ByDivisors() is { } divided)
        {
            return new(search.Points(divided), SolutionStatus.Complete, SolutionMethod.Divisors);
        }

        if (search.AllPoints() is { } all)
        {
            return new(search.Points(all), SolutionStatus.Complete, SolutionMethod.BoundedIntegerSearch);
        }

        if (search.Pell() is { } families)
        {
            return new(families, SolutionStatus.Complete, SolutionMethod.PellEquation);
        }

        if (search.Curves() is { } curve)
        {
            return new(curve.Points, SolutionStatus.Complete, curve.Method);
        }

        var box = search.Free();
        for (int i = 0; i < box.Length; i++)
        {
            box[i] = (BigInteger.Max(box[i].Min, -SmallNumbers), BigInteger.Min(box[i].Max, SmallNumbers));
        }

        if (search.Run(box) is not { Count: > 0 } some)
        {
            return null;
        }

        Steps.Add($"No bounds follow from the equations; only numbers from {-SmallNumbers} to {SmallNumbers} were checked", rule: "incomplete search");
        return new(search.Points(some), SolutionStatus.Partial, SolutionMethod.SmallIntegerSearch);
    }

    /// <summary>All integer points of the constraints, or <c>null</c> if they are not bounded or too many, or if everything is linear.</summary>
    public static List<BigInteger[]>? Region(IReadOnlyList<Expression> equations, IReadOnlyList<VariableExpression> unknowns, IReadOnlyList<Condition> conditions, bool onlyNonlinear)
        => Create(equations, unknowns, conditions) is { } search && (!onlyNonlinear || search._constraints.Any(c => c.Terms.Any(t => t.E.Sum() > 1))) ? search.AllPoints() : null;

    private static IntegerSearch? Create(IReadOnlyList<Expression> equations, IReadOnlyList<VariableExpression> unknowns, IReadOnlyList<Condition> conditions)
    {
        if (unknowns.Any(x => !Assumptions.DomainOf(x).IsInteger))
        {
            return null;
        }

        var search = new IntegerSearch(unknowns);
        var ring = new MultivariatePolynomialRing(VariableList.Of([.. unknowns]));
        foreach (var f in equations)
        {
            if (!search.Add(ring, f, RelationKind.Equal))
            {
                return null;
            }
        }

        foreach (var c in conditions.Concat(unknowns.Where(x => !x.Domain.Range.IsAll).Select(x => x.Domain.ToCondition(x))))
        {
            search.Add(ring, c);
        }

        return search;
    }

    private void Add(MultivariatePolynomialRing ring, Condition condition)
    {
        switch (condition)
        {
            case Condition.Conjunction both:
                Add(ring, both.Left);
                Add(ring, both.Right);
                break;
            case Condition.Relation { Kind: not RelationKind.NotEqual } r when Add(ring, r.Left - r.Right, r.Kind): break;
            default: _others.Add(condition); break;
        }
    }

    private bool Add(MultivariatePolynomialRing ring, Expression f, RelationKind kind)
    {
        MultivariatePolynomial<Rational> p;
        try { p = ring.FromExpression(f); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or InvalidOperationException) { return false; }
        var scale = new Rational(LinearForm.CommonDenominator(p.Terms.Select(t => t.Item2)));
        var constant = BigInteger.Zero;
        var terms = new List<(BigInteger, int[])>();
        foreach (var (m, c) in p.Terms)
        {
            int[] e = [.. Enumerable.Range(0, _n).Select(i => (int)m[i])];
            if (e.All(k => k == 0))
            {
                constant = (c * scale).Numerator;
            }
            else
            {
                terms.Add(((c * scale).Numerator, e));
            }
        }
        var (min, max) = kind switch
        {
            RelationKind.Less => (-Infinity, -constant - 1),
            RelationKind.LessOrEqual => (-Infinity, -constant),
            RelationKind.Greater => (1 - constant, Infinity),
            RelationKind.GreaterOrEqual => (-constant, Infinity),
            _ => (-constant, -constant),
        };
        // an equation keeps its constant as a term, so that it reads "= 0"
        if (kind == RelationKind.Equal)
        {
            if (!constant.IsZero)
            {
                terms.Add((constant, new int[_n]));
            }

            (min, max) = (0, 0);
        }
        _constraints.Add(new Constraint([.. terms], min, max));
        return true;
    }

    private ImmutableArray<SolutionPoint> Points(IEnumerable<BigInteger[]> points) => [.. points.Select(p => new SolutionPoint(
        VariableList.Of([.. _unknowns]), p.Select(v => (Expression)Expression.Constant(new Rational(v)))))];

    private (BigInteger Min, BigInteger Max)[] Free() => [.. Enumerable.Repeat((-Infinity, Infinity), _n)];

    // ---- bounds -------------------------------------------------------------------------------------

    private static BigInteger Clamp(BigInteger v) => BigInteger.Min(Infinity, BigInteger.Max(-Infinity, v));

    private static bool IsInfinite(BigInteger v) => BigInteger.Abs(v) >= Infinity;

    private static (BigInteger Min, BigInteger Max) Times((BigInteger Min, BigInteger Max) a, (BigInteger Min, BigInteger Max) b)
    {
        BigInteger p = a.Min * b.Min, q = a.Min * b.Max, r = a.Max * b.Min, s = a.Max * b.Max;
        return (Clamp(BigInteger.Min(BigInteger.Min(p, q), BigInteger.Min(r, s))), Clamp(BigInteger.Max(BigInteger.Max(p, q), BigInteger.Max(r, s))));
    }

    private static (BigInteger Min, BigInteger Max) Power((BigInteger Min, BigInteger Max) x, int k)
    {
        if (k == 0)
        {
            return (1, 1);
        }

        if (k == 1)
        {
            return x;
        }

        BigInteger P(BigInteger v) => IsInfinite(v) ? (v.Sign < 0 && k % 2 == 1 ? -Infinity : Infinity) : Clamp(BigInteger.Pow(v, k));
        var (a, b) = (P(x.Min), P(x.Max));
        return k % 2 == 1 ? (a, b) : x.Min.Sign < 0 && x.Max.Sign > 0 ? (0, BigInteger.Max(a, b)) : (BigInteger.Min(a, b), BigInteger.Max(a, b));
    }

    private static BigInteger Floor(BigInteger a, BigInteger b)
    {
        if (IsInfinite(a))
        {
            return a.Sign == b.Sign ? Infinity : -Infinity;
        }

        var q = BigInteger.DivRem(a, b, out var r);
        return !r.IsZero && (r.Sign < 0) != (b.Sign < 0) ? q - 1 : q;
    }

    private static BigInteger Ceiling(BigInteger a, BigInteger b) => -Floor(-a, b);

    // the largest r >= 0 with r^k <= v, for v >= 0
    private static BigInteger Root(BigInteger v, int k)
    {
        if (IsInfinite(v))
        {
            return Infinity;
        }

        BigInteger lo = 0, hi = BigInteger.One << (int)(v.GetBitLength() / k + 1);
        while (hi - lo > 1)
        {
            var mid = (lo + hi) >> 1;
            if (BigInteger.Pow(mid, k) <= v)
            {
                lo = mid;
            }
            else
            {
                hi = mid;
            }
        }
        return lo;
    }

    private static BigInteger RootUp(BigInteger v, int k)
    {
        var r = Root(v, k);
        return IsInfinite(r) || BigInteger.Pow(r, k) == v ? r : r + 1;
    }

    // narrows the ranges; false if one becomes empty
    private bool Propagate((BigInteger Min, BigInteger Max)[] x)
    {
        for (int sweep = 0; sweep < 60; sweep++)
        {
            WorkBudget.Current?.Charge(SearchStage.Search, _n + 1L);
            bool changed = false;
            foreach (var c in _constraints)
            {
                var ranges = c.Terms.Select(t =>
                {
                    var r = (Min: t.C, Max: t.C);
                    for (int i = 0; i < _n; i++)
                    {
                        if (t.E[i] > 0)
                        {
                            r = Times(r, Power(x[i], t.E[i]));
                        }
                    }

                    return r;
                }).ToArray();
                BigInteger low = 0, high = 0;
                int lowInfinite = 0, highInfinite = 0;
                foreach (var (a, b) in ranges)
                {
                    if (IsInfinite(a))
                    {
                        lowInfinite++;
                    }
                    else
                    {
                        low += a;
                    }

                    if (IsInfinite(b))
                    {
                        highInfinite++;
                    }
                    else
                    {
                        high += b;
                    }
                }
                if ((lowInfinite == 0 && low > c.Max) || (highInfinite == 0 && high < c.Min))
                {
                    return false;
                }

                for (int k = 0; k < ranges.Length; k++)
                {
                    var (a, b) = ranges[k];
                    // what the other terms leave for this one
                    bool openLow = lowInfinite - (IsInfinite(a) ? 1 : 0) > 0, openHigh = highInfinite - (IsInfinite(b) ? 1 : 0) > 0;
                    var most = openLow || IsInfinite(c.Max) ? Infinity : c.Max - (low - (IsInfinite(a) ? 0 : a));
                    var least = openHigh || IsInfinite(c.Min) ? -Infinity : c.Min - (high - (IsInfinite(b) ? 0 : b));
                    if (IsInfinite(most) && IsInfinite(least))
                    {
                        continue;
                    }

                    var term = c.Terms[k];
                    for (int i = 0; i < _n; i++)
                    {
                        int e = term.E[i];
                        if (e == 0 || x[i].Min == x[i].Max)
                        {
                            continue;
                        }

                        var rest = (Min: term.C, Max: term.C);
                        for (int j = 0; j < _n; j++)
                        {
                            if (j != i && term.E[j] > 0)
                            {
                                rest = Times(rest, Power(x[j], term.E[j]));
                            }
                        }

                        if (rest.Min.Sign <= 0 && rest.Max.Sign >= 0)
                        {
                            continue;
                        }

                        BigInteger[] lows = [Ceiling(least, rest.Min), Ceiling(least, rest.Max), Ceiling(most, rest.Min), Ceiling(most, rest.Max)];
                        BigInteger[] highs = [Floor(least, rest.Min), Floor(least, rest.Max), Floor(most, rest.Min), Floor(most, rest.Max)];
                        var (from, to) = (lows.Min(), highs.Max());
                        var (min, max) = x[i];
                        if (e % 2 == 1)
                        {
                            min = BigInteger.Max(min, from.Sign >= 0 ? RootUp(from, e) : -Root(-from, e));
                            max = BigInteger.Min(max, to.Sign >= 0 ? Root(to, e) : -RootUp(-to, e));
                        }
                        else
                        {
                            if (to.Sign < 0)
                            {
                                return false;
                            }

                            var r = Root(to, e);
                            (min, max) = (BigInteger.Max(min, -r), BigInteger.Min(max, r));
                            if (from.Sign > 0)
                            {
                                var inner = RootUp(from, e);
                                if (min > -inner)
                                {
                                    min = BigInteger.Max(min, inner);
                                }

                                if (max < inner)
                                {
                                    max = BigInteger.Min(max, -inner);
                                }
                            }
                        }
                        if (min > max)
                        {
                            return false;
                        }

                        if ((min, max) == x[i])
                        {
                            continue;
                        }

                        x[i] = (min, max);
                        changed = true;
                    }
                }
            }
            if (!changed)
            {
                break;
            }
        }
        return true;
    }

    // ---- search -------------------------------------------------------------------------------------

    private List<BigInteger[]>? AllPoints()
    {
        var x = Free();
        if (!Propagate(x))
        {
            Steps.Add("The equations and conditions contradict each other for all integers", rule: "bounds");
            return [];
        }
        if (Quadratic() is { } q && q.B * q.B - 4 * q.A * q.C is var d && d.Sign < 0)
        {
            // real y exists iff (b x + e)^2 - 4c(a x^2 + d x + f) = D x^2 + 2(b e - 2 c d) x + e^2 - 4 c f >= 0
            var h = q.B * q.E - 2 * q.C * q.D;
            var g = h * h - d * (q.E * q.E - 4 * q.C * q.F);
            if (g.Sign < 0)
            {
                return [];
            }

            var r = RootUp(g, 2);
            x[0] = (BigInteger.Max(x[0].Min, Floor(h - r, -d)), BigInteger.Min(x[0].Max, Ceiling(h + r, -d)));
            if (x[0].Min > x[0].Max || !Propagate(x))
            {
                return [];
            }
        }
        var known = Enumerable.Range(0, _n).Where(i => !IsInfinite(x[i].Min) && !IsInfinite(x[i].Max)).ToList();
        if (known.Count == 0 || Run(x) is not { } points)
        {
            return null;
        }

        Steps.Add("Bounds that follow from the equations and conditions: " + string.Join(", ", known.Select(i => $"{x[i].Min} ≤ {_unknowns[i]} ≤ {x[i].Max}")), rule: "bounds");
        Steps.Add($"{_cases} cases checked, {points.Count} solutions", rule: "complete search");
        return points;
    }

    private List<BigInteger[]>? Run((BigInteger Min, BigInteger Max)[] start)
    {
        var found = new List<BigInteger[]>();
        _cases = 0;
        try { Branch([.. start]); }
        catch (LimitException) { return null; }
        return [.. found.OrderBy(p => p, Comparer<BigInteger[]>.Create((a, b) => a.Zip(b, (u, v) => u.CompareTo(v)).FirstOrDefault(s => s != 0)))];

        void Branch((BigInteger Min, BigInteger Max)[] x)
        {
            if (++_cases > MaxCases)
            {
                throw new LimitException();
            }

            if (!Propagate(x))
            {
                return;
            }

            int at = -1, open = 0;
            for (int i = 0; i < _n; i++)
            {
                if (x[i].Min == x[i].Max)
                {
                    continue;
                }

                open++;
                if (at < 0 || x[i].Max - x[i].Min < x[at].Max - x[at].Min)
                {
                    at = i;
                }
            }
            if (open == 0)
            {
                Keep([.. x.Select(r => r.Min)]);
                return;
            }
            IEnumerable<BigInteger> values;
            if (open == 1 && _constraints.Where(c => c.IsEquation).Select(c => Univariate(c, x, at)).FirstOrDefault(p => p.Length > 1) is { } last)
            {
                values = IntegerRoots(last).Where(v => v >= x[at].Min && v <= x[at].Max);
            }
            else
            {
                if (x[at].Max - x[at].Min > MaxCases)
                {
                    throw new LimitException();
                }

                values = Enumerable.Range(0, (int)(x[at].Max - x[at].Min) + 1).Select(i => x[at].Min + i);
            }
            foreach (var v in values)
            {
                (BigInteger Min, BigInteger Max)[] next = [.. x];
                next[at] = (v, v);
                Branch(next);
            }
        }

        void Keep(BigInteger[] p)
        {
            if (!IsSolution(p))
            {
                return;
            }

            if (found.Count >= MaxListed)
            {
                throw new LimitException();
            }

            found.Add(p);
        }
    }

    private bool IsSolution(BigInteger[] p)
    {
        foreach (var c in _constraints)
        {
            var sum = BigInteger.Zero;
            foreach (var (k, e) in c.Terms)
            {
                var v = k;
                for (int i = 0; i < _n; i++)
                {
                    v *= BigInteger.Pow(p[i], e[i]);
                }

                sum += v;
            }
            if (sum < c.Min || sum > c.Max)
            {
                return false;
            }
        }
        if (_others.Count == 0)
        {
            return true;
        }

        var values = new Dictionary<string, Rational>();
        for (int i = 0; i < _n; i++)
        {
            values[_unknowns[i].Name] = new Rational(p[i]);
        }

        return _others.All(c => c.Holds(values));
    }

    // the coefficients in the open unknown after inserting the others, without leading zeros
    private BigInteger[] Univariate(Constraint c, (BigInteger Min, BigInteger Max)[] x, int at)
    {
        var p = new BigInteger[c.Terms.Max(t => t.E[at]) + 1];
        foreach (var (k, e) in c.Terms)
        {
            var v = k;
            for (int i = 0; i < _n; i++)
            {
                if (i != at)
                {
                    v *= BigInteger.Pow(x[i].Min, e[i]);
                }
            }

            p[e[at]] += v;
        }
        int length = p.Length;
        while (length > 0 && p[length - 1].IsZero)
        {
            length--;
        }

        return p[..length];
    }

    /// <summary>The integer zeros of a polynomial (coefficients from the constant upwards, degree at least 1), by bisection between the zeros of the derivative.</summary>
    internal static List<BigInteger> IntegerRoots(BigInteger[] p)
    {
        // |root| <= 1 + max |a_i / a_n|
        var bound = 2 + p[..^1].Max(c => BigInteger.Abs(c)) / BigInteger.Abs(p[^1]);
        var roots = new SortedSet<BigInteger>();
        Breaks(p, roots);
        return [.. roots];

        // numbers b such that all real zeros of q and of its derivatives lie in some [b, b + 1]
        List<BigInteger> Breaks(BigInteger[] q, SortedSet<BigInteger>? zeros)
        {
            if (q.Length <= 1)
            {
                return [];
            }

            var derivative = Enumerable.Range(1, q.Length - 1).Select(i => i * q[i]).ToArray();
            var breaks = Breaks(derivative, null);
            var result = new SortedSet<BigInteger>(breaks);
            var from = -bound;
            foreach (var to in breaks.Append(bound))
            {
                // q is monotonic on [from, to]
                if (from <= to)
                {
                    var (a, b) = (from, to);
                    int left = Value(q, a).Sign, right = Value(q, b).Sign;
                    if (left == 0) { zeros?.Add(a); result.Add(a); }
                    if (right == 0) { zeros?.Add(b); result.Add(b); }
                    if (left * right < 0)
                    {
                        while (b - a > 1)
                        {
                            var mid = (a + b) >> 1;
                            int s = Value(q, mid).Sign;
                            if (s == 0) { zeros?.Add(mid); a = mid; break; }
                            if (s == left)
                            {
                                a = mid;
                            }
                            else
                            {
                                b = mid;
                            }
                        }
                        result.Add(a);
                    }
                }
                from = to + 1;
            }
            return [.. result];
        }

        static BigInteger Value(BigInteger[] q, BigInteger v)
        {
            var sum = BigInteger.Zero;
            for (int i = q.Length - 1; i >= 0; i--)
            {
                sum = sum * v + q[i];
            }

            return sum;
        }
    }

    // ---- one quadratic equation in two unknowns -------------------------------------------------------

    private sealed record QuadraticForm(BigInteger A, BigInteger B, BigInteger C, BigInteger D, BigInteger E, BigInteger F);

    // a x^2 + b x y + c y^2 + d x + e y + f
    private QuadraticForm? Quadratic()
    {
        if (_n != 2 || _constraints.Where(c => c.IsEquation).ToList() is not [var only] || only.Terms.Any(t => t.E.Sum() > 2))
        {
            return null;
        }

        BigInteger Of(int i, int j) => only.Terms.Where(t => t.E[0] == i && t.E[1] == j).Aggregate(BigInteger.Zero, (s, t) => s + t.C);
        return new(Of(2, 0), Of(1, 1), Of(0, 2), Of(1, 0), Of(0, 1), Of(0, 0));
    }

    // D = b^2 - 4ac = k^2 > 0: the equation becomes (product of two linear forms) = N
    private List<BigInteger[]>? ByDivisors()
    {
        if (Quadratic() is not { } q)
        {
            return null;
        }

        bool swapped = q.A.IsZero && !q.C.IsZero;
        var (a, b, c, d, e, f) = swapped ? (q.C, q.B, q.A, q.E, q.D, q.F) : (q.A, q.B, q.C, q.D, q.E, q.F);
        var discriminant = b * b - 4 * a * c;
        if (discriminant.Sign <= 0 || Root(discriminant, 2) is var k && k * k != discriminant)
        {
            return null;
        }

        var h = b * d - 2 * a * e;
        var n = a.IsZero ? d * e - b * f : discriminant * (d * d - 4 * a * f) - h * h;
        if (n.IsZero || BigInteger.Abs(n) > 1_000_000_000_000)
        {
            return null;
        }

        var (u, v) = swapped ? (_unknowns[1], _unknowns[0]) : (_unknowns[0], _unknowns[1]);
        static Expression N(BigInteger value) => Expression.Constant(new Rational(value));
        var first = a.IsZero ? N(b) * u + N(e) : N(k) * (N(2 * a) * u + N(b) * v + N(d)) - (N(discriminant) * v + N(h));
        var second = a.IsZero ? N(b) * v + N(d) : N(k) * (N(2 * a) * u + N(b) * v + N(d)) + (N(discriminant) * v + N(h));
        Steps.Add($"The equation is equivalent to ({first.Simplify()}) · ({second.Simplify()}) = {n}", rule: "product of linear factors");
        Steps.Add($"The factors are divisors of {n}; every pair gives at most one solution", rule: "divisors");
        var points = new List<BigInteger[]>();
        var size = BigInteger.Abs(n);
        for (long i = 1; new BigInteger(i) * i <= size; i++)
        {
            if (!(size % i).IsZero)
            {
                continue;
            }

            foreach (var p in new HashSet<BigInteger> { i, -i, size / i, -size / i })
            {
                var other = n / p;
                BigInteger x, y;
                if (a.IsZero)
                {
                    (x, y) = (Floor(p - e, b), Floor(other - d, b));
                }
                else
                {
                    // first = U - V, second = U + V with U = k(2ax + by + d), V = D y + h
                    y = Floor((other - p) / 2 - h, discriminant);
                    x = Floor((p + other) / 2 / k - b * y - d, 2 * a);
                }
                BigInteger[] point = swapped ? [y, x] : [x, y];
                if (IsSolution(point) && !points.Any(o => o.SequenceEqual(point)))
                {
                    points.Add(point);
                }
            }
        }
        return [.. points.OrderBy(p => p[0]).ThenBy(p => p[1])];
    }

    // ---- residues -----------------------------------------------------------------------------------

    private int? Obstruction()
    {
        var equations = _constraints.Where(c => c.IsEquation).ToList();
        if (equations.Count == 0)
        {
            return null;
        }

        foreach (int m in new[] { 2, 3, 4, 5, 7, 8, 9, 11, 13, 16 })
        {
            if (Math.Pow(m, _n) > 5000)
            {
                break;
            }

            var r = new int[_n];
            bool possible = false;
            do
            {
                possible = equations.All(c => (c.Terms.Aggregate(BigInteger.Zero, (s, t) =>
                {
                    var v = t.C;
                    for (int i = 0; i < _n; i++)
                    {
                        v *= BigInteger.ModPow(r[i], t.E[i], m);
                    }

                    return s + v;
                }) % m).IsZero);
            }
            while (!possible && Next());
            if (!possible)
            {
                return m;
            }

            bool Next()
            {
                for (int i = 0; i < r.Length; i++)
                {
                    if (++r[i] < m)
                    {
                        return true;
                    }

                    r[i] = 0;
                }
                return false;
            }
        }
        return null;
    }
}

/// <summary>Polynomial objectives and conditions in integer unknowns with finitely many allowed points: all of them are compared.</summary>
internal sealed class IntegerSearchOptimizer : IProblemOptimizer
{
    public string Name => Method.Describe();

    public SolutionMethod Method => SolutionMethod.BoundedIntegerSearch;

    public OptimizationOutcome? TryMinimize(Expression objective, IReadOnlyList<Expression> equations, IReadOnlyList<Condition> conditions,
        IReadOnlyList<VariableExpression> unknowns)
    {
        var ring = new MultivariatePolynomialRing(VariableList.Of([.. unknowns]));
        bool linear = LinearForm.Read(ring, objective) is not null;
        if (IntegerSearch.Region(equations, unknowns, conditions, onlyNonlinear: linear) is not { } region)
        {
            return null;
        }

        if (region.Count == 0)
        {
            return new(OptimumKind.Infeasible, [], null);
        }

        var value = objective.Compile(EvaluationContext.Empty, unknowns.Select(x => x.Name).ToArray());
        var values = region.Select(p => value.Invoke([.. p.Select(v => new Rational(v))])).ToList();
        var least = values.Min();
        var best = region.Where((_, i) => values[i] == least);
        return new(OptimumKind.Attained, [.. best.Select(p => new SolutionPoint(VariableList.Of([.. unknowns]), p.Select(v => (Expression)Expression.Constant(new Rational(v)))))],
            Expression.Constant(least))
        { HasAllPoints = true };
    }
}
