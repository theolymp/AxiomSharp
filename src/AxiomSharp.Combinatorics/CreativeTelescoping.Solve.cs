using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Poly = AxiomSharp.Core.Algebra.Polynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Combinatorics;

public static partial class FiniteSums
{
    // Gosper's algorithm over Q(n) with the unknown coefficients of the recurrence in the right-hand side.
    // A polynomial in k with coefficients in Q[n] is a Poly[] indexed by the degree in k.
    private static partial class Telescoping
    {
        private const int MaxArgument = 12;
        private const int MaxShift = 30;
        private const int MaxPower = 12;
        private const int MaxPolynomialDegree = 30;
        private const int MaxSolutionDegree = 30;
        private const int MaxGosperDegree = 100;
        private const int MaxCheckedBelow = 50;

        // the argument A n + B k + C of a factorial
        internal readonly record struct Form(int A, int B, int C);

        // Polynomial * X^k * Y^n * prod Up! / prod Down!
        internal sealed record Term(Poly[] Polynomial, Rational X, Rational Y, SortedList<(int, int, int), int> Up,
            SortedList<(int, int, int), int> Down);

        internal sealed record Result(SumRecurrence Recurrence, Term Term, int Start);

        private static Poly Zero => AxiomSharp.Core.Algebra.Polynomial.Of(Rational.Zero);

        private static Poly Number(Rational r) => AxiomSharp.Core.Algebra.Polynomial.Of(r);

        private static Poly[] Scalar(Rational r) => Trim([Number(r)]);

        private static Poly[] Trim(Poly[] p)
        {
            int length = p.Length;
            while (length > 0 && p[length - 1].IsZero)
            {
                length--;
            }

            return length == p.Length ? p : p[..length];
        }

        private static Poly[] Add(Poly[] a, Poly[] b)
            => Trim([.. Enumerable.Range(0, Math.Max(a.Length, b.Length))
                .Select(i => i >= a.Length ? b[i] : i >= b.Length ? a[i] : a[i] + b[i])]);

        private static Poly[] Scale(Poly[] a, Poly s) => Trim([.. a.Select(x => x * s)]);

        private static Poly[] Multiply(Poly[] a, Poly[] b)
        {
            if (a.Length == 0 || b.Length == 0)
            {
                return [];
            }

            var r = new Poly[a.Length + b.Length - 1];
            Array.Fill(r, Zero);
            for (int i = 0; i < a.Length; i++)
            {
                for (int j = 0; j < b.Length; j++)
                {
                    r[i + j] += a[i] * b[j];
                }
            }

            return Trim(r);
        }

        // p(n, k + h)
        private static Poly[] ShiftK(Poly[] p, int h)
        {
            Poly[] result = [], power = Scalar(Rational.One);
            Poly[] step = [Number(h), Number(Rational.One)];
            foreach (var c in p)
            {
                result = Add(result, Scale(power, c));
                power = Multiply(power, step);
            }

            return result;
        }

        // p(n + h, k)
        private static Poly[] ShiftN(Poly[] p, int h)
        {
            var shift = AxiomSharp.Core.Algebra.Polynomial.Of(h, Rational.One);
            return [.. p.Select(c => c.Compose(shift))];
        }

        // s n + t + k
        private static Poly[] Monic(Rational s, Rational t) => [AxiomSharp.Core.Algebra.Polynomial.Of(t, s), Number(Rational.One)];

        private static Poly[] Linear(int a, int b, int c) => Trim([AxiomSharp.Core.Algebra.Polynomial.Of(c, a), Number(b)]);

        // ---- reading the summand

        private static Term Plain(Poly[] p) => new(p, Rational.One, Rational.One, [], []);

        internal static Term? Read(Expression e, string k, string n)
        {
            if (e is ConstantExpression c)
            {
                return Plain(Scalar(c.Value));
            }

            Term? Sub(Expression x) => Read(x, k, n);
            switch (e)
            {
                case VariableExpression v when v.Name == k:
                    return Plain([Zero, Number(Rational.One)]);
                case VariableExpression v when v.Name == n:
                    return Plain([AxiomSharp.Core.Algebra.Polynomial.X]);
                case NegateExpression negate:
                    return Sub(negate.Operand) is { } o ? o with { Polynomial = Scale(o.Polynomial, Number(-Rational.One)) } : null;
                case AddExpression add:
                    return Sum(Sub(add.Left), Sub(add.Right), Rational.One);
                case SubtractExpression sub:
                    return Sum(Sub(sub.Left), Sub(sub.Right), -Rational.One);
                case MultiplyExpression mul:
                    return Times(Sub(mul.Left), Sub(mul.Right));
                case DivideExpression div:
                    return Times(Sub(div.Left), Reciprocal(div.Right, k, n));
                case FunctionExpression { FunctionName: "factorial" } fact:
                    if (Affine(fact.Argument, k, n) is not { } a)
                    {
                        return null;
                    }

                    var factorial = Plain(Scalar(Rational.One));
                    factorial.Up.Add((a.A, a.B, a.C), 1);
                    return factorial;
                case PowerExpression power:
                    if (Affine(power.Exponent, k, n) is not { } x)
                    {
                        return null;
                    }

                    if (x is { A: 0, B: 0 })
                    {
                        return Math.Abs(x.C) > MaxPower ? null
                            : Raise(x.C < 0 ? Reciprocal(power.Base, k, n) : Sub(power.Base), Math.Abs(x.C));
                    }

                    return power.Base.GetVariables().Count == 0 && power.Base.Simplify() is ConstantExpression { Value: { IsZero: false } q }
                        ? new Term(Scalar(Rational.Pow(q, x.C)), Rational.Pow(q, x.B), Rational.Pow(q, x.A), [], [])
                        : null;
                default:
                    return null;
            }
        }

        private static Term? Reciprocal(Expression e, string k, string n)
        {
            switch (e)
            {
                case MultiplyExpression mul:
                    return Times(Reciprocal(mul.Left, k, n), Reciprocal(mul.Right, k, n));
                case DivideExpression div:
                    return Times(Reciprocal(div.Left, k, n), Read(div.Right, k, n));
                case PowerExpression power when Affine(power.Exponent, k, n) is { A: 0, B: 0, C: var m }:
                    return Math.Abs(m) > MaxPower ? null
                        : Raise(m < 0 ? Read(power.Base, k, n) : Reciprocal(power.Base, k, n), Math.Abs(m));
            }

            if (Read(e, k, n) is not { } t)
            {
                return null;
            }

            var p = t.Polynomial;
            var factorialFree = t.Up.Count == 0 && t.Down.Count == 0;
            if (factorialFree && p.Length > 0 && p.Length <= 2 && p[0].Degree <= 1 && (p.Length == 1 || p[1].Degree <= 0)
                && (p.Length == 2 || p[0].Degree == 1))
            {
                // 1/(a n + b k + c) = (a n + b k + c - 1)! / (a n + b k + c)!
                var (a, b, c) = (p[0][1], p.Length == 2 ? p[1][0] : Rational.Zero, p[0][0]);
                if (!Small(a) || !Small(b) || !Small(c))
                {
                    return null;
                }

                var result = new Term(Scalar(Rational.One), Rational.One / t.X, Rational.One / t.Y, [], []);
                result.Up.Add(((int)a.Numerator, (int)b.Numerator, (int)c.Numerator - 1), 1);
                result.Down.Add(((int)a.Numerator, (int)b.Numerator, (int)c.Numerator), 1);
                return result;
            }

            if (p.Length != 1 || p[0].Degree > 0)
            {
                return null;
            }

            return new Term(Scalar(Rational.One / p[0][0]), Rational.One / t.X, Rational.One / t.Y,
                new SortedList<(int, int, int), int>(t.Down), new SortedList<(int, int, int), int>(t.Up));

            static bool Small(Rational r) => r.IsInteger && Rational.Abs(r) <= MaxArgument;
        }

        private static Form? Affine(Expression e, string k, string n)
        {
            if (Read(e, k, n) is not { Up.Count: 0, Down.Count: 0, Polynomial: var p } t || t.X != Rational.One || t.Y != Rational.One
                || p.Length > 2 || (p.Length > 0 && p[0].Degree > 1) || (p.Length > 1 && p[1].Degree > 0))
            {
                return null;
            }

            var a = p.Length > 0 ? p[0][1] : Rational.Zero;
            var b = p.Length > 1 ? p[1][0] : Rational.Zero;
            var c = p.Length > 0 ? p[0][0] : Rational.Zero;
            return a.IsInteger && b.IsInteger && c.IsInteger && Rational.Abs(a) <= MaxArgument && Rational.Abs(b) <= MaxArgument
                && Rational.Abs(c) <= MaxShift
                ? new Form((int)a.Numerator, (int)b.Numerator, (int)c.Numerator)
                : null;
        }

        private static Term? Sum(Term? a, Term? b, Rational sign)
            => a is null || b is null || a.X != b.X || a.Y != b.Y || !a.Up.SequenceEqual(b.Up) || !a.Down.SequenceEqual(b.Down)
                ? null
                : a with { Polynomial = Add(a.Polynomial, Scale(b.Polynomial, Number(sign))) };

        // numerator and denominator factorials never cancel: that would change the term outside its support
        private static Term? Times(Term? a, Term? b)
        {
            if (a is null || b is null || a.Polynomial.Length + b.Polynomial.Length > MaxPolynomialDegree
                || a.Polynomial.Concat(b.Polynomial).Any(c => c.Degree > MaxPolynomialDegree / 2))
            {
                return null;
            }

            return new Term(Multiply(a.Polynomial, b.Polynomial), a.X * b.X, a.Y * b.Y, Join(a.Up, b.Up), Join(a.Down, b.Down));

            static SortedList<(int, int, int), int> Join(SortedList<(int, int, int), int> x, SortedList<(int, int, int), int> y)
            {
                var r = new SortedList<(int, int, int), int>(x);
                foreach (var (key, e) in y)
                {
                    r[key] = r.GetValueOrDefault(key) + e;
                }

                return r;
            }
        }

        private static Term? Raise(Term? t, int m)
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

        private static List<Form> Forms(SortedList<(int A, int B, int C), int> factorials)
            => [.. factorials.SelectMany(f => Enumerable.Repeat(new Form(f.Key.A, f.Key.B, f.Key.C), f.Value))];

        // the smallest n0 >= 0 from which d >= 0 implies g >= 0, proved by g = m d + alpha n + beta with m, alpha >= 0
        private static int? Implies(Form d, Form g)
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
            bool Assign(int g, bool[] seen)
            {
                for (int d = 0; d < down.Count; d++)
                {
                    if (!seen[d] && down[d].B != 0 && Implies(down[d], needy[g]) is not null)
                    {
                        seen[d] = true;
                        if (owner[d] < 0 || Assign(owner[d], seen))
                        {
                            owner[d] = g;
                            return true;
                        }
                    }
                }

                return false;
            }

            // later denominators stay unmatched preferably, so that equal factorials split into matched and unmatched ones
            for (int g = 0; g < needy.Count; g++)
            {
                if (!Assign(g, new bool[down.Count]))
                {
                    return null;
                }
            }

            var spare = down.Where((d, i) => owner[i] < 0 && d.B != 0).ToList();
            for (int i = 0; i < down.Count; i++)
            {
                if (down[i].B == 0)
                {
                    continue;
                }

                if (owner[i] >= 0)
                {
                    start = Math.Max(start, Implies(down[i], needy[owner[i]])!.Value);
                }

                // spare >= 0 implies down[i] >= 0
                var witness = spare.Select(s => Implies(s, down[i])).Where(x => x is not null).Min();
                if (witness is null)
                {
                    return null;
                }

                start = Math.Max(start, witness.Value);
            }

            return start;
        }

        // the range of k outside which the term vanishes
        internal static (int Low, int High) Support(Term term, int n)
        {
            int low = int.MinValue, high = int.MaxValue;
            foreach (var (a, b, c) in term.Down.Keys)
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

        internal static Rational SumAt(Term term, int n)
        {
            var (low, high) = Support(term, n);
            var total = Rational.Zero;
            for (int k = low; k <= high; k++)
            {
                var value = Rational.Zero;
                for (int i = term.Polynomial.Length - 1; i >= 0; i--)
                {
                    value = value * k + term.Polynomial[i].Evaluate(n);
                }

                if (value.IsZero)
                {
                    continue;
                }

                value *= Rational.Pow(term.X, k) * Rational.Pow(term.Y, n);
                foreach (var ((a, b, c), e) in term.Up)
                {
                    value *= Rational.Pow(new Rational(Combinatorics.Factorial(a * n + b * k + c)), e);
                }

                foreach (var ((a, b, c), e) in term.Down)
                {
                    value /= Rational.Pow(new Rational(Combinatorics.Factorial(a * n + b * k + c)), e);
                }

                total += value;
            }

            return total;
        }

        // ---- parametrised Gosper

        internal static Result? Find(Term term, VariableExpression index, VariableExpression bound, int maxOrder)
        {
            if (term.Polynomial.Length == 0 || NaturalFrom(term) is not { } start || start > MaxCheckedBelow)
            {
                return null;
            }

            for (int order = 1; order <= maxOrder; order++)
            {
                if (Solve(term, order, start, index, bound) is { } recurrence)
                {
                    return new Result(recurrence, term, start);
                }
            }

            return null;
        }

        private static SumRecurrence? Solve(Term term, int order, int start, VariableExpression index, VariableExpression bound)
        {
            // F(n+j, k) = H(n, k) p_j(k) with a common hypergeometric H and polynomials p_j
            var shifted = new Poly[order + 1][];
            for (int j = 0; j <= order; j++)
            {
                shifted[j] = Scale(ShiftN(term.Polynomial, j), Number(Rational.Pow(term.Y, j)));
            }

            // the factors of H(k+1)/H(k), each written as k + s n + t, and the constant in front
            var top = new List<(Rational S, Rational T)>();
            var bottom = new List<(Rational S, Rational T)>();
            var z = term.X;
            foreach (var (numerator, factorials) in new[] { (true, term.Up), (false, term.Down) })
            {
                foreach (var ((a, b, c), e) in factorials)
                {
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
                                shifted[j] = Multiply(shifted[j], Linear(a, b, c + i));
                            }
                        }
                    }

                    // (u + b)! / u! with u = a n + b k + c + offset
                    for (int i = Math.Min(b, 0) + 1; i <= Math.Max(b, 0); i++)
                    {
                        var target = (b > 0) == numerator ? top : bottom;
                        for (int m = 0; m < e; m++)
                        {
                            target.Add((new Rational(a, b), new Rational(c + offset + i, b)));
                            z *= (b > 0) == numerator ? b : new Rational(1, b);
                        }
                    }
                }
            }

            var u = Product(top, z);
            var v = Product(bottom, Rational.One);

            // H(k+1)/H(k) = a(k) c(k+1) / (b(k) c(k)) with gcd(a(k), b(k+h)) = 1 for all integers h >= 0
            var c0 = Scalar(Rational.One);
            var pairs = from x in top.Distinct()
                        from y in bottom.Distinct()
                        where x.S == y.S && (x.T - y.T).IsInteger && x.T >= y.T && x.T - y.T <= MaxGosperDegree
                        orderby x.T - y.T
                        select (A: x, B: y);
            foreach (var (x, y) in pairs.ToList())
            {
                while (top.Contains(x) && bottom.Contains(y))
                {
                    top.Remove(x);
                    bottom.Remove(y);
                    int h = (int)(x.T - y.T).Numerator;
                    if (c0.Length + h > MaxGosperDegree)
                    {
                        return null;
                    }

                    for (int i = 1; i <= h; i++)
                    {
                        c0 = Multiply(c0, Monic(x.S, x.T - i));
                    }
                }
            }

            var a0 = Product(top, z);
            var b0 = Product(bottom, Rational.One);
            var previous = ShiftK(b0, -1);
            var right = shifted.Select(p => Multiply(c0, p)).ToArray();

            // a(k) x(k+1) - b(k-1) x(k) = c(k) sum_j c_j p_j(k)
            int rhs = right.Max(p => p.Length) - 1;
            int da = a0.Length - 1, db = previous.Length - 1;
            int degree;
            if (da != db || a0[da][0] != previous[db][0])
            {
                degree = rhs - Math.Max(da, db);
            }
            else
            {
                degree = rhs - da + 1;
                if (da > 0)
                {
                    var other = (previous[da - 1] - a0[da - 1]).Scale(Rational.One / a0[da][0]);
                    if (other.Degree <= 0 && other[0].IsInteger && other[0] >= 0 && other[0] <= MaxSolutionDegree)
                    {
                        degree = Math.Max(degree, (int)other[0].Numerator);
                    }
                }
            }

            if (degree < 0 || degree > MaxSolutionDegree)
            {
                return null;
            }

            var columns = new List<Poly[]>();
            var power = Scalar(Rational.One);
            for (int i = 0; i <= degree; i++)
            {
                columns.Add(Add(Multiply(a0, ShiftK(power, 1)), Scale(Multiply(previous, power), Number(-Rational.One))));
                power = Multiply(power, [Zero, Number(Rational.One)]);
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
            Poly[] combined = [];
            for (int j = 0; j < coefficients.Count; j++)
            {
                combined = Add(combined, Scale(right[j], coefficients[j]));
            }

            if (!Same(left, combined) || !Same(Multiply(Multiply(a0, ShiftK(c0, 1)), v), Multiply(Multiply(u, b0), c0)))
            {
                return null;
            }

            // common factors of the coefficients; what the solution does not share becomes a denominator of the certificate
            var common = coefficients.Aggregate(Zero, Gcd);
            coefficients = [.. coefficients.Select(p => p / common)];
            var shared = solution.Aggregate(common, Gcd);
            var denominator = common / shared;
            solution = [.. solution.Select(p => p / shared)];

            var numbers = coefficients.SelectMany(p => Enumerable.Range(0, p.Degree + 1).Select(i => p[i])).Where(r => !r.IsZero).ToList();
            var lcm = numbers.Aggregate(BigInteger.One, (m, r) => m / BigInteger.GreatestCommonDivisor(m, r.Denominator) * r.Denominator);
            var gcd = numbers.Aggregate(BigInteger.Zero, (g, r) => BigInteger.GreatestCommonDivisor(g, r.Numerator * (lcm / r.Denominator)));
            var scale = new Rational(lcm, gcd);
            if (coefficients[^1].LeadingCoefficient < 0)
            {
                scale = -scale;
            }

            coefficients = [.. coefficients.Select(p => p.Scale(scale))];
            solution = [.. solution.Select(p => p.Scale(scale))];

            // where the denominator vanishes the derivation says nothing: check those n directly
            int validFrom = start;
            var roots = denominator.Degree > 0
                ? denominator.RationalRoots().Where(r => r.IsInteger && r >= start).ToList()
                : [];
            if (roots.Count > 0)
            {
                var largest = roots.Max();
                if (largest > 1000)
                {
                    return null;
                }

                validFrom = (int)largest.Numerator + 1;
                if (validFrom - start <= MaxCheckedBelow)
                {
                    while (validFrom > start && Holds(term, coefficients, validFrom - 1))
                    {
                        validFrom--;
                    }
                }
            }

            // R = b(k-1) x(k) / (w(n) c(k) p_0(k))
            var certificateTop = Multiply(previous, solution);
            var certificateBottom = Scale(right[0], denominator);
            var certificate = ToExpression(certificateTop, index, bound) / ToExpression(certificateBottom, index, bound);
            return new SumRecurrence(coefficients, certificate, bound, index, validFrom);
        }

        private static bool Holds(Term term, List<Poly> coefficients, int n)
        {
            var total = Rational.Zero;
            for (int j = 0; j < coefficients.Count; j++)
            {
                total += coefficients[j].Evaluate(n) * SumAt(term, n + j);
            }

            return total.IsZero;
        }

        private static Poly[] Product(List<(Rational S, Rational T)> factors, Rational constant)
            => factors.Aggregate(Scalar(constant), (p, f) => Multiply(p, Monic(f.S, f.T)));

        private static bool Same(Poly[] a, Poly[] b) => a.Length == b.Length && a.Zip(b).All(x => x.First == x.Second);

        private static Poly Gcd(Poly a, Poly b)
            => a.IsZero ? b.IsZero ? b : b.MakeMonic() : b.IsZero ? a.MakeMonic() : PolyMath.Gcd(a, b);

        // A vector w with columns * w = 0 whose entries from index firstWanted on are not all zero, by fraction-free
        // Gauss-Jordan elimination over Q[n].
        private static Poly[]? NullVector(List<Poly[]> columns, int firstWanted)
        {
            int width = columns.Count;
            int height = columns.Max(c => c.Length);
            var m = new Poly[height][];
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
                    if (!m[r][col].IsZero && (found < 0 || m[r][col].Degree < m[found][col].Degree))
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
                        var keep = m[row][col] / g;
                        var remove = m[r][col] / g;
                        m[r] = Primitive([.. m[r].Select((x, j) => x * keep - m[row][j] * remove)]);
                    }
                }

                pivots.Add(col);
                row++;
            }

            foreach (int free in Enumerable.Range(0, width).Except(pivots))
            {
                var multiple = Number(Rational.One);
                for (int r = 0; r < pivots.Count; r++)
                {
                    if (!m[r][free].IsZero)
                    {
                        multiple = multiple / Gcd(multiple, m[r][pivots[r]]) * m[r][pivots[r]];
                    }
                }

                var w = new Poly[width];
                Array.Fill(w, Zero);
                w[free] = multiple;
                for (int r = 0; r < pivots.Count; r++)
                {
                    w[pivots[r]] = -(m[r][free] * (multiple / m[r][pivots[r]]));
                }

                if (w.Skip(firstWanted).Any(x => !x.IsZero))
                {
                    return Primitive(w);
                }
            }

            return null;
        }

        private static Poly[] Primitive(Poly[] row)
        {
            var g = row.Aggregate(Zero, Gcd);
            if (g.IsZero)
            {
                return row;
            }

            var lead = row.First(x => !x.IsZero).LeadingCoefficient;
            var divisor = g.Scale(lead);
            return [.. row.Select(x => x / divisor)];
        }

        private static Expression ToExpression(Poly[] p, VariableExpression k, VariableExpression n)
        {
            Expression? total = null;
            for (int i = p.Length - 1; i >= 0; i--)
            {
                if (p[i].IsZero)
                {
                    continue;
                }

                var c = p[i].ToExpression(n);
                var term = i == 0 ? c : c * (i == 1 ? k : Expression.Pow(k, i));
                total = total is null ? term : total + term;
            }

            return total ?? Expression.Constant(Rational.Zero);
        }
    }
}
