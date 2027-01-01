#nullable enable

using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

// a x^2 + b x y + c y^2 + d x + e y + f = 0 that is a parabola (b^2 = 4ac) or a pair of lines: families with polynomials in k
internal sealed partial class IntegerSearch
{
    /// <summary>$(c_0 + c_1 k + c_2 k^2)/2$: values such as $k(k+1)/2$ are integers, their coefficients are not.</summary>
    private readonly record struct Parabola(BigInteger C0, BigInteger C1, BigInteger C2)
    {
        public BigInteger At(BigInteger k) => TwiceAt(k) / 2;

        public BigInteger TwiceAt(BigInteger k) => C0 + k * (C1 + k * C2);

        public static Parabola Line(BigInteger start, BigInteger step) => new(2 * start, 2 * step, 0);

        // k = from + step * t
        public Parabola From(BigInteger from, BigInteger step) => new(TwiceAt(from), step * (C1 + 2 * C2 * from), C2 * step * step);

        public Parabola Plus(Parabola o, BigInteger factor) => new(C0 + factor * o.C0, C1 + factor * o.C1, C2 + factor * o.C2);
    }

    private (ImmutableArray<SolutionPoint> Points, SolutionMethod Method)? Curves()
    {
        if (Quadratic() is not { } form || _others.Count > 0 || _constraints.Any(l => !l.IsEquation && l.Terms.Any(m => m.E.Sum() != 1)))
        {
            return null;
        }

        bool swapped = form.A.IsZero && !form.C.IsZero;
        var (a, b, c, d, e, f) = swapped ? (form.C, form.B, form.A, form.E, form.D, form.F) : (form.A, form.B, form.C, form.D, form.E, form.F);
        if (a.IsZero && b.IsZero)
        {
            return null;
        }

        if (a.Sign < 0)
        {
            (a, b, c, d, e, f) = (-a, -b, -c, -d, -e, -f);
        }

        var discriminant = b * b - 4 * a * c;
        if (discriminant.Sign < 0)
        {
            return null;
        }

        var root = Root(discriminant, 2);
        if (root * root != discriminant)
        {
            return null;
        }

        var families = new List<(Parabola X, Parabola Y)>();
        var method = SolutionMethod.PairOfLines;
        // the line p x + q y = r
        bool Line(BigInteger p, BigInteger q, BigInteger r)
        {
            var (g, u, v) = Euclid.ExtendedGcd(p, q);
            if (g.Sign < 0)
            {
                (g, u, v) = (-g, -u, -v);
            }

            if (!(r % g).IsZero)
            {
                return false;
            }

            var (stepX, stepY) = (q / g, -p / g);
            if (stepX.Sign < 0 || stepX.IsZero && stepY.Sign < 0)
            {
                (stepX, stepY) = (-stepX, -stepY);
            }

            var (x, y) = (u * (r / g), v * (r / g));
            var shift = stepX.IsZero ? Floor(y, stepY) : Floor(x, stepX);      // the smallest start that is not negative
            families.Add((Parabola.Line(x - shift * stepX, stepX), Parabola.Line(y - shift * stepY, stepY)));
            return true;
        }
        var (first, second) = swapped ? (_unknowns[1], _unknowns[0]) : (_unknowns[0], _unknowns[1]);
        string Text(BigInteger p, BigInteger q, BigInteger r)
            => $"{(Expression.Constant(new Rational(p)) * first + Expression.Constant(new Rational(q)) * second).Simplify()} = {r}";
        void Lines(params (BigInteger P, BigInteger Q, BigInteger R)[] lines)
        {
            foreach (var (p, q, r) in lines.Distinct())
            {
                Steps.Add(Line(p, q, r) ? Text(p, q, r) : $"{Text(p, q, r)} has no integer solution: the greatest common divisor of the coefficients does not divide {r}", rule: "line");
            }
        }

        if (a.IsZero)
        {
            if (!(d * e - b * f).IsZero)
            {
                return null;                          // (b x + e)(b y + d) = 0
            }

            Lines((b, 0, -e), (0, b, -d));
        }
        else if (!discriminant.IsZero)
        {
            // k(2ax + by + d) = ±(Dy + h)
            var h = b * d - 2 * a * e;
            if (!(discriminant * (d * d - 4 * a * f) - h * h).IsZero)
            {
                return null;
            }

            Lines((2 * a * root, root * b - discriminant, h - root * d), (2 * a * root, root * b + discriminant, -h - root * d));
        }
        else
        {
            // u = 2ax + by: u^2 + 2du + 4af = -M y
            var m = 4 * a * e - 2 * b * d;
            if (m.IsZero)
            {
                var square = d * d - 4 * a * f;
                var w = square.Sign < 0 ? -1 : Root(square, 2);
                if (square.Sign < 0 || w * w != square)
                {
                    Steps.Add($"With u = {(Expression.Constant(new Rational(2 * a)) * first + Expression.Constant(new Rational(b)) * second).Simplify()} the equation is (u + {d})² = {square}, which is not a square", rule: "parallel lines");
                    return ([], method);
                }
                Lines((2 * a, b, w - d), (2 * a, b, -w - d));
            }
            else
            {
                method = SolutionMethod.Parabola;
                if (!Parabolas(a, b, d, f, m, families))
                {
                    return null;
                }

                Steps.Add($"With u = {(Expression.Constant(new Rational(2 * a)) * first + Expression.Constant(new Rational(b)) * second).Simplify()} the equation is {second} = -(u² + {2 * d} u + {4 * a * f})/{m}; " +
                    $"the remainders of u modulo {BigInteger.Abs(2 * a * m)} decide whether both unknowns are integers: {families.Count} families", rule: "parabola");
            }
        }

        var points = new List<BigInteger[]>();
        var result = new List<SolutionPoint>();
        foreach (var (x, y) in families)
        {
            if (!Restrict(swapped ? y : x, swapped ? x : y, points, result))
            {
                return null;
            }
        }

        return ([.. Points(points), .. result], method);
    }

    // y = -(u^2 + 2du + 4af)/m and x = (u - by)/2a are integers for certain remainders of u
    private static bool Parabolas(BigInteger a, BigInteger b, BigInteger d, BigInteger f, BigInteger m, List<(Parabola, Parabola)> families)
    {
        var modulus = BigInteger.Abs(2 * a * m);
        if (modulus > MaxCases)
        {
            return false;
        }

        int size = (int)modulus;
        var whole = new bool[size];
        for (int u = 0; u < size; u++)
        {
            var top = u * (u + 2 * d) + 4 * a * f;
            whole[u] = (top % m).IsZero && ((u + b * (top / m)) % (2 * a)).IsZero;
        }
        if (!whole.Contains(true))
        {
            return true;
        }

        int step = Enumerable.Range(1, size).First(s => size % s == 0 && Enumerable.Range(0, size).All(i => whole[i] == whole[i % s]));
        if (whole.Take(step).Count(w => w) > MaxFamilies)
        {
            return false;
        }

        for (int r = 0; r < step; r++)
        {
            if (!whole[r])
            {
                continue;
            }

            BigInteger from = 2 * r <= step ? r : r - step;
            // three values determine the polynomials of degree 2
            families.Add((Through(k => X(from + step * k)), Through(k => Y(from + step * k))));
        }
        return true;

        BigInteger Y(BigInteger u) => -(u * (u + 2 * d) + 4 * a * f) / m;
        BigInteger X(BigInteger u) => (u - b * Y(u)) / (2 * a);
    }

    private static Parabola Through(Func<BigInteger, BigInteger> value)
    {
        var (before, at, after) = (value(-1), value(0), value(1));
        return new(2 * at, after - before, after + before - 2 * at);
    }

    // the values of k that the conditions allow: finitely many intervals, because every condition is an inequality of degree 2 in k
    private bool Restrict(Parabola x, Parabola y, List<BigInteger[]> points, List<SolutionPoint> families)
    {
        var limits = _constraints.Where(l => !l.IsEquation).Select(l => (l.Min, l.Max, Form: l.Terms.Aggregate(new Parabola(0, 0, 0), (s, t) => s.Plus(t.E[0] == 1 ? x : y, t.C)))).ToList();
        var cuts = new SortedSet<BigInteger>();
        foreach (var (min, max, form) in limits)
        {
            foreach (var bound in new[] { min, max })
            {
                if (!IsInfinite(bound))
                {
                    foreach (var r in Roots(form with { C0 = form.C0 - 2 * bound }))
                    {
                        for (int i = -1; i <= 2; i++)
                        {
                            cuts.Add(r + i);
                        }
                    }
                }
            }
        }

        bool Allowed(BigInteger k) => limits.All(l => l.Form.At(k) is var v && (IsInfinite(l.Min) || v >= l.Min) && (IsInfinite(l.Max) || v <= l.Max));
        if (cuts.Count == 0)
        {
            if (Allowed(0))
            {
                families.Add(Family(x, y, Domain.Integers));
            }

            return true;
        }
        // between two neighbouring cuts nothing changes
        var list = cuts.ToList();
        var parts = new List<(BigInteger? From, BigInteger? To)> { (null, list[0] - 1) };
        for (int i = 0; i < list.Count; i++)
        {
            parts.Add((list[i], list[i]));
            if (i + 1 < list.Count && list[i + 1] - list[i] > 1)
            {
                parts.Add((list[i] + 1, list[i + 1] - 1));
            }
        }
        parts.Add((list[^1] + 1, null));
        var allowed = new List<(BigInteger? From, BigInteger? To)>();
        bool joined = false;
        foreach (var part in parts)
        {
            bool ok = Allowed(part.From ?? part.To!.Value);
            if (ok && joined)
            {
                allowed[^1] = (allowed[^1].From, part.To);
            }
            else if (ok)
            {
                allowed.Add(part);
            }

            joined = ok;
        }
        foreach (var (from, to) in allowed)
        {
            if (from is null && to is null)
            {
                families.Add(Family(x, y, Domain.Integers));
            }
            else if (to is null)
            {
                families.Add(Family(x.From(from!.Value, 1), y.From(from.Value, 1), Domain.Naturals));
            }
            else if (from is null)
            {
                families.Add(Family(x.From(to.Value, -1), y.From(to.Value, -1), Domain.Naturals));
            }
            else
            {
                if (to.Value - from.Value + points.Count > MaxSteps)
                {
                    return false;
                }

                for (var k = from.Value; k <= to.Value; k++)
                {
                    BigInteger[] p = [x.At(k), y.At(k)];
                    if (!points.Any(o => o.SequenceEqual(p)))
                    {
                        points.Add(p);
                    }
                }
            }
        }
        return true;
    }

    // the real zeros, rounded down with an error below 1
    private static IEnumerable<BigInteger> Roots(Parabola p)
    {
        if (p.C2.IsZero)
        {
            return p.C1.IsZero ? [] : [Floor(-p.C0, p.C1)];
        }

        var discriminant = p.C1 * p.C1 - 4 * p.C2 * p.C0;
        if (discriminant.Sign < 0)
        {
            return [];
        }

        var w = Root(discriminant, 2);
        return [Floor(-p.C1 - w, 2 * p.C2), Floor(-p.C1 + w, 2 * p.C2)];
    }

    private SolutionPoint Family(Parabola x, Parabola y, Domain domain)
    {
        var used = _unknowns.Select(v => v.Name).ToHashSet();
        var k = new SymbolScope().Variable(new[] { "k", "t", "s" }.First(name => !used.Contains(name)), domain);
        Expression Show(Parabola p)
        {
            Expression N(BigInteger v) => Expression.Constant(new Rational(v, 2));
            return (N(p.C2) * Expression.Pow(k, 2) + N(p.C1) * k + N(p.C0)).Simplify();
        }
        return new SolutionPoint(_unknowns, [Show(x), Show(y)])
        {
            Parameters = [k],
            Member = index => Points([[x.At(index), y.At(index)]])[0],
        };
    }
}
