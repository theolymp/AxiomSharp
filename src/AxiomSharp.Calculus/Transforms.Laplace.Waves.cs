using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Calculus;

public static partial class Transforms
{
    public static partial class Laplace
    {
        private const int WaveSegments = 64;

        private static Expression? Forward(Expression f, string t, VariableExpression s, int depth)
            => ForwardRules(f, t, s, depth) ?? (depth > 16 ? null
                : TrigWave(f, t, s) ?? FloorWave(f, t, s) ?? ReducedTrig(f, t, s, depth));

        // powers sin^n, cos^n with n >= 3 as a sum of sines and cosines of multiple angles
        private static Expression? ReducedTrig(Expression f, string t, VariableExpression s, int depth)
        {
            if (!Factors(f, t).Any(x => x is PowerExpression { Left: FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos }, Right: ConstantExpression { Value: var n } }
                                        && n.IsInteger && n > 2 && n <= 12))
            {
                return null;
            }

            var reduced = f.TrigReduce();
            return reduced.Equals(f) ? null : Forward(reduced, t, s, depth + 1);
        }

        // asin(sin at), acos(cos at), atan(tan at) and sign(cos at) are waves in x = at/π: L{h(ct)}(s) = H(s/c)/c
        private static Expression? TrigWave(Expression f, string t, VariableExpression s)
        {
            if (!IsFunction(f, out var outer, out var argument))
            {
                return null;
            }

            var inner = outer switch { "asin" => "sin", "acos" => "cos", "atan" => "tan", "sign" => "cos", _ => null };
            if (inner is null || !IsFunction(argument, out var name, out var u) || name != inner || !TryLinear(u, t, out var a, out var b)
                || !b.IsZero || !IsRational(a, out var av) || av.IsZero)
            {
                return null;
            }

            var x = Expression.Variable(t);
            Expression Floor(Expression e) => Expression.Function("floor", e);
            var half = C(new Rational(1, 2));
            // the distance of x to the nearest even integer, in [0, 1]
            Expression Distance(Expression e) => Expression.Function("abs", e - C(2) * Floor((e + One) / C(2)));
            var wave = outer switch
            {
                "asin" => half - Distance(x - half),
                "acos" => Distance(x),
                "atan" => x - Floor(x + half),
                _ => Expression.Pow(C(-1), Floor(x + half)),
            };
            if (FloorWave(wave, t, s) is not { } transform)
            {
                return null;
            }

            // all four are even or odd in a
            var sign = av.IsNegative && outer is "asin" or "atan" ? -1 : 1;
            var scale = Expression.Pi / C(Rational.Abs(av));
            var result = transform.Substitute(s.Name, scale * s);
            result = outer == "sign" ? scale * result : C(sign) * Expression.Pi * scale * result;
            result = result.Tidy();
            Rule("Periodic wave: L{h(ct)} = H(s/c)/c", f, result, t);
            return result;
        }

        // periodic functions that are polynomials between the jumps of floor(at + b)
        private static Expression? FloorWave(Expression f, string t, VariableExpression s)
        {
            var floors = new List<(Rational A, Rational B, bool Alternating)>();
            if (!Scan(f, false) || floors.Count == 0)
            {
                return null;
            }

            // the period: the least common multiple of 1/|a| (2/|a| under (-1)^floor)
            var period = Rational.Zero;
            foreach (var (a, _, alternating) in floors)
            {
                var own = (alternating ? 2 : 1) / Rational.Abs(a);
                period = period.IsZero ? own
                    : new Rational(period.Numerator / System.Numerics.BigInteger.GreatestCommonDivisor(period.Numerator, own.Numerator) * own.Numerator,
                        System.Numerics.BigInteger.GreatestCommonDivisor(period.Denominator, own.Denominator));
            }

            if (!IsPeriodic(f))
            {
                return null;
            }

            var points = new SortedSet<Rational> { Rational.Zero, period };
            foreach (var (a, b, _) in floors)
            {
                if (period * Rational.Abs(a) > WaveSegments)
                {
                    return null;
                }

                // a t + b = n
                var (low, high) = a.IsPositive ? (b, a * period + b) : (a * period + b, b);
                for (var n = Rational.Floor(low) + 1; n < high; n += 1)
                {
                    points.Add((n - b) / a);
                }
            }

            // exp(-cs) s^{-(k+1)}
            var terms = new SortedDictionary<(Rational C, int K), Rational>();
            var segments = new Stack<(Rational, Rational)>(points.Zip(points.Skip(1)));
            for (int count = 0; segments.Count > 0; count++)
            {
                if (count > 2 * WaveSegments)
                {
                    return null;
                }

                var (lo, hi) = segments.Pop();
                Rational? cut = null;
                var p = Piece(f, lo, hi, ref cut);
                if (cut is { } at)
                {
                    segments.Push((lo, at));
                    segments.Push((at, hi));
                    continue;
                }

                if (p is null)
                {
                    return null;
                }

                // ∫_lo^hi e^{-st} p dt = Σ_k (p^(k)(lo) e^{-s lo} - p^(k)(hi) e^{-s hi}) / s^{k+1}
                for (int k = 0; p.Length > 0; k++)
                {
                    Add(lo, k, Value(p, lo));
                    Add(hi, k, -Value(p, hi));
                    p = [.. p.Skip(1).Select((c, i) => c * (i + 1))];
                }
            }

            Expression sum = Zero;
            foreach (var group in terms.Where(e => !e.Value.IsZero).GroupBy(e => e.Key.C))
            {
                var inner = group.Select(e => C(e.Value) / (e.Key.K == 0 ? (Expression)s : Expression.Pow(s, C(e.Key.K + 1))))
                    .Aggregate((x, y) => x + y);
                sum += group.Key.IsZero ? inner : Expression.Exp((C(-group.Key) * s).Tidy()) * inner;
            }

            var result = (sum / (One - Expression.Exp((C(-period) * s).Tidy()))).Tidy();
            Rule("Periodic function, polynomial between its jumps: L{f} = ∫_0^T e^{-st} f dt / (1 - e^{-sT})", f, result, t);
            return result;

            void Add(Rational c, int k, Rational value)
                => terms[(c, k)] = terms.TryGetValue((c, k), out var old) ? old + value : value;

            static Rational Value(Rational[] p, Rational x)
                => p.Reverse().Aggregate(Rational.Zero, (acc, c) => acc * x + c);

            // collects the floors; false for anything that is not a polynomial piece by piece
            bool Scan(Expression e, bool alternating)
            {
                if (!e.DependsOn(t))
                {
                    return e is ConstantExpression;
                }

                switch (e)
                {
                    case VariableExpression:
                        return true;
                    case AddExpression x:
                        return Scan(x.Left, false) && Scan(x.Right, false);
                    case SubtractExpression x:
                        return Scan(x.Left, false) && Scan(x.Right, false);
                    case MultiplyExpression x:
                        return Scan(x.Left, false) && Scan(x.Right, false);
                    case NegateExpression x:
                        return Scan(x.Operand, false);
                    case DivideExpression x when x.GetType() == typeof(DivideExpression) && x.Right is ConstantExpression { Value.IsZero: false }:
                        return Scan(x.Left, false);
                    case PowerExpression { Left: ConstantExpression { Value: var minus }, Right: var exponent } when minus == -1:
                        return IsFunction(exponent, out var fn, out _) && fn == "floor" && Scan(exponent, true);
                    case PowerExpression { Right: ConstantExpression { Value: var n } } x when n.IsInteger && !n.IsNegative && n <= 8:
                        return Scan(x.Left, false);
                }

                if (!IsFunction(e, out var name, out var argument))
                {
                    return false;
                }

                if (name is "abs" or "sign")
                {
                    return Scan(argument, false);
                }

                if (name != "floor" || !TryLinear(argument, t, out var a, out var b) || !IsRational(a, out var av) || !IsRational(b, out var bv) || av.IsZero)
                {
                    return false;
                }

                floors.Add((av, bv, alternating));
                return true;
            }

            // a combination of t and floors whose slopes cancel is periodic; otherwise all parts have to be
            bool IsPeriodic(Expression e)
            {
                if (!e.DependsOn(t) || Slope(e) is { IsZero: true })
                {
                    return true;
                }

                return e switch
                {
                    AddExpression x => IsPeriodic(x.Left) && IsPeriodic(x.Right),
                    SubtractExpression x => IsPeriodic(x.Left) && IsPeriodic(x.Right),
                    MultiplyExpression x => IsPeriodic(x.Left) && IsPeriodic(x.Right),
                    NegateExpression x => IsPeriodic(x.Operand),
                    DivideExpression x => IsPeriodic(x.Left),
                    PowerExpression { Left: ConstantExpression } => true,
                    PowerExpression x => IsPeriodic(x.Left),
                    _ => IsFunction(e, out var name, out var argument) && name is "abs" or "sign" && IsPeriodic(argument),
                };
            }

            // the mean slope of a linear combination of t, floor(at + b) and constants
            Rational? Slope(Expression e)
            {
                if (!e.DependsOn(t))
                {
                    return Rational.Zero;
                }

                switch (e)
                {
                    case VariableExpression:
                        return Rational.One;
                    case AddExpression x:
                        return Slope(x.Left) + Slope(x.Right);
                    case SubtractExpression x:
                        return Slope(x.Left) - Slope(x.Right);
                    case NegateExpression x:
                        return -Slope(x.Operand);
                    case MultiplyExpression { Left: ConstantExpression c } x:
                        return c.Value * Slope(x.Right);
                    case MultiplyExpression { Right: ConstantExpression c } x:
                        return Slope(x.Left) * c.Value;
                    case DivideExpression { Right: ConstantExpression { Value.IsZero: false } c } x:
                        return Slope(x.Left) / c.Value;
                }

                return IsFunction(e, out var name, out var argument) && name == "floor" && TryLinear(argument, t, out var a, out _)
                       && IsRational(a, out var av) ? av : null;
            }

            // the polynomial in t on (lo, hi); sets cut where an argument of abs or sign changes its sign inside
            Rational[]? Piece(Expression e, Rational lo, Rational hi, ref Rational? cut)
            {
                if (!e.DependsOn(t))
                {
                    return e is ConstantExpression c ? [c.Value] : null;
                }

                var middle = (lo + hi) / 2;
                switch (e)
                {
                    case VariableExpression:
                        return [0, 1];
                    case AddExpression x:
                        return Sum(Piece(x.Left, lo, hi, ref cut), Piece(x.Right, lo, hi, ref cut), 1);
                    case SubtractExpression x:
                        return Sum(Piece(x.Left, lo, hi, ref cut), Piece(x.Right, lo, hi, ref cut), -1);
                    case NegateExpression x:
                        return Times(Piece(x.Operand, lo, hi, ref cut), [-1]);
                    case MultiplyExpression x:
                        return Times(Piece(x.Left, lo, hi, ref cut), Piece(x.Right, lo, hi, ref cut));
                    case DivideExpression { Right: ConstantExpression d } x:
                        return Times(Piece(x.Left, lo, hi, ref cut), [1 / d.Value]);
                    case PowerExpression { Left: ConstantExpression, Right: var exponent }:
                        return Piece(exponent, lo, hi, ref cut) is [var k] ? [k.Numerator.IsEven ? 1 : -1] : null;
                    case PowerExpression { Right: ConstantExpression { Value: var n } } x:
                        var power = Piece(x.Left, lo, hi, ref cut);
                        Rational[]? product = [1];
                        for (int i = 0; i < (int)n.Numerator; i++)
                        {
                            product = Times(product, power);
                        }

                        return product;
                }

                if (!IsFunction(e, out var name, out var argument))
                {
                    return null;
                }

                if (name == "floor")
                {
                    return TryLinear(argument, t, out var a, out var b) && IsRational(a, out var av) && IsRational(b, out var bv)
                        ? [Rational.Floor(av * middle + bv)] : null;
                }

                var p = Piece(argument, lo, hi, ref cut);
                if (p is null || p.Length > 2)
                {
                    return null;
                }

                if (p.Length == 2 && !p[1].IsZero && -p[0] / p[1] is var root && root > lo && root < hi)
                {
                    cut = root;
                    return null;
                }

                var value = Value(p, middle);
                return name == "sign" ? [value.IsZero ? 0 : value.IsNegative ? -1 : 1] : value.IsNegative ? Times(p, [-1]) : p;
            }

            static Rational[]? Sum(Rational[]? x, Rational[]? y, int sign)
                => x is null || y is null ? null
                    : Trim([.. Enumerable.Range(0, Math.Max(x.Length, y.Length))
                        .Select(i => (i < x.Length ? x[i] : Rational.Zero) + sign * (i < y.Length ? y[i] : Rational.Zero))]);

            static Rational[]? Times(Rational[]? x, Rational[]? y)
            {
                if (x is null || y is null || x.Length + y.Length > 18)
                {
                    return null;
                }

                var z = new Rational[Math.Max(0, x.Length + y.Length - 1)];
                for (int i = 0; i < x.Length; i++)
                {
                    for (int j = 0; j < y.Length; j++)
                    {
                        z[i + j] += x[i] * y[j];
                    }
                }

                return Trim(z);
            }

            static Rational[] Trim(Rational[] p)
            {
                int n = p.Length;
                while (n > 0 && p[n - 1].IsZero)
                {
                    n--;
                }

                return p[..n];
            }
        }
    }
}
