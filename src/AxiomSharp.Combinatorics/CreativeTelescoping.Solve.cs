using System.Globalization;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using MPoly = AxiomSharp.Core.Algebra.MultivariatePolynomial<AxiomSharp.Core.NumberSystems.Rational>;
using Poly = AxiomSharp.Core.Algebra.Polynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Combinatorics;

public static partial class FiniteSums
{
    // Gosper's algorithm over Q(parameters, n) with the unknown coefficients of the recurrence in the right-hand side.
    // A polynomial in k with coefficients in Q[n, parameters] is an MPoly[] indexed by the degree in k; n is the first
    // variable of the coefficient ring.
    private sealed partial class Telescoping
    {
        private const int MaxArgument = 12;
        private const int MaxShift = 30;
        private const int MaxPower = 12;
        private const int MaxPolynomialDegree = 30;
        private const int MaxSolutionDegree = 30;
        private const int MaxGosperDegree = 100;
        private const int MaxCheckedBelow = 50;
        private const int MaxParameters = 4;
        private const int MaxTerms = 2000;
        private const int MaxMatchings = 1000;

        // the argument A n + B k + C + (parameter part) of a factorial; P holds the integer coefficients of the
        // parameters joined by commas and is empty if there is no parameter part
        internal readonly record struct Argument(int A, int B, int C, string P) : IComparable<Argument>
        {
            public int CompareTo(Argument other)
                => (A, B, C).CompareTo((other.A, other.B, other.C)) is var c and not 0 ? c : string.CompareOrdinal(P, other.P);
        }

        // Polynomial * (XNum/XDen)^k * (YNum/YDen)^n * prod Up! / prod Down!
        internal sealed record Term(MPoly[] Polynomial, MPoly XNum, MPoly XDen, MPoly YNum, MPoly YDen,
            SortedList<Argument, int> Up, SortedList<Argument, int> Down)
        {
            // a factor 1/Denominator in the parameters alone, such as 1/x of x^(k-1); null stands for 1
            public MPoly? Denominator { get; init; }
        }

        internal sealed record Result(SumRecurrence Recurrence, Term Term, int Start);

        private sealed class SizeExceededException : Exception;

        private readonly VariableExpression _index;
        private readonly VariableExpression _bound;
        private readonly string[] _parameters;
        private readonly MultivariatePolynomialRing<Rational> _ring;

        private Telescoping(VariableExpression index, VariableExpression bound, string[] parameters)
        {
            _index = index;
            _bound = bound;
            _parameters = parameters;
            _ring = new MultivariatePolynomialRing([bound.Name, .. parameters]);
        }

        public bool HasParameters => _parameters.Length > 0;

        // null if the summand has too many parameters
        internal static Telescoping? For(Expression f, VariableExpression index, VariableExpression bound)
        {
            string[] parameters = [.. f.GetVariables().Where(v => v != index.Name && v != bound.Name).Order(StringComparer.Ordinal)];
            return parameters.Length > MaxParameters ? null : new Telescoping(index, bound, parameters);
        }

        private MPoly Zero => _ring.Zero;

        private MPoly One => _ring.One;

        private MPoly Number(Rational r) => _ring.Constant(r);

        private MPoly[] Scalar(Rational r) => Trim([Number(r)]);

        private static MPoly[] Trim(MPoly[] p)
        {
            int length = p.Length;
            while (length > 0 && p[length - 1].IsZero)
            {
                length--;
            }

            return length == p.Length ? p : p[..length];
        }

        private static MPoly[] Add(MPoly[] a, MPoly[] b)
            => Trim([.. Enumerable.Range(0, Math.Max(a.Length, b.Length))
                .Select(i => i >= a.Length ? b[i] : i >= b.Length ? a[i] : a[i] + b[i])]);

        private static MPoly[] Scale(MPoly[] a, MPoly s) => Trim([.. a.Select(x => x * s)]);

        private MPoly[] Multiply(MPoly[] a, MPoly[] b)
        {
            if (a.Length == 0 || b.Length == 0)
            {
                return [];
            }

            var r = new MPoly[a.Length + b.Length - 1];
            Array.Fill(r, Zero);
            for (int i = 0; i < a.Length; i++)
            {
                for (int j = 0; j < b.Length; j++)
                {
                    r[i + j] += a[i] * b[j];
                    if (r[i + j].Terms.Count > MaxTerms)
                    {
                        throw new SizeExceededException();
                    }
                }
            }

            return Trim(r);
        }

        // p(n, k + h)
        private MPoly[] ShiftK(MPoly[] p, int h)
        {
            MPoly[] result = [], power = Scalar(Rational.One);
            MPoly[] step = [Number(h), One];
            foreach (var c in p)
            {
                result = Add(result, Scale(power, c));
                power = Multiply(power, step);
            }

            return result;
        }

        // p(n + h, k)
        private MPoly[] ShiftN(MPoly[] p, int h)
        {
            var shift = _ring.Variable(0) + Number(h);
            return [.. p.Select(c => c.Terms.Aggregate(Zero, (sum, t) =>
            {
                var exponents = (int[])t.Monomial.Exponents.Clone();
                int e = exponents[0];
                exponents[0] = 0;
                return sum + _ring.Term(t.Coefficient, new Monomial(exponents)) * shift.Power(e);
            }))];
        }

        // s n + t + k, with t free of k and n
        private MPoly[] Monic(Rational s, MPoly t) => [_ring.Variable(0) * Number(s) + t, One];

        private MPoly Parameters(string part)
            => part.Length == 0 ? Zero
                : part.Split(',').Select((c, i) => _ring.Variable(i + 1) * Number(int.Parse(c, CultureInfo.InvariantCulture)))
                    .Aggregate(Zero, (a, b) => a + b);

        private MPoly[] Linear(Argument a, int offset)
            => Trim([_ring.Variable(0) * Number(a.A) + Number(a.C + offset) + Parameters(a.P), Number(a.B)]);

        // ---- reading the summand

        private Term Plain(MPoly[] p) => new(p, One, One, One, One, [], []);

        internal Term? Read(Expression e)
        {
            if (e is ConstantExpression c)
            {
                return Plain(Scalar(c.Value));
            }

            switch (e)
            {
                case VariableExpression v when v.Name == _index.Name:
                    return Plain([Zero, One]);
                case VariableExpression v:
                    return Plain([_ring.Variable(v.Name)]);
                case NegateExpression negate:
                    return Read(negate.Operand) is { } o ? o with { Polynomial = Scale(o.Polynomial, Number(-Rational.One)) } : null;
                case AddExpression add:
                    return Sum(Read(add.Left), Read(add.Right), Rational.One);
                case SubtractExpression sub:
                    return Sum(Read(sub.Left), Read(sub.Right), -Rational.One);
                case MultiplyExpression mul:
                    return Times(Read(mul.Left), Read(mul.Right));
                case DivideExpression div:
                    return Times(Read(div.Left), Reciprocal(div.Right));
                case FunctionExpression { FunctionName: KnownFunctions.Factorial } fact:
                    if (Affine(fact.Argument) is not { } a)
                    {
                        return null;
                    }

                    var factorial = Plain(Scalar(Rational.One));
                    factorial.Up.Add(a, 1);
                    return factorial;
                case PowerExpression power:
                    return ReadPower(power);
                default:
                    return null;
            }
        }

        private Term? ReadPower(PowerExpression power)
        {
            if (Affine(power.Exponent) is not { P.Length: 0 } x)
            {
                return null;
            }

            if (x is { A: 0, B: 0 })
            {
                return Math.Abs(x.C) > MaxPower ? null
                    : Raise(x.C < 0 ? Reciprocal(power.Base) : Read(power.Base), Math.Abs(x.C));
            }

            if (Fraction(power.Base) is not var (num, den) || num.IsZero)
            {
                return null;
            }

            MPoly Of(MPoly top, MPoly bottom, int m) => (m < 0 ? bottom : top).Power(Math.Abs(m));
            MPoly scalar;
            MPoly? denominator = null;
            if (num.IsConstant && den.IsConstant)
            {
                scalar = Number(Rational.Pow(num.LeadingCoefficient / den.LeadingCoefficient, x.C));
            }
            else if (Math.Abs(x.C) <= MaxPower)
            {
                // x^(e + c) = x^c x^e: the constant part is a factor in the parameters, independent of n and k
                scalar = Of(num, den, x.C);
                var bottom = Of(den, num, x.C);
                if (bottom.IsConstant)
                {
                    scalar *= Number(Rational.One / bottom.LeadingCoefficient);
                }
                else
                {
                    denominator = bottom;
                }
            }
            else
            {
                return null;
            }

            return new Term(Trim([scalar]), Of(num, den, x.B), Of(den, num, x.B), Of(num, den, x.A), Of(den, num, x.A), [], [])
            {
                Denominator = denominator,
            };
        }

        // a base of a power as a quotient of polynomials in the parameters
        private (MPoly Num, MPoly Den)? Fraction(Expression e)
        {
            var free = e.GetVariables();
            if (free.Contains(_index.Name) || free.Contains(_bound.Name))
            {
                return null;
            }

            if (free.Count == 0)
            {
                return e.Simplify() is ConstantExpression { Value: var q } ? (Number(q), One) : null;
            }

            switch (e)
            {
                case VariableExpression v:
                    return (_ring.Variable(v.Name), One);
                case NegateExpression negate:
                    return Fraction(negate.Operand) is var (n0, d0) ? (-n0, d0) : null;
                case AddExpression add:
                    return Fraction(add.Left) is var (n1, d1) && Fraction(add.Right) is var (n2, d2)
                        ? (n1 * d2 + n2 * d1, d1 * d2) : null;
                case SubtractExpression sub:
                    return Fraction(sub.Left) is var (n3, d3) && Fraction(sub.Right) is var (n4, d4)
                        ? (n3 * d4 - n4 * d3, d3 * d4) : null;
                case MultiplyExpression mul:
                    return Fraction(mul.Left) is var (n5, d5) && Fraction(mul.Right) is var (n6, d6) ? (n5 * n6, d5 * d6) : null;
                case DivideExpression div:
                    return Fraction(div.Left) is var (n7, d7) && Fraction(div.Right) is var (n8, d8) && !n8.IsZero
                        ? (n7 * d8, d7 * n8) : null;
                case PowerExpression { Exponent: ConstantExpression { Value: var m } } p
                    when m.IsInteger && Rational.Abs(m) <= MaxPower && Fraction(p.Base) is var (n9, d9):
                    int k = (int)m.Numerator;
                    return k >= 0 ? (n9.Power(k), d9.Power(k)) : n9.IsZero ? null : (d9.Power(-k), n9.Power(-k));
                default:
                    return null;
            }
        }

        private Term? Reciprocal(Expression e)
        {
            switch (e)
            {
                case MultiplyExpression mul:
                    return Times(Reciprocal(mul.Left), Reciprocal(mul.Right));
                case DivideExpression div:
                    return Times(Reciprocal(div.Left), Read(div.Right));
                case PowerExpression power when Affine(power.Exponent) is { A: 0, B: 0, C: var m, P.Length: 0 }:
                    return Math.Abs(m) > MaxPower ? null
                        : Raise(m < 0 ? Read(power.Base) : Reciprocal(power.Base), Math.Abs(m));
            }

            if (Read(e) is not { } t)
            {
                return null;
            }

            var p = t.Polynomial;
            var factorialFree = t.Up.Count == 0 && t.Down.Count == 0;
            if (factorialFree && p.Length > 0 && p.Length <= 2 && p[0].TotalDegree <= 1 && (p.Length == 1 || p[1].IsConstant)
                && (p.Length == 2 || p[0].TotalDegree == 1))
            {
                // 1/(a n + b k + c) = (a n + b k + c - 1)! / (a n + b k + c)!
                if (ArgumentOf(p, MaxArgument) is not { } a)
                {
                    return null;
                }

                var result = new Term([t.Denominator ?? One], t.XDen, t.XNum, t.YDen, t.YNum, [], []);
                result.Up.Add(a with { C = a.C - 1 }, 1);
                result.Down.Add(a, 1);
                return result;
            }

            // a polynomial in the parameters alone becomes the new denominator, the old one the new polynomial
            if (p.Length != 1 || p[0].Terms.Any(m => m.Monomial[0] > 0))
            {
                return null;
            }

            var inverted = t.Denominator ?? One;
            return new Term(p[0].IsConstant ? [inverted * Number(Rational.One / p[0].LeadingCoefficient)] : [inverted],
                t.XDen, t.XNum, t.YDen, t.YNum, new SortedList<Argument, int>(t.Down), new SortedList<Argument, int>(t.Up))
            {
                Denominator = p[0].IsConstant ? null : p[0],
            };
        }

        private Argument? Affine(Expression e)
            => Read(e) is { Up.Count: 0, Down.Count: 0, Denominator: null, Polynomial: var p } t && t.XNum.Equals(One) && t.XDen.Equals(One)
                && t.YNum.Equals(One) && t.YDen.Equals(One) && p.Length <= 2 && (p.Length == 0 || p[0].TotalDegree <= 1)
                && (p.Length < 2 || p[1].IsConstant)
                ? ArgumentOf(p, MaxShift)
                : null;

        // p is linear with p[1] a number; null unless all coefficients are integers within the limits
        private Argument? ArgumentOf(MPoly[] p, int maxConstant)
        {
            var coefficients = new Rational[_ring.Variables.Count];
            Array.Fill(coefficients, Rational.Zero);
            var c = Rational.Zero;
            foreach (var (monomial, value) in p.Length > 0 ? p[0].Terms : [])
            {
                if (monomial.IsOne)
                {
                    c = value;
                    continue;
                }

                for (int i = 0; i < coefficients.Length; i++)
                {
                    if (monomial[i] == 1)
                    {
                        coefficients[i] = value;
                    }
                }
            }

            var b = p.Length > 1 ? p[1].LeadingCoefficient : Rational.Zero;
            if (!Small(b, MaxArgument) || !Small(c, maxConstant) || !coefficients.All(x => Small(x, MaxArgument)))
            {
                return null;
            }

            var part = coefficients.Skip(1).All(x => x.IsZero) ? "" : string.Join(",", coefficients.Skip(1).Select(x => x.Numerator));
            return new Argument((int)coefficients[0].Numerator, (int)b.Numerator, (int)c.Numerator, part);

            static bool Small(Rational r, int max) => r.IsInteger && Rational.Abs(r) <= max;
        }

        private Term? Sum(Term? a, Term? b, Rational sign)
        {
            if (a is null || b is null || !a.XNum.Equals(b.XNum) || !a.XDen.Equals(b.XDen) || !a.YNum.Equals(b.YNum)
                || !a.YDen.Equals(b.YDen) || !a.Up.SequenceEqual(b.Up) || !a.Down.SequenceEqual(b.Down))
            {
                return null;
            }

            var (first, second) = (a.Denominator ?? One, b.Denominator ?? One);
            if (first.Equals(second))
            {
                return a with { Polynomial = Add(a.Polynomial, Scale(b.Polynomial, Number(sign))) };
            }

            return a with
            {
                Polynomial = Add(Scale(a.Polynomial, second), Scale(b.Polynomial, first * Number(sign))),
                Denominator = first * second,
            };
        }

        // numerator and denominator factorials never cancel: that would change the term outside its support
        private Term? Times(Term? a, Term? b)
        {
            if (a is null || b is null || a.Polynomial.Length + b.Polynomial.Length > MaxPolynomialDegree
                || a.Polynomial.Concat(b.Polynomial).Any(c => c.TotalDegree > MaxPolynomialDegree / 2))
            {
                return null;
            }

            var denominator = a.Denominator is null ? b.Denominator
                : b.Denominator is null ? a.Denominator : a.Denominator * b.Denominator;
            return new Term(Multiply(a.Polynomial, b.Polynomial), a.XNum * b.XNum, a.XDen * b.XDen, a.YNum * b.YNum,
                a.YDen * b.YDen, Join(a.Up, b.Up), Join(a.Down, b.Down))
            {
                Denominator = denominator,
            };

            static SortedList<Argument, int> Join(SortedList<Argument, int> x, SortedList<Argument, int> y)
            {
                var r = new SortedList<Argument, int>(x);
                foreach (var (key, e) in y)
                {
                    r[key] = r.GetValueOrDefault(key) + e;
                }

                return r;
            }
        }

        private Term? Raise(Term? t, int m)
        {
            Term? result = Plain(Scalar(Rational.One));
            for (int i = 0; i < m && result is not null; i++)
            {
                result = Times(result, t);
                if (result is not null && result.Up.Values.Concat(result.Down.Values).Any(e => e > MaxPower))
                {
                    return null;
                }
            }

            return result;
        }

        // ---- natural bounds

        // factorials with a parameter part neither vanish nor have poles for general parameter values: left out
        private static List<Argument> Forms(SortedList<Argument, int> factorials)
            => [.. factorials.Where(f => f.Key.P.Length == 0).SelectMany(f => Enumerable.Repeat(f.Key, f.Value))];

        // the smallest n0 >= 0 from which d >= 0 implies g >= 0, proved by g = m d + alpha n + beta with m, alpha >= 0
        private static int? Implies(Argument d, Argument g)
        {
            var m = g.B == 0 ? Rational.Zero : d.B != 0 ? new Rational(g.B, d.B) : -Rational.One;
            if (m < 0)
            {
                return null;
            }

            var alpha = g.A - m * d.A;
            var beta = g.C - m * d.C;
            if (alpha < 0 || (alpha.IsZero && beta < 0))
            {
                return null;
            }

            return beta >= 0 ? 0 : (int)Rational.Ceiling(-beta / alpha).Numerator;
        }

        // A number n0 such that for all n >= n0: with 1/m! read as a Gamma limit the term is zero exactly where some
        // denominator argument is negative, and that happens for all large |k|. Sufficient conditions: every numerator
        // argument that contains k is matched with its own denominator argument that is negative whenever it is, and every
        // matched denominator argument, when negative, forces an unmatched one to be negative.
        private static int? NaturalFrom(Term term)
        {
            var up = Forms(term.Up);
            var down = Forms(term.Down);
            if (up.Count > 40 || down.Count > 40 || !down.Any(d => d.B > 0) || !down.Any(d => d.B < 0))
            {
                return null;
            }

            int start = 0;
            foreach (var f in up.Concat(down).Where(f => f.B == 0))
            {
                if (f.A < 0 || (f.A == 0 && f.C < 0))
                {
                    return null;
                }

                start = Math.Max(start, f.C >= 0 ? 0 : (-f.C + f.A - 1) / f.A);
            }

            var needy = up.Where(g => g.B != 0).ToList();
            var owner = new int[down.Count];
            Array.Fill(owner, -1);
            int tried = 0;

            // Every matching of the numerator arguments is a sufficient proof, so all of them are tried (up to a limit)
            // until one has a witness for every matched denominator.
            int? Match(int g)
            {
                if (g == needy.Count)
                {
                    return ++tried > MaxMatchings ? null : Witnessed();
                }

                // later denominators stay unmatched preferably, so that equal factorials split into matched and unmatched ones
                for (int d = 0; d < down.Count && tried <= MaxMatchings; d++)
                {
                    if (owner[d] < 0 && down[d].B != 0 && Implies(down[d], needy[g]) is not null)
                    {
                        owner[d] = g;
                        var found = Match(g + 1);
                        owner[d] = -1;
                        if (found is not null)
                        {
                            return found;
                        }
                    }
                }

                return null;
            }

            int? Witnessed()
            {
                int from = start;
                var spare = down.Where((d, i) => owner[i] < 0 && d.B != 0).ToList();
                for (int i = 0; i < down.Count; i++)
                {
                    if (down[i].B == 0)
                    {
                        continue;
                    }

                    if (owner[i] >= 0)
                    {
                        from = Math.Max(from, Implies(down[i], needy[owner[i]])!.Value);
                    }

                    // spare >= 0 implies down[i] >= 0
                    var witness = spare.Select(s => Implies(s, down[i])).Where(x => x is not null).Min();
                    if (witness is null)
                    {
                        return null;
                    }

                    from = Math.Max(from, witness.Value);
                }

                return from;
            }

            return Match(0);
        }

        // A number n0 from which the term can be summed over the range of k where all denominator arguments are not negative:
        // the range is finite and every numerator argument is not negative on it. Outside the range the Gamma limit need not
        // vanish, as in binomial(n - k, k), so the recurrence also needs BoundaryVanishes.
        private static int? RangedFrom(Term term, int order)
        {
            if (term.Up.Keys.Concat(term.Down.Keys).Any(a => a.P.Length != 0))
            {
                return null;
            }

            // the arguments of the common hypergeometric factor H of F(n, k), ..., F(n + order, k)
            var up = term.Up.Keys.Select(a => a with { C = a.C + Math.Min(0, a.A * order) }).ToList();
            var down = term.Down.Keys.Select(a => a with { C = a.C + Math.Max(0, a.A * order) }).ToList();
            if (!down.Any(d => d.B > 0) || !down.Any(d => d.B < 0))
            {
                return null;
            }

            int start = 0;
            foreach (var f in term.Up.Keys.Concat(term.Down.Keys).Where(f => f.B == 0))
            {
                if (f.A < 0 || (f.A == 0 && f.C < 0))
                {
                    return null;
                }

                start = Math.Max(start, f.C >= 0 ? 0 : (-f.C + f.A - 1) / f.A);
            }

            foreach (var g in up.Where(g => g.B != 0))
            {
                var from = down.Where(d => d.B != 0).Select(d => Implies(d, g)).Where(x => x is not null).Min();
                if (from is null)
                {
                    return null;
                }

                start = Math.Max(start, from.Value);
            }

            return start;
        }

        // For the sum over the range of RangedFrom: G(U + 1) = 0 = G(L) at its ends L and U, that is, a(U) = 0 and
        // b(L - 1) = 0 for the Gosper form, and c has no zero in [L, U]. Returns the n from which this holds, or null.
        private int? BoundaryVanishes(Term term, int order, List<(Rational S, MPoly T)> top, List<(Rational S, MPoly T)> bottom,
            List<(Rational S, MPoly T)> gosper)
        {
            var down = term.Down.Keys.Where(a => a.B != 0).Select(a => a with { C = a.C + Math.Max(0, a.A * order) }).ToList();
            foreach (var (a, b, c, _) in down)
            {
                // the end of the range given by this argument: A n + B k + C = r with 0 <= r < |B|
                for (int r = 0; r < Math.Abs(b); r++)
                {
                    if ((c - r) % (int)BigInteger.GreatestCommonDivisor(a, b) != 0)
                    {
                        continue;
                    }

                    var s = new Rational(a, b);
                    var t = new Rational(c - r, b) + (b > 0 ? 1 : 0);
                    if (!(b > 0 ? bottom : top).Any(f => f.S == s && f.T.Equals(Number(t))))
                    {
                        return null;
                    }
                }
            }

            // a zero k = -S n - T of c lies outside the range if some argument is negative there
            int from = 0;
            foreach (var (s, t) in gosper)
            {
                if (!t.IsConstant)
                {
                    return null;
                }

                var shift = t.IsZero ? Rational.Zero : t.LeadingCoefficient;
                int? outside = null;
                foreach (var (a, b, c, _) in down)
                {
                    var slope = a - b * s;
                    var constant = c - b * shift;
                    int? first = slope.IsZero ? (constant < 0 ? 0 : null)
                        : slope < 0 ? (constant < 0 ? 0 : (int)Rational.Floor(constant / -slope).Numerator + 1)
                        : null;
                    if (first is { } x && (outside is null || x < outside))
                    {
                        outside = x;
                    }
                }

                if (outside is null)
                {
                    return null;
                }

                from = Math.Max(from, outside.Value);
            }

            return from;
        }

        // the range of k outside which the term vanishes
        internal static (int Low, int High) Support(Term term, int n)
        {
            int low = int.MinValue, high = int.MaxValue;
            foreach (var (a, b, c, _) in term.Down.Keys.Where(x => x.P.Length == 0))
            {
                int v = a * n + c;
                if (b > 0)
                {
                    low = Math.Max(low, -FloorDivide(v, b));
                }
                else if (b < 0)
                {
                    high = Math.Min(high, FloorDivide(v, -b));
                }
            }

            return (low, high);

            static int FloorDivide(int x, int y) => x >= 0 ? x / y : -((-x + y - 1) / y);
        }

        // only for summands without parameters
        internal static Rational SumAt(Term term, int n)
        {
            var (low, high) = Support(term, n);
            var polynomial = term.Polynomial.Select(c => c.ToUnivariate(0).Evaluate(n)).ToArray();
            var x = term.XNum.LeadingCoefficient / term.XDen.LeadingCoefficient;
            var y = term.YNum.LeadingCoefficient / term.YDen.LeadingCoefficient;
            var total = Rational.Zero;
            for (int k = low; k <= high; k++)
            {
                var value = Rational.Zero;
                for (int i = polynomial.Length - 1; i >= 0; i--)
                {
                    value = value * k + polynomial[i];
                }

                if (value.IsZero)
                {
                    continue;
                }

                value *= Rational.Pow(x, k) * Rational.Pow(y, n);
                foreach (var ((a, b, c, _), e) in term.Up)
                {
                    value *= Rational.Pow(new Rational(Combinatorics.Factorial(a * n + b * k + c)), e);
                }

                foreach (var ((a, b, c, _), e) in term.Down)
                {
                    value /= Rational.Pow(new Rational(Combinatorics.Factorial(a * n + b * k + c)), e);
                }

                total += value;
            }

            return total;
        }

        // ---- parametrised Gosper

        // ranged also allows the sum over the range of the denominators, see RangedFrom
        internal Result? Find(Term term, int maxOrder, bool ranged = false)
        {
            if (term.Polynomial.Length == 0)
            {
                return null;
            }

            var natural = NaturalFrom(term);
            if (natural is null && !ranged)
            {
                return null;
            }

            try
            {
                for (int order = 1; order <= maxOrder; order++)
                {
                    if ((natural ?? RangedFrom(term, order)) is not { } start || start > MaxCheckedBelow)
                    {
                        if (natural is not null)
                        {
                            return null;
                        }

                        continue;
                    }

                    if (Solve(term, order, start, natural is null) is { } recurrence)
                    {
                        return new Result(recurrence, term, start);
                    }
                }
            }
            catch (SizeExceededException)
            {
                return null;
            }

            return null;
        }

        private SumRecurrence? Solve(Term term, int order, int start, bool ranged)
        {
            // F(n+j, k) = H(n, k) p_j(k) / YDen^order with a common hypergeometric H and polynomials p_j
            var shifted = new MPoly[order + 1][];
            for (int j = 0; j <= order; j++)
            {
                shifted[j] = Scale(ShiftN(term.Polynomial, j), term.YNum.Power(j) * term.YDen.Power(order - j));
            }

            // the factors of H(k+1)/H(k), each written as k + s n + t, and the constant in front
            var top = new List<(Rational S, MPoly T)>();
            var bottom = new List<(Rational S, MPoly T)>();
            var z = Rational.One;
            foreach (var (numerator, factorials) in new[] { (true, term.Up), (false, term.Down) })
            {
                foreach (var (argument, e) in factorials)
                {
                    var (a, b, c, part) = argument;
                    // the smallest argument among n, ..., n + order in a numerator, the largest in a denominator
                    int offset = numerator ? Math.Min(0, a * order) : Math.Max(0, a * order);
                    for (int j = 0; j <= order; j++)
                    {
                        int from = numerator ? offset : a * j, to = numerator ? a * j : offset;
                        if (shifted[j].Length + (long)(to - from) * e * Math.Abs(Math.Sign(b)) > MaxGosperDegree
                            || (long)(to - from) * e > MaxGosperDegree)
                        {
                            return null;
                        }

                        for (int i = from + 1; i <= to; i++)
                        {
                            for (int m = 0; m < e; m++)
                            {
                                shifted[j] = Multiply(shifted[j], Linear(argument, i));
                            }
                        }
                    }

                    // (u + b)! / u! with u = a n + b k + c + offset
                    for (int i = Math.Min(b, 0) + 1; i <= Math.Max(b, 0); i++)
                    {
                        var target = (b > 0) == numerator ? top : bottom;
                        for (int m = 0; m < e; m++)
                        {
                            target.Add((new Rational(a, b), (Number(c + offset + i) + Parameters(part)) * Number(new Rational(1, b))));
                            z *= (b > 0) == numerator ? b : new Rational(1, b);
                        }
                    }
                }
            }

            var u = Product(top, Number(z) * term.XNum);
            var v = Product(bottom, term.XDen);

            // H(k+1)/H(k) = a(k) c(k+1) / (b(k) c(k)) with gcd(a(k), b(k+h)) = 1 for all integers h >= 0
            var c0 = Scalar(Rational.One);
            var gosper = new List<(Rational S, MPoly T)>();
            var pairs = from x in top.Distinct()
                        from y in bottom.Distinct()
                        let difference = x.T - y.T
                        where x.S == y.S && difference.IsConstant
                        let h = difference.LeadingCoefficient
                        where h.IsInteger && h >= 0 && h <= MaxGosperDegree
                        orderby h
                        select (A: x, B: y);
            foreach (var (x, y) in pairs.ToList())
            {
                while (top.Contains(x) && bottom.Contains(y))
                {
                    top.Remove(x);
                    bottom.Remove(y);
                    int h = (int)(x.T - y.T).LeadingCoefficient.Numerator;
                    if (c0.Length + h > MaxGosperDegree)
                    {
                        return null;
                    }

                    for (int i = 1; i <= h; i++)
                    {
                        c0 = Multiply(c0, Monic(x.S, x.T - Number(i)));
                        gosper.Add((x.S, x.T - Number(i)));
                    }
                }
            }

            var a0 = Product(top, Number(z) * term.XNum);
            var b0 = Product(bottom, term.XDen);
            var previous = ShiftK(b0, -1);
            var right = shifted.Select(p => Multiply(c0, p)).ToArray();

            // a(k) x(k+1) - b(k-1) x(k) = c(k) sum_j c_j p_j(k)
            int rhs = right.Max(p => p.Length) - 1;
            int da = a0.Length - 1, db = previous.Length - 1;
            int degree;
            if (da != db || !a0[da].Equals(previous[db]))
            {
                degree = rhs - Math.Max(da, db);
            }
            else
            {
                degree = rhs - da + 1;
                if (da > 0)
                {
                    if (TryDivide(previous[da - 1] - a0[da - 1], a0[da]) is { IsConstant: true } other
                        && other.LeadingCoefficient is var root && root.IsInteger && root >= 0 && root <= MaxSolutionDegree)
                    {
                        degree = Math.Max(degree, (int)root.Numerator);
                    }
                }
            }

            if (degree < 0 || degree > MaxSolutionDegree)
            {
                return null;
            }

            var columns = new List<MPoly[]>();
            var power = Scalar(Rational.One);
            for (int i = 0; i <= degree; i++)
            {
                columns.Add(Add(Multiply(a0, ShiftK(power, 1)), Scale(Multiply(previous, power), Number(-Rational.One))));
                power = Multiply(power, [Zero, One]);
            }

            columns.AddRange(right.Select(p => Scale(p, Number(-Rational.One))));
            if (NullVector(columns, degree + 1) is not { } w)
            {
                return null;
            }

            var solution = Trim([.. w.Take(degree + 1)]);
            var coefficients = w.Skip(degree + 1).ToList();
            while (coefficients[^1].IsZero)
            {
                coefficients.RemoveAt(coefficients.Count - 1);
            }

            // the certificate identity, checked exactly: the Gosper form and the Gosper equation
            var left = Add(Multiply(a0, ShiftK(solution, 1)), Scale(Multiply(previous, solution), Number(-Rational.One)));
            MPoly[] combined = [];
            for (int j = 0; j < coefficients.Count; j++)
            {
                combined = Add(combined, Scale(right[j], coefficients[j]));
            }

            if (!Same(left, combined) || !Same(Multiply(Multiply(a0, ShiftK(c0, 1)), v), Multiply(Multiply(u, b0), c0)))
            {
                return null;
            }

            int boundary = start;
            if (ranged)
            {
                if (BoundaryVanishes(term, order, top, bottom, gosper) is not { } first || first > MaxCheckedBelow)
                {
                    return null;
                }

                boundary = Math.Max(start, first);
            }

            // common factors of the coefficients; what the solution does not share becomes a denominator of the certificate
            var common = coefficients.Aggregate(Zero, Gcd);
            coefficients = [.. coefficients.Select(p => Divide(p, common))];
            var shared = solution.Aggregate(common, Gcd);
            var denominator = Divide(common, shared);
            solution = [.. solution.Select(p => Divide(p, shared))];

            var numbers = coefficients.SelectMany(p => p.Terms.Select(t => t.Coefficient)).ToList();
            var lcm = numbers.Aggregate(BigInteger.One, (m, r) => m / BigInteger.GreatestCommonDivisor(m, r.Denominator) * r.Denominator);
            var gcd = numbers.Aggregate(BigInteger.Zero, (g, r) => BigInteger.GreatestCommonDivisor(g, r.Numerator * (lcm / r.Denominator)));
            var scale = new Rational(lcm, gcd);
            if (coefficients[^1].LeadingCoefficient < 0)
            {
                scale = -scale;
            }

            coefficients = [.. coefficients.Select(p => p * Number(scale))];
            solution = [.. solution.Select(p => p * Number(scale))];

            // Where the denominator vanishes identically in the parameters, that is, where its content in them vanishes, the
            // derivation says nothing about n: without parameters those n are checked directly.
            int validFrom = boundary;
            var content = denominator.Terms
                .GroupBy(t => new Monomial([0, .. t.Monomial.Exponents.Skip(1)]))
                .Select(g => _ring.Create(g.Select(t => (OnlyBound(t.Monomial), t.Coefficient))).ToUnivariate(0))
                .Aggregate((x, y) => PolyMath.Gcd(x, y));
            var roots = content.Degree > 0
                ? content.RationalRoots().Where(r => r.IsInteger && r >= boundary).ToList()
                : [];
            if (roots.Count > 0)
            {
                var largest = roots.Max();
                if (largest > 1000)
                {
                    return null;
                }

                validFrom = (int)largest.Numerator + 1;
                if (!HasParameters && !ranged && validFrom - start <= MaxCheckedBelow)
                {
                    while (validFrom > start && Holds(term, coefficients, validFrom - 1))
                    {
                        validFrom--;
                    }
                }
            }

            if (ranged && !HasParameters && !Enumerable.Range(validFrom, 6).All(n => Holds(term, coefficients, n)))
            {
                return null;
            }

            // R = b(k-1) x(k) / (w(n) c(k) p_0(k))
            var certificateTop = Multiply(previous, solution);
            var certificateBottom = Scale(right[0], denominator);
            var certificate = ToExpression(certificateTop) / ToExpression(certificateBottom);
            IReadOnlyList<Poly> univariate = HasParameters ? [] : [.. coefficients.Select(p => p.ToUnivariate(0))];
            return new SumRecurrence(univariate, certificate, _bound, _index, validFrom)
            {
                Parameters = [.. _parameters],
                ParameterCoefficients = coefficients,
            };
        }

        private Monomial OnlyBound(Monomial m)
        {
            var exponents = new int[_ring.Variables.Count];
            exponents[0] = m[0];
            return new Monomial(exponents);
        }

        private static bool Holds(Term term, List<MPoly> coefficients, int n)
        {
            var total = Rational.Zero;
            for (int j = 0; j < coefficients.Count; j++)
            {
                total += coefficients[j].ToUnivariate(0).Evaluate(n) * SumAt(term, n + j);
            }

            return total.IsZero;
        }

        private MPoly[] Product(List<(Rational S, MPoly T)> factors, MPoly constant)
            => factors.Aggregate(Trim([constant]), (p, f) => Multiply(p, Monic(f.S, f.T)));

        private static bool Same(MPoly[] a, MPoly[] b) => a.Length == b.Length && a.Zip(b).All(x => x.First.Equals(x.Second));

        private MPoly FromUnivariate(Poly p)
            => _ring.Create(p.Coefficients.Select((c, i) =>
            {
                var exponents = new int[_ring.Variables.Count];
                exponents[0] = i;
                return (new Monomial(exponents), c);
            }).Where(t => !t.c.IsZero));

        // the monic gcd; over Q[n] alone the univariate algorithm
        private MPoly Gcd(MPoly a, MPoly b)
        {
            if (a.IsZero)
            {
                return b.IsZero ? b : b.MakeMonic();
            }

            if (b.IsZero)
            {
                return a.MakeMonic();
            }

            return HasParameters ? MultivariateGcd.Gcd(a, b) ?? throw new SizeExceededException()
                : FromUnivariate(PolyMath.Gcd(a.ToUnivariate(0), b.ToUnivariate(0)));
        }

        private MPoly? TryDivide(MPoly a, MPoly b)
            => HasParameters ? MultivariateGcd.DivideExact(a, b) : FromUnivariate(a.ToUnivariate(0) / b.ToUnivariate(0));

        private MPoly Divide(MPoly a, MPoly b) => TryDivide(a, b) ?? throw new SizeExceededException();

        // A vector w with columns * w = 0 whose entries from index firstWanted on are not all zero, by fraction-free
        // Gauss-Jordan elimination over Q[n, parameters].
        private MPoly[]? NullVector(List<MPoly[]> columns, int firstWanted)
        {
            int width = columns.Count;
            int height = columns.Max(c => c.Length);
            var m = new MPoly[height][];
            for (int r = 0; r < height; r++)
            {
                m[r] = Primitive([.. columns.Select(c => r < c.Length ? c[r] : Zero)]);
            }

            var pivots = new List<int>();
            for (int col = 0, row = 0; col < width && row < height; col++)
            {
                int found = -1;
                for (int r = row; r < height; r++)
                {
                    if (!m[r][col].IsZero && (found < 0 || m[r][col].TotalDegree < m[found][col].TotalDegree))
                    {
                        found = r;
                    }
                }

                if (found < 0)
                {
                    continue;
                }

                (m[row], m[found]) = (m[found], m[row]);
                for (int r = 0; r < height; r++)
                {
                    if (r != row && !m[r][col].IsZero)
                    {
                        var g = Gcd(m[row][col], m[r][col]);
                        var keep = Divide(m[row][col], g);
                        var remove = Divide(m[r][col], g);
                        m[r] = Primitive([.. m[r].Select((x, j) => x * keep - m[row][j] * remove)]);
                    }
                }

                pivots.Add(col);
                row++;
            }

            foreach (int free in Enumerable.Range(0, width).Except(pivots))
            {
                var multiple = One;
                for (int r = 0; r < pivots.Count; r++)
                {
                    if (!m[r][free].IsZero)
                    {
                        multiple = Divide(multiple, Gcd(multiple, m[r][pivots[r]])) * m[r][pivots[r]];
                    }
                }

                var w = new MPoly[width];
                Array.Fill(w, Zero);
                w[free] = multiple;
                for (int r = 0; r < pivots.Count; r++)
                {
                    w[pivots[r]] = -(m[r][free] * Divide(multiple, m[r][pivots[r]]));
                }

                if (w.Skip(firstWanted).Any(x => !x.IsZero))
                {
                    return Primitive(w);
                }
            }

            return null;
        }

        private MPoly[] Primitive(MPoly[] row)
        {
            if (row.Any(x => x.Terms.Count > MaxTerms))
            {
                throw new SizeExceededException();
            }

            var g = row.Aggregate(Zero, Gcd);
            if (g.IsZero)
            {
                return row;
            }

            var lead = row.First(x => !x.IsZero).LeadingCoefficient;
            var divisor = g * Number(lead);
            return [.. row.Select(x => Divide(x, divisor))];
        }

        private Expression ToExpression(MPoly[] p)
        {
            Expression? total = null;
            for (int i = p.Length - 1; i >= 0; i--)
            {
                if (p[i].IsZero)
                {
                    continue;
                }

                var c = HasParameters ? p[i].ToExpression() : p[i].ToUnivariate(0).ToExpression(_bound);
                var term = i == 0 ? c : c * (i == 1 ? _index : Expression.Pow(_index, i));
                total = total is null ? term : total + term;
            }

            return total ?? Expression.Constant(Rational.Zero);
        }
    }
}
