#nullable enable

using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

// a x^2 + b x y + c y^2 + d x + e y + f = 0 with a positive b^2 - 4ac that is not a square: the solutions are finitely many families
internal sealed partial class IntegerSearch
{
    private const int MaxSteps = 10_000, MaxFamilies = 200;

    /// <summary>
    /// The curve has the centre $(p_0, q_0)/t$. With $x' = tx - p_0$, $y' = ty - q_0$ the linear terms vanish, and
    /// $X = s(ax' + \frac b2 y')$ with $s = 1$ for even and $s = 2$ for odd $b$ gives $X^2 - Dy'^2 = N$. Multiplication of $X + y'\sqrt D$ by the powers
    /// of the least solution of $p^2 - Dq^2 = 1$ gives new solutions, and every family has a member with small $y'$. Which members
    /// lead to integers $x, y$ repeats with the remainders modulo $t$.
    /// </summary>
    private ImmutableArray<SolutionPoint>? Pell()
    {
        if (Quadratic() is not { } form)
        {
            return null;
        }

        var (a, b, c, dx, dy, f) = form.A.Sign >= 0 ? (form.A, form.B, form.C, form.D, form.E, form.F) : (-form.A, -form.B, -form.C, -form.D, -form.E, -form.F);
        var discriminant = b * b - 4 * a * c;
        if (discriminant.Sign <= 0)
        {
            return null;
        }

        BigInteger s = b.IsEven ? 1 : 2, d = s * s * discriminant / 4, root = Root(d, 2);
        if (root * root == d)
        {
            return null;
        }

        BigInteger p0 = 2 * c * dx - b * dy, q0 = 2 * a * dy - b * dx;
        var common = BigInteger.GreatestCommonDivisor(discriminant, BigInteger.GreatestCommonDivisor(p0, q0));
        BigInteger t = discriminant / common;
        (p0, q0) = (p0 / common, q0 / common);
        BigInteger[] centre = [p0, q0];
        var n = -s * s * a * (a * p0 * p0 + b * p0 * q0 + c * q0 * q0 + t * (dx * p0 + dy * q0) + f * t * t);

        // the conditions for x', y'
        if (_others.Count > 0 || _constraints.Any(l => !l.IsEquation && l.Terms.Any(m => m.E.Sum() != 1)))
        {
            return null;
        }

        var limits = _constraints.Where(l => !l.IsEquation).Select(l => new Constraint(l.Terms,
            IsInfinite(l.Min) ? l.Min : l.Min * t - Value(l, centre), IsInfinite(l.Max) ? l.Max : l.Max * t - Value(l, centre))).ToList();

        if (n.IsZero)
        {
            Steps.Add($"√{d} is irrational, so only the centre of the curve is possible", rule: "Pell equation");
            BigInteger[] zero = [0, 0];
            return Points(IsWhole(zero) && limits.All(l => Allows(l, zero)) ? [Original(zero)] : []);
        }
        if (Unit(d, root) is not var (p, q))
        {
            return null;
        }
        // the unit is (p + q sqrt D)/s: for odd b halves are allowed, and p + q sqrt D can be the cube of such a unit
        (p, q) = (s * p, s * q);
        if (!s.IsOne)
        {
            for (var h = Root(p, 3); h <= Root(p, 3) + 1; h++)          // (h^3 - 3h)/2 = p/2
            {
                if (h * h * h - 3 * h == p && Root(BigInteger.Max(0, h * h - 4) / d, 2) is var g && h * h - d * g * g == 4)
                {
                    (p, q) = (h, g);
                }
            }
        }

        Expression N(BigInteger v) => Expression.Constant(new Rational(v));
        var (shiftedX, shiftedY) = ((N(t) * _unknowns[0] - N(p0)).Simplify(), (N(t) * _unknowns[1] - N(q0)).Simplify());
        Steps.Add($"X² - {d} Y² = {n} with X = {(N(s * a) * shiftedX + N(s * b / 2) * shiftedY).Simplify()}, Y = {shiftedY}; least solution of p² - {d} q² = 1: p = {new Rational(p, s)}, q = {new Rational(q, s)}",
            rule: "Pell equation");

        // one member (X, Y) of every family, up to the sign
        var members = new List<(BigInteger X, BigInteger Y)>();
        var bound = n.IsOne ? 0 : Root(BigInteger.Abs(n) * (p - s * n.Sign) / (2 * d * s), 2);
        if (bound > MaxCases)
        {
            return null;
        }

        for (BigInteger y = 0; y <= bound; y++)
        {
            var square = n + d * y * y;
            if (square.Sign < 0)
            {
                continue;
            }

            var x = Root(square, 2);
            if (x * x != square)
            {
                continue;
            }

            foreach (var m in new[] { (X: x, Y: y), (X: x, Y: -y) })
            {
                if (((m.X - s * b / 2 * m.Y) % (s * a)).IsZero
                    && !members.Any(o => (s * (o.X * m.X - d * o.Y * m.Y) % n).IsZero && (s * (o.X * m.Y - m.X * o.Y) % n).IsZero))
                {
                    members.Add(m);
                }
            }
        }
        Steps.Add($"Every family has a member with |Y| ≤ {bound}: " + (members.Count == 0 ? "there is none, so there is no integer solution"
            : string.Join(", ", members.Select(m => $"({m.X}, {m.Y})"))), rule: "Pell equation");

        // the powers of p + q sqrt D repeat modulo t
        int period = 1;
        if (!t.IsOne)
        {
            BigInteger[] one = [1, 0], other = [0, 1], u = Next(one, p, q), v = Next(other, p, q);
            while (!(Same(u, one) && Same(v, other)))
            {
                if (++period > MaxSteps)
                {
                    return null;
                }

                (u, v) = (Reduce(Next(u, p, q)), Reduce(Next(v, p, q)));
            }
        }

        var single = new List<BigInteger[]>();
        var families = new List<SolutionPoint>();
        foreach (var (x, y) in members)
        {
            foreach (int sign in new[] { 1, -1 })
            {
                BigInteger[] start = [sign * (x - s * b / 2 * y) / (s * a), sign * y];
                var whole = new bool[period];
                var current = start;
                for (int i = 0; i < period; i++)
                {
                    whole[i] = IsWhole(current);
                    if (period > 1)
                    {
                        current = Reduce(Next(current, p, q));
                    }
                }
                if (!whole.Contains(true))
                {
                    continue;
                }

                int step = Enumerable.Range(1, period).First(m => period % m == 0 && Enumerable.Range(0, period).All(i => whole[i] == whole[i % m]));
                if (whole.Take(step).Count(w => w) > MaxFamilies)
                {
                    return null;
                }

                var (stepP, stepQ) = Power(step);
                for (int i = 0; i < step; i++)
                {
                    if (!whole[i])
                    {
                        continue;
                    }
                    // the member with the smaller numbers: i steps forwards or step - i backwards
                    int index = 2 * i <= step ? i : i - step;
                    var (up, uq) = Power(Math.Abs(index));
                    Split(Next(start, up, index < 0 ? -uq : uq), stepP, stepQ);
                    if (families.Count > MaxFamilies)
                    {
                        return null;
                    }
                }
            }
        }

        Steps.Add(families.Count > 0 ? $"{families.Count} families; At(k) gives the single solutions" : $"{single.Count} solutions are left by the divisibility by {t} and the conditions", rule: "Pell equation");
        return [.. Points(single.Select(Original)), .. families];

        BigInteger[] Next(BigInteger[] v, BigInteger up, BigInteger uq)
        {
            // whole numbers, also modulo t: up and uq b have the same parity for s = 2
            var half = s * b / 2 * uq;
            return [(up - half) / s * v[0] - uq * c * v[1], uq * a * v[0] + (up + half) / s * v[1]];
        }

        BigInteger[] Reduce(BigInteger[] v) => [v[0] % t, v[1] % t];

        bool Same(BigInteger[] v, BigInteger[] w) => ((v[0] - w[0]) % t).IsZero && ((v[1] - w[1]) % t).IsZero;

        bool IsWhole(BigInteger[] v) => ((v[0] + p0) % t).IsZero && ((v[1] + q0) % t).IsZero;

        BigInteger[] Original(BigInteger[] v) => [(v[0] + p0) / t, (v[1] + q0) / t];

        (BigInteger P, BigInteger Q) Power(int exponent)
        {
            BigInteger rp = s, rq = 0;
            for (int i = 0; i < exponent; i++)
            {
                (rp, rq) = ((rp * p + d * rq * q) / s, (rp * q + rq * p) / s);
            }

            return (rp, rq);
        }

        // the part of one family that the conditions allow: both ends are decided, single solutions lie between them
        void Split(BigInteger[] start, BigInteger up, BigInteger uq)
        {
            if (limits.Count == 0) { families.Add(Family(start, up, uq, Domain.Integers)); return; }
            var (after, upper) = Walk(start, up, uq);
            var (before, lower) = Walk(start, up, -uq);
            List<BigInteger[]> all = [.. before.AsEnumerable().Reverse(), start, .. after];
            bool[] allowed = [.. all.Select(v => limits.All(l => Allows(l, v)))];
            if (upper && lower && allowed.All(v => v)) { families.Add(Family(start, up, uq, Domain.Integers)); return; }
            int from = 0, to = all.Count - 1;
            if (upper)
            {
                while (allowed[to - 1])
                {
                    to--;
                }

                families.Add(Family(all[to--], up, uq, Domain.Naturals));
            }
            if (lower)
            {
                while (allowed[from + 1])
                {
                    from++;
                }

                families.Add(Family(all[from++], up, -uq, Domain.Naturals));
            }
            for (int i = from; i <= to; i++)
            {
                if (allowed[i])
                {
                    single.Add(all[i]);
                }
            }
        }

        // Every linear form in x', y' satisfies g(k+1) = 2p g(k) - g(k-1): once its absolute value grows, it grows for ever with the same sign.
        (List<BigInteger[]> Members, bool IsAllowed) Walk(BigInteger[] start, BigInteger up, BigInteger uq)
        {
            var passed = new List<BigInteger[]>();
            var last = start;
            while (passed.Count < MaxSteps)
            {
                var next = Next(last, up, uq);
                passed.Add(next);
                var ends = limits.Select(l => End(l, Value(l, last), Value(l, next))).ToList();
                if (ends.Contains(false))
                {
                    return (passed, false);
                }

                if (ends.All(e => e == true))
                {
                    return (passed, true);
                }

                last = next;
            }
            throw new InvalidOperationException("No end of the family was found.");      // the caller tries the next method
        }

        static bool? End(Constraint l, BigInteger before, BigInteger now)
        {
            if (BigInteger.Abs(now) <= BigInteger.Abs(before))
            {
                return null;
            }

            var (near, far) = now.Sign > 0 ? (l.Min, l.Max) : (-l.Max, -l.Min);
            now = BigInteger.Abs(now);
            return now > far ? false : IsInfinite(far) && now >= near ? true : null;
        }

        SolutionPoint Family(BigInteger[] start, BigInteger up, BigInteger uq, Domain domain)
        {
            var scope = new SymbolScope();
            var used = _unknowns.Select(x => x.Name).ToHashSet();
            var k = scope.Variable(new[] { "k", "t", "s" }.First(name => !used.Contains(name)), domain);
            var r = Expression.Sqrt(N(d));
            var first = s * a * start[0] + s * b / 2 * start[1];
            var plus = (N(first) + N(start[1]) * r) * Expression.Pow((N(up) + N(uq) * r) / N(s), k);
            var minus = (N(first) - N(start[1]) * r) * Expression.Pow((N(up) - N(uq) * r) / N(s), k);
            Expression bigX = (plus + minus) / N(2), bigY = (plus - minus) / (N(2) * r);
            var x = ((bigX - N(s * b / 2) * bigY) / N(s * a) + N(p0)) / N(t);
            return new SolutionPoint(_unknowns, [x.Simplify(), ((bigY + N(q0)) / N(t)).Simplify()])
            {
                Parameters = [k],
                Member = index =>
                {
                    var point = start;
                    for (int i = Math.Abs(index); i > 0; i--)
                    {
                        point = Next(point, up, index < 0 ? -uq : uq);
                    }

                    return Points([Original(point)])[0];
                },
            };
        }
    }

    private static BigInteger Value(Constraint l, BigInteger[] point)
        => l.Terms.Aggregate(BigInteger.Zero, (s, t) => s + t.C * (t.E[0] == 1 ? point[0] : point[1]));

    private static bool Allows(Constraint l, BigInteger[] point) => Value(l, point) is var v && (IsInfinite(l.Min) || v >= l.Min) && (IsInfinite(l.Max) || v <= l.Max);

    // the least solution of p^2 - D q^2 = 1 from the continued fraction of the square root
    private static (BigInteger P, BigInteger Q)? Unit(BigInteger d, BigInteger root)
    {
        BigInteger m = 0, e = 1, t = root, p0 = 1, p = root, q0 = 0, q = 1;
        for (int i = 0; i < MaxSteps; i++)
        {
            if (p * p - d * q * q == 1)
            {
                return (p, q);
            }

            m = e * t - m;
            e = (d - m * m) / e;
            t = (root + m) / e;
            (p0, p, q0, q) = (p, t * p + p0, q, t * q + q0);
        }
        return null;
    }
}
