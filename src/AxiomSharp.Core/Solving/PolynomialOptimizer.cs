#nullable enable

using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

using Poly = MultivariatePolynomial<Rational>;

/// <summary>
/// Global optima of polynomials and quotients in several real unknowns under polynomial equations and inequalities. Every point that
/// can be a minimum is computed: for the active conditions $g_1, \dots, g_s$ the gradients of $f, g_1, \dots, g_s$ are linearly dependent.
/// Then it is proven that a minimum exists: the allowed points where $f$ is at most the least value found form a bounded closed set.
/// Without such a proof the method does not apply.
/// </summary>
internal sealed class PolynomialOptimizer : IProblemOptimizer
{
    private const int MaxUnknowns = 4, MaxSystems = 100, MaxDegree = 8;

    public string Name => Method.Describe();

    public SolutionMethod Method => SolutionMethod.CriticalPointsAndBoundary;

    // g <= 0
    private sealed record Limit(Poly G, bool Strict);

    public OptimizationOutcome? TryMinimize(Expression objective, IReadOnlyList<Expression> equations, IReadOnlyList<Condition> conditions,
        IReadOnlyList<VariableExpression> unknowns)
    {
        if (unknowns.Count is < 2 or > MaxUnknowns || unknowns.Any(x => Assumptions.DomainOf(x).IsInteger))
        {
            return null;
        }

        var given = unknowns;
        // a/b is written as a w with the new unknown w and the equation w b = 1
        var inverses = new List<(Expression Denominator, VariableExpression W)>();
        var polynomial = WithoutQuotients(objective, unknowns, inverses);
        if (inverses.Count > 0)
        {
            unknowns = [.. unknowns, .. inverses.Select(q => q.W)];
        }

        int n = unknowns.Count;
        if (n > MaxUnknowns + 1)
        {
            return null;
        }

        var ring = new MultivariatePolynomialRing(VariableList.Of([.. unknowns]));
        var f = Read(ring, polynomial);
        if (f is null || f.IsConstant)
        {
            return null;
        }

        var equal = new List<Poly>();
        foreach (var e in equations.Concat(inverses.Select(q => q.W * q.Denominator - 1)))
        {
            if (Read(ring, e) is not { } p)
            {
                return null;
            }

            if (!p.IsZero)
            {
                equal.Add(p);
            }
        }
        var limits = new List<Limit>();
        var holes = new List<Condition>();
        foreach (var c in conditions.Concat(given.Where(x => !x.Domain.Range.IsAll).Select(x => x.Domain.ToCondition(x))))
        {
            if (!Add(ring, c, limits, holes))
            {
                return null;
            }
        }

        foreach (var (denominator, w) in inverses)
        {
            var sign = Signs(limits.Select(l => l.G), n);
            if (Read(ring, denominator) is { } d && d.Terms.All(t => SignOf(t.Monomial, t.Coefficient, sign) > 0))
            {
                limits.Add(new(-ring.Variable(w.Name), false));
            }
        }
        limits = [.. limits.Where(l => !l.G.IsConstant).GroupBy(l => l.G).Select(g => new Limit(g.Key, g.Any(l => l.Strict)))];
        if (equal.Concat(limits.Select(l => l.G)).Append(f).All(p => p.TotalDegree <= 1))
        {
            return null;      // linear: simplex method
        }

        if (Ray(f, equal, limits, holes, n) is { } ray)
        {
            Steps.Add($"On the ray ({string.Join(", ", unknowns)}) = t·({string.Join(", ", ray)}) the conditions hold for large t, and the objective tends to -∞", rule: "unbounded");
            return new(OptimumKind.Unbounded, [], null);
        }

        // candidates for every set of active inequalities
        if (equal.Count > n)
        {
            return null;
        }

        var sets = Subsets(limits.Count, n - equal.Count).ToList();
        if (sets.Count > MaxSystems)
        {
            return null;
        }

        var bounds = limits.Select(l => l.G).Concat(equal).Concat(equal.Select(e => -e)).Select(p => (p, -ConstantSign(p))).ToList();
        if (!IsBounded([.. bounds, (f, -1)], n))
        {
            return null;                    // not even the most favourable value would give a proof
        }

        var candidates = new List<(SolutionPoint Point, Expression Value)>();
        var flat = new List<Expression>();                                       // values on curves and surfaces where f is constant
        var later = new List<(int[] Set, Expression Value)>();
        foreach (var set in sets)
        {
            if (ConstantOn([.. set.Select(i => limits[i].G)], f, n) is { } level)
            {
                later.Add((set, Expression.Constant(level)));
            }
            else if (!Candidates(set))
            {
                return null;
            }
        }
        // a part of the boundary with a constant larger value needs no look at its points
        foreach (var (set, level) in later)
        {
            if ((candidates.Count == 0 || RealOrder.Compare(level, Least()) <= 0) && !Candidates(set))
            {
                return null;
            }
        }

        if (candidates.Count == 0)
        {
            if (!IsBounded([.. bounds, (f, 0)], n))
            {
                return null;
            }

            Steps.Add("The allowed points with f ≤ C are bounded for every C, but no point can be a minimum, so no point satisfies the equations and conditions", rule: "critical points");
            return new(OptimumKind.Infeasible, [], null);
        }
        var best = Least();
        // f - f(0) <= best - f(0)
        var start = Expression.Constant(f.Terms.Where(t => t.Monomial.IsOne).Select(t => t.Coefficient).FirstOrDefault(Rational.Zero));
        if (!IsBounded([.. bounds, (f, RealOrder.Compare(best, start))], n))
        {
            return null;
        }

        Steps.Add($"The allowed points with f ≤ {best} are bounded, so a minimum exists (with ≤ instead of <) and is one of the candidates", rule: "existence");
        foreach (var (p, v) in candidates)
        {
            Steps.Add($"f = {v} at {Own(p)}", v, "candidate");
        }

        bool all = flat.All(v => RealOrder.Compare(v, best) != 0);
        var points = candidates.Where(v => RealOrder.Compare(v.Value, best) == 0).Select(v => v.Point).ToList();
        var inside = points.Where(p => limits.All(l => !l.Strict || Compare(l.G, p, unknowns) < 0) && holes.All(h => Holds(h, p))).Select(Own).ToImmutableArray();
        if (!inside.IsEmpty)
        {
            return new(OptimumKind.Attained, inside, best) { HasAllPoints = all };
        }
        // if a minimum could also lie on a surface that was left out, "not attained" is not proven
        if (!all || equal.Count > 0 || !points.Any(HasInnerDirection))
        {
            return null;
        }

        Steps.Add($"Only points that a strict condition excludes have the value {best}; allowed points come arbitrarily close", best, "limit");
        return new(OptimumKind.NotAttained, [], best);

        SolutionPoint Own(SolutionPoint p) => inverses.Count == 0 ? p : new(given, p.Values.Take(given.Count));

        Expression Least() => candidates.Select(v => v.Value).Aggregate((a, b) => RealOrder.Compare(b, a) < 0 ? b : a);

        bool Candidates(int[] set)
        {
            var active = equal.Concat(set.Select(i => limits[i].G)).ToList();
            var system = active.Concat(Minors([.. active.Append(f).Select(p => Gradient(p, unknowns, ring))], n)).Where(p => !p.IsZero).ToList();
            if (system.Any(p => p.IsConstant))
            {
                return true;                      // no such point
            }

            if (system.Count == 0)
            {
                return false;
            }

            SystemDispatch.Outcome outcome;
            using (Steps.Suppress())
            {
                outcome = SystemDispatch.Solve([.. system.Select(p => PolynomialOptimizer.Own(p.ToExpression(), unknowns))], unknowns, []);
            }

            if (outcome.Status != SolutionStatus.Complete || outcome.Points.Any(p => !p.IsExact))
            {
                return false;
            }

            foreach (var p in outcome.Points)
            {
                if (p.Values.Any(v => v.GetVariables().Count > 0))
                {
                    // f is constant on an unbounded curve or surface: it leaves the bounded region at a point with one more active condition
                    if (active.Count >= n || p.Values.Any(v => ring.TryFromExpression(v) is null))
                    {
                        return false;
                    }

                    if (ring.TryFromExpression(p.Substitute(polynomial)) is not { IsConstant: true } level)
                    {
                        return false;
                    }

                    flat.Add(level.ToExpression());
                }
                else if (Allowed(p, equal, limits, unknowns) && !candidates.Any(o => Same(o.Point, p)))
                {
                    candidates.Add((p, p.Substitute(polynomial)));
                }
            }

            return true;
        }

        // a direction d with grad g · d < 0 for all active g leads into the interior
        bool HasInnerDirection(SolutionPoint p)
        {
            var active = limits.Where(l => Compare(l.G, p, unknowns) == 0).Select(l => Gradient(l.G, unknowns, ring)).ToList();
            var d = Enumerable.Range(0, n).Select(i => active.Aggregate(ring.Zero, (s, g) => s - g[i])).ToArray();
            return active.All(g => Compare(Enumerable.Range(0, n).Aggregate(ring.Zero, (s, i) => s + g[i] * d[i]), p, unknowns) < 0);
        }
    }

    private static Expression WithoutQuotients(Expression e, IReadOnlyList<VariableExpression> unknowns, List<(Expression Denominator, VariableExpression W)> inverses)
    {
        Expression Go(Expression x) => WithoutQuotients(x, unknowns, inverses);
        Expression Inverse(Expression b)
        {
            int i = inverses.FindIndex(q => q.Denominator.Equals(b));
            if (i < 0)
            {
                i = inverses.Count;
                inverses.Add((b, new SymbolScope().Variable($"opt_w{i}", Domain.Reals)));
            }
            return inverses[i].W;
        }
        return e switch
        {
            DivideExpression { Right: not ConstantExpression } d => Go(d.Left) * Inverse(d.Right),
            DivideExpression d => Go(d.Left) / d.Right,
            PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true, IsNegative: true } k } } p => Expression.Pow(Inverse(p.Base), Expression.Constant(-k)),
            PowerExpression { Exponent: ConstantExpression { Value.IsInteger: true } } p => Expression.Pow(Go(p.Base), p.Exponent),
            AddExpression a => Go(a.Left) + Go(a.Right),
            SubtractExpression s => Go(s.Left) - Go(s.Right),
            MultiplyExpression m => Go(m.Left) * Go(m.Right),
            NegateExpression m => -Go(m.Operand),
            _ => e,
        };
    }

    // the value of f where the active conditions of the form a x + b = 0 hold, if it is constant there
    private static Rational? ConstantOn(Poly[] active, Poly f, int n)
    {
        bool any = false;
        foreach (var g in active)
        {
            var parts = g.Terms.Where(t => !t.Monomial.IsOne).ToList();
            if (parts is not [var (m, a)] || m.TotalDegree != 1)
            {
                continue;
            }

            int i = Enumerable.Range(0, n).First(k => m[k] == 1);
            f = f.Substitute(f.Ring.Variables[i], -Constant(g) / a);
            any = true;
        }
        return any && f.IsConstant ? Constant(f) : null;
    }

    private static Rational Constant(Poly p) => p.Terms.Where(t => t.Monomial.IsOne).Select(t => t.Coefficient).FirstOrDefault(Rational.Zero);

    private static int ConstantSign(Poly p) => Constant(p) is var c && c.IsZero ? 0 : c > 0 ? 1 : -1;

    // ---- reading ----------------------------------------------------------------------------------------

    private static Poly? Read(MultivariatePolynomialRing ring, Expression e)
        => ring.TryFromExpression(e) is { } p && p.TotalDegree <= MaxDegree ? p : null;

    private static bool Add(MultivariatePolynomialRing ring, Condition c, List<Limit> limits, List<Condition> holes)
    {
        switch (c)
        {
            case Condition.Constant { Value: true }: return true;
            case Condition.Conjunction both: return Add(ring, both.Left, limits, holes) && Add(ring, both.Right, limits, holes);
            case Condition.Relation { Kind: RelationKind.NotEqual }: holes.Add(c); return true;
            case Condition.Relation { Kind: not RelationKind.Equal } r when Read(ring, r.Left - r.Right) is { } g:
                bool less = r.Kind is RelationKind.Less or RelationKind.LessOrEqual;
                limits.Add(new(less ? g : -g, r.Kind is RelationKind.Less or RelationKind.Greater));
                var v = g.IsZero ? Rational.Zero : g.LeadingCoefficient;
                return !g.IsConstant || (v.IsZero ? !limits[^1].Strict : v > 0 != less);      // a false condition: left to the other methods
            default: return false;
        }
    }

    private static Expression Own(Expression e, IReadOnlyList<VariableExpression> unknowns)
    {
        foreach (var x in unknowns)
        {
            e = e.Substitute(x.Name, x);
        }

        return e;
    }

    // ---- existence of a minimum -----------------------------------------------------------------------------

    // 1: x >= 0, -1: x <= 0 follows from a condition a x + b <= 0
    private static int[] Signs(IEnumerable<Poly> limits, int n)
    {
        var sign = new int[n];
        foreach (var p in limits)
        {
            if (p.TotalDegree != 1 || p.Terms.Where(t => !t.Monomial.IsOne).ToList() is not [var (m, a)] || Constant(p) < 0)
            {
                continue;
            }

            sign[Enumerable.Range(0, n).First(k => m[k] == 1)] = a < 0 ? 1 : -1;
        }
        return sign;
    }

    // the sign of a term: 1 if it is never negative, -1 if never positive, 0 if open
    private static int SignOf(Monomial m, Rational c, int[] sign)
    {
        int s = c < 0 ? -1 : 1;
        for (int i = 0; i < sign.Length; i++)
        {
            if (m[i] % 2 == 1)
            {
                s *= sign[i];
            }
        }

        return s;
    }

    /// <summary>
    /// Whether the points with $p - p(0) \le b$ for all $p$ are bounded; only the sign of $b$ is known (0: nothing is known). Signs, finiteness and
    /// products are tracked: if all terms of $p$ except one are bounded below, the last one is bounded above. If it is also bounded away
    /// from 0, so are its factors: $xyz \ge c &gt; 0$ and $xy \le 12$ give $z \ge c/12$.
    /// </summary>
    private static bool IsBounded(List<(Poly P, int Bound)> limits, int n)
    {
        var sign = Signs(limits.SkipLast(1).Select(l => l.P), n);
        var below = new bool[n];        // a lower bound exists
        var above = new bool[n];
        var away = new bool[n];         // |x| >= c > 0
        for (int i = 0; i < n; i++)
        {
            (below[i], above[i]) = (sign[i] > 0, sign[i] < 0);
        }

        var small = new List<Monomial>();        // |m| is bounded
        var large = new List<Monomial>();        // |m| >= c > 0
        bool Finite(int i) => below[i] && above[i];
        bool Bounded(Monomial m) => Enumerable.Range(0, n).All(i => m[i] == 0 || Finite(i)) || small.Any(s => IsProduct(m, s));
        // m = s * (bounded factors) / (factors away from 0)
        bool IsProduct(Monomial m, Monomial s) => Enumerable.Range(0, n).All(i => m[i] == s[i] || (m[i] > s[i] ? Finite(i) : away[i]));
        bool BoundedBelow(Monomial m, Rational c)
        {
            if (SignOf(m, c, sign) > 0 || Bounded(m))
            {
                return true;
            }

            var used = Enumerable.Range(0, n).Where(i => m[i] > 0).ToList();
            return used is [var i1] && m[i1] % 2 == 1 && (c > 0 ? below[i1] : above[i1]);
        }
        bool changed = true;
        while (changed && !Enumerable.Range(0, n).All(Finite))
        {
            changed = false;
            void Set(bool[] side, int i) { if (!side[i]) { side[i] = changed = true; } }
            void Note(List<Monomial> list, Monomial m) { if (!list.Contains(m)) { list.Add(m); changed = true; } }
            foreach (var (p, bound) in limits)
            {
                if (IsCoercive(p, n))
                {
                    for (int i = 0; i < n; i++)
                    {
                        if (p.DegreeIn(i) > 0) { Set(below, i); Set(above, i); }
                    }
                }

                var terms = p.Terms.Where(t => !t.Monomial.IsOne).ToList();
                // sum <= b < 0 and all other terms >= 0: this term is at most b
                if (bound < 0 && terms.Where(t => SignOf(t.Monomial, t.Coefficient, sign) <= 0).ToList() is [var negative])
                {
                    Note(large, negative.Monomial);
                }

                foreach (var (m, c) in terms)
                {
                    if (!terms.All(t => t.Monomial.Equals(m) || BoundedBelow(t.Monomial, t.Coefficient)))
                    {
                        continue;
                    }

                    if (SignOf(m, c, sign) > 0)
                    {
                        Note(small, m);
                    }

                    if (Enumerable.Range(0, n).Where(i => m[i] > 0).ToList() is not [var i])
                    {
                        continue;
                    }

                    if (m[i] % 2 == 0) { if (c > 0) { Set(below, i); Set(above, i); } }
                    else
                    {
                        Set(c > 0 ? above : below, i);
                    }
                }
            }
            foreach (var l in large)
            {
                // l = x^a r with bounded r: |x| >= c > 0
                for (int i = 0; i < n; i++)
                {
                    if (l[i] > 0 && Bounded(Without(l, i)))
                    {
                        Set(away, i);
                    }
                }
                // s = l r with bounded s: r is bounded
                foreach (var s in small.ToList())
                {
                    if (Enumerable.Range(0, n).All(i => s[i] >= l[i]) && !s.Equals(l))
                    {
                        Note(small, new([.. Enumerable.Range(0, n).Select(i => s[i] - l[i])]));
                    }
                }
            }
            // x^a r bounded and r away from 0: x is bounded
            foreach (var s in small)
            {
                for (int i = 0; i < n; i++)
                {
                    if (s[i] > 0 && Enumerable.Range(0, n).All(k => k == i || s[k] == 0 || away[k])) { Set(below, i); Set(above, i); }
                }
            }
        }
        return Enumerable.Range(0, n).All(Finite);

        Monomial Without(Monomial m, int i) => new([.. Enumerable.Range(0, n).Select(k => k == i ? 0 : m[k])]);
    }

    // p tends to infinity in every direction of the unknowns that occur, so the points with p <= C are bounded
    private static bool IsCoercive(Poly p, int n) => HasDominantPowers(p, n) || HasPositiveTop(p, n);

    /// <summary>
    /// The highest pure powers $c_i x_i^{d_i}$ have even $d_i$ and $c_i &gt; 0$ and outweigh every other term $c\,x^m$. With
    /// $w = \sum m_i / d_i$ this holds if $w &lt; 1$, or if $c &gt; 0$ and all $m_i$ are even. The terms with $w = 1$ satisfy
    /// $|x^m| \le \sum \frac{m_i}{d_i} x_i^{d_i}$ (weighted means), so the sum of their $|c|\frac{m_i}{d_i}$ must be below $c_i$ for every $i$.
    /// </summary>
    private static bool HasDominantPowers(Poly p, int n)
    {
        var power = new int[n];
        var rest = new Rational[n];
        foreach (var (m, c) in p.Terms)
        {
            if (Enumerable.Range(0, n).Where(i => m[i] > 0).ToList() is [var i] && m[i] > power[i])
            {
                (power[i], rest[i]) = (m[i], c);
            }
        }

        for (int i = 0; i < n; i++)
        {
            if (p.DegreeIn(i) > 0 && (power[i] == 0 || power[i] % 2 == 1 || rest[i].IsNegative))
            {
                return false;
            }
        }

        foreach (var (m, c) in p.Terms)
        {
            var used = Enumerable.Range(0, n).Where(i => m[i] > 0).ToList();
            if (used.Count < 2 || c > 0 && used.All(i => m[i] % 2 == 0))
            {
                continue;
            }

            var weight = used.Aggregate(Rational.Zero, (s, i) => s + new Rational(m[i], power[i]));
            if (weight > 1)
            {
                return false;
            }

            if (weight == 1)
            {
                foreach (int i in used)
                {
                    rest[i] -= Rational.Abs(c) * new Rational(m[i], power[i]);
                }
            }
        }
        return p.TotalDegree > 0 && Enumerable.Range(0, n).All(i => power[i] == 0 || rest[i] > 0);
    }

    // the terms of highest degree are positive outside the origin of the unknowns that occur
    private static bool HasPositiveTop(Poly p, int n)
    {
        int degree = p.TotalDegree;
        if (degree < 2 || degree % 2 == 1)
        {
            return false;
        }

        var used = Enumerable.Range(0, n).Where(i => p.DegreeIn(i) > 0).ToList();
        var top = p.Terms.Where(t => t.Monomial.TotalDegree == degree).ToList();
        Rational Of(int i, int j) => top.Where(t => i == j ? t.Monomial[i] == degree : t.Monomial[i] == 1 && t.Monomial[j] == 1).Aggregate(Rational.Zero, (s, t) => s + t.Coefficient);
        if (!used.All(i => Of(i, i) > 0))
        {
            return false;
        }

        if (top.All(t => t.Coefficient > 0 && Enumerable.Range(0, n).All(i => t.Monomial[i] % 2 == 0)))
        {
            return true;
        }

        if (degree != 2)
        {
            return false;
        }
        // Gaussian elimination: a symmetric matrix is positive definite exactly if all pivots are positive
        int k = used.Count;
        var a = new Rational[k, k];
        for (int i = 0; i < k; i++)
        {
            for (int j = 0; j < k; j++)
            {
                a[i, j] = i == j ? Of(used[i], used[i]) : Of(used[i], used[j]) / 2;
            }
        }

        for (int s = 0; s < k; s++)
        {
            if (!(a[s, s] > 0))
            {
                return false;
            }

            for (int i = s + 1; i < k; i++)
            {
                var q = a[i, s] / a[s, s];
                for (int j = s; j < k; j++)
                {
                    a[i, j] -= q * a[s, j];
                }
            }
        }
        return true;
    }

    // a direction v in {-1, 0, 1}^n such that t v is allowed for all large t and f(t v) tends to -infinity
    private static int[]? Ray(Poly f, List<Poly> equal, List<Limit> limits, List<Condition> holes, int n)
    {
        if (holes.Count > 0)
        {
            return null;
        }

        int count = (int)Math.Pow(3, n);
        for (int code = 1; code < count; code++)
        {
            int[] v = [.. Enumerable.Range(0, n).Select(i => (code / (int)Math.Pow(3, i) % 3) switch { 2 => -1, var d => d })];
            if (End(f, v) is { Degree: > 0, Sign: < 0 } && equal.All(e => End(e, v).Sign == 0)
                && limits.All(l => End(l.G, v).Sign is var s && (s < 0 || s == 0 && !l.Strict)))
            {
                return v;
            }
        }
        return null;
    }

    // degree and sign of the leading coefficient of p(t v)
    private static (int Degree, int Sign) End(Poly p, int[] v)
    {
        for (int degree = Math.Max(p.TotalDegree, 0); degree >= 0; degree--)
        {
            var sum = Rational.Zero;
            foreach (var (m, c) in p.Terms)
            {
                if (m.TotalDegree != degree)
                {
                    continue;
                }

                int s = 1;
                for (int i = 0; i < v.Length; i++)
                {
                    for (int k = 0; k < m[i]; k++)
                    {
                        s *= v[i];
                    }
                }

                sum += c * s;
            }
            if (!sum.IsZero)
            {
                return (degree, sum > 0 ? 1 : -1);
            }
        }
        return (0, 0);
    }

    // ---- candidates --------------------------------------------------------------------------------------------

    private static IEnumerable<int[]> Subsets(int count, int max)
    {
        var level = new List<int[]> { Array.Empty<int>() };
        for (int size = 0; size <= max && level.Count > 0; size++)
        {
            foreach (var s in level)
            {
                yield return s;
            }

            if (level.Count > MaxSystems)
            {
                yield break;
            }

            level = [.. level.SelectMany(s => Enumerable.Range(s.Length == 0 ? 0 : s[^1] + 1, count - (s.Length == 0 ? 0 : s[^1] + 1)).Select(i => (int[])[.. s, i]))];
        }
    }

    internal static Poly[] Gradient(Poly p, IReadOnlyList<VariableExpression> unknowns, MultivariatePolynomialRing ring)
        => [.. Enumerable.Range(0, unknowns.Count).Select(i => ring.Create(p.Terms.Where(t => t.Monomial[i] > 0).Select(t =>
            (new Monomial([.. Enumerable.Range(0, unknowns.Count).Select(k => t.Monomial[k] - (k == i ? 1 : 0))]), t.Coefficient * t.Monomial[i]))))];

    // all minors with as many columns as there are rows: zero exactly if the rows are linearly dependent
    internal static IEnumerable<Poly> Minors(Poly[][] rows, int n)
    {
        if (rows.Length > n)
        {
            return [];
        }

        return Subsets(n, rows.Length).Where(c => c.Length == rows.Length).Select(c => Determinant(rows, c));
    }

    private static Poly Determinant(Poly[][] rows, int[] columns)
    {
        if (columns.Length == 1)
        {
            return rows[^1][columns[0]];
        }

        var row = rows[rows.Length - columns.Length];
        var sum = row[0].Ring.Zero;
        for (int i = 0; i < columns.Length; i++)
        {
            if (row[columns[i]].IsZero)
            {
                continue;
            }

            var part = row[columns[i]] * Determinant(rows, [.. columns.Where((_, k) => k != i)]);
            sum = i % 2 == 0 ? sum + part : sum - part;
        }
        return sum;
    }

    // ---- exact comparisons at a point -----------------------------------------------------------------------------

    private static readonly Expression Zero = Expression.Constant(Rational.Zero);

    private static int Compare(Poly p, SolutionPoint at, IReadOnlyList<VariableExpression> unknowns) => RealOrder.Compare(at.Substitute(Own(p.ToExpression(), unknowns)), Zero);

    private static bool Allowed(SolutionPoint p, List<Poly> equal, List<Limit> limits, IReadOnlyList<VariableExpression> unknowns)
        => equal.All(e => Compare(e, p, unknowns) == 0) && limits.All(l => Compare(l.G, p, unknowns) <= 0);

    private static bool Holds(Condition hole, SolutionPoint at)
        => hole is Condition.Relation r && RealOrder.Compare(at.Substitute(r.Left), at.Substitute(r.Right)) != 0;

    private static bool Same(SolutionPoint a, SolutionPoint b) => a.Values.Zip(b.Values).All(p => RealOrder.Compare(p.First, p.Second) == 0);
}
