using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Poly = AxiomSharp.Core.Algebra.Polynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Combinatorics;

public static partial class FiniteSums
{
    private const int MaxBinomialDegree = 30;
    private const int MaxSkippedTerms = 50;

    // definite sums: the summand has factorials that contain both the index and the upper bound
    private static bool HasMixedFactorial(Expression e, string index, string bound)
        => (e is FunctionExpression { FunctionName: "factorial" } f && f.Argument.GetVariables() is var v
                && v.Contains(index) && v.Contains(bound))
            || e.GetChildren().Any(c => HasMixedFactorial(c, index, bound));

    // the largest a of a factor 1/(k+a) of the weight
    private const int MaxWeightShift = 10;

    // Sum_k c p(k)/d(k) n!^e0 (k!)^e1 ((n-k)!)^e2 ((n+k)!)^e3 x^k y^(n-k), with c, x, y free of k and d a monic product
    // of distinct factors k+a with 1 <= a <= MaxWeightShift
    private sealed record BinomialTerm(Expression? Coefficient, Poly Num, Poly Den, int FactorialN, int FactorialK,
        int FactorialRest, int FactorialSum, Expression? X, Expression? Y);

    private sealed class BinomialReader(VariableExpression index, VariableExpression bound)
    {
        private static Poly One => Polynomial.Of(Rational.One);

        private static BinomialTerm Plain(Poly num, Expression? coefficient = null)
            => new(coefficient, num, One, 0, 0, 0, 0, null, null);

        private bool Depends(Expression e) => e.GetVariables().Contains(index.Name);

        public List<BinomialTerm>? Read(Expression e)
        {
            if (e is ConstantExpression c)
            {
                return [Plain(Polynomial.Of(c.Value))];
            }

            if (e is FunctionExpression { FunctionName: "factorial" } factorial)
            {
                return ReadFactorial(factorial.Argument, e);
            }

            if (!Depends(e) && e is not (MultiplyExpression or DivideExpression or PowerExpression or NegateExpression))
            {
                return [Plain(One, e)];
            }

            switch (e)
            {
                case VariableExpression:
                    return Depends(e) ? [Plain(Polynomial.X)] : [Plain(One, e)];
                case NegateExpression negate:
                    return Read(negate.Operand) is { } o ? [.. o.Select(t => t with { Num = -t.Num })] : null;
                case AddExpression add:
                    return Read(add.Left) is { } a1 && Read(add.Right) is { } a2 ? Merge([.. a1, .. a2]) : null;
                case SubtractExpression sub:
                    return Read(sub.Left) is { } s1 && Read(sub.Right) is { } s2
                        ? Merge([.. s1, .. s2.Select(t => t with { Num = -t.Num })]) : null;
                case MultiplyExpression mul:
                    return Read(mul.Left) is { } m1 && Read(mul.Right) is { } m2 ? Times(m1, m2) : null;
                case DivideExpression div:
                    return Read(div.Left) is { } d1 && Read(div.Right) is { } d2 && Invert(d2) is { } inverse ? Times(d1, inverse) : null;
                case PowerExpression power:
                    return ReadPower(power);
                default:
                    return null;
            }
        }

        // a k + b n + c with integers a, b, c
        private (int A, int B, int C)? Linear(Expression e)
        {
            switch (e)
            {
                case ConstantExpression { Value: { IsInteger: true } v } when Rational.Abs(v) <= 100:
                    return (0, 0, (int)v.Numerator);
                case VariableExpression v when v.Name == index.Name:
                    return (1, 0, 0);
                case VariableExpression v when v.Name == bound.Name:
                    return (0, 1, 0);
                case NegateExpression negate:
                    return Linear(negate.Operand) is { } o ? (-o.A, -o.B, -o.C) : null;
                case AddExpression add:
                    return Linear(add.Left) is { } a && Linear(add.Right) is { } b ? (a.A + b.A, a.B + b.B, a.C + b.C) : null;
                case SubtractExpression sub:
                    return Linear(sub.Left) is { } x && Linear(sub.Right) is { } y ? (x.A - y.A, x.B - y.B, x.C - y.C) : null;
                case MultiplyExpression mul when Linear(mul.Left) is { } l && Linear(mul.Right) is { } r:
                    if (l is { A: 0, B: 0 })
                    {
                        return (l.C * r.A, l.C * r.B, l.C * r.C);
                    }

                    return r is { A: 0, B: 0 } ? (r.C * l.A, r.C * l.B, r.C * l.C) : null;
                default:
                    return null;
            }
        }

        private List<BinomialTerm>? ReadFactorial(Expression argument, Expression whole)
        {
            switch (Linear(argument))
            {
                case { A: 1, B: 0, C: >= 0 and <= 5 } k:
                    return [Plain(Rising(Polynomial.X, k.C)) with { FactorialK = 1 }];
                case { A: -1, B: 1, C: 0 }:
                    return [Plain(One) with { FactorialRest = 1 }];
                case { A: 1, B: 1, C: 0 }:
                    return [Plain(One) with { FactorialSum = 1 }];
                case { A: 0, B: 1, C: >= 0 and <= 5 } m:
                    Expression? rest = null;
                    for (int i = 1; i <= m.C; i++)
                    {
                        rest = rest is null ? bound + i : rest * (bound + i);
                    }

                    return [Plain(One, rest) with { FactorialN = 1 }];
                default:
                    return Depends(argument) ? null : [Plain(One, whole)];
            }
        }

        // (x+1)(x+2)...(x+count)
        private static Poly Rising(Poly x, int count)
        {
            var product = One;
            for (int i = 1; i <= count; i++)
            {
                product *= x + Polynomial.Of(new Rational(i));
            }

            return product;
        }

        private List<BinomialTerm>? ReadPower(PowerExpression power)
        {
            if (Linear(power.Exponent) is { A: 0, B: 0 } constant)
            {
                int m = constant.C;
                if (Math.Abs(m) > MaxBinomialDegree || Read(power.Base) is not { } b)
                {
                    return null;
                }

                if (m < 0)
                {
                    if (Invert(b) is not { } inverse)
                    {
                        return null;
                    }

                    b = inverse;
                }

                List<BinomialTerm>? result = [Plain(One)];
                for (int i = 0; i < Math.Abs(m) && result is not null; i++)
                {
                    result = Times(result, b);
                }

                return result;
            }

            if (Depends(power.Base))
            {
                return null;
            }

            if (Linear(power.Exponent) is not { } exponent)
            {
                return Depends(power.Exponent) ? null : [Plain(One, power)];
            }

            var q = power.Base.Simplify();
            var (a, bn, c) = exponent;
            var coefficient = c == 0 ? null : Raise(q, c);
            if (a != 0 && bn == -a)
            {
                // q^(a (n-k) + c) with a = bn
                return [Plain(One, coefficient) with { Y = Raise(q, bn) }];
            }

            if (bn != 0)
            {
                var overall = Expression.Pow(q, bn == 1 ? bound : bn * bound);
                coefficient = coefficient is null ? overall : coefficient * overall;
            }

            return [Plain(One, coefficient) with { X = a == 0 ? null : Raise(q, a) }];
        }

        private static Expression Raise(Expression q, int e)
            => q is ConstantExpression { Value: var z } ? Expression.Constant(Rational.Pow(z, e))
                : e == 1 ? q : Expression.Pow(q, e);

        private static List<BinomialTerm>? Invert(List<BinomialTerm> terms)
        {
            if (terms.Count != 1 || terms[0].Num.IsZero || terms[0].Den.Degree > 0)
            {
                return null;
            }

            var t = terms[0];
            var lead = t.Num.LeadingCoefficient;
            var den = t.Num.Scale(Rational.One / lead);
            if (!IsWeight(den))
            {
                return null;
            }

            var num = Polynomial.Of(Rational.One / (lead * t.Den[0]));

            static Expression? Reciprocal(Expression? e)
                => e is null ? null : (Expression.Constant(Rational.One) / e).Simplify();

            return
            [
                new BinomialTerm(Reciprocal(t.Coefficient), num, den, -t.FactorialN, -t.FactorialK, -t.FactorialRest,
                    -t.FactorialSum, Reciprocal(t.X), Reciprocal(t.Y)),
            ];
        }

        // a monic product of distinct factors k+a with 1 <= a <= MaxWeightShift
        private static bool IsWeight(Poly monic)
        {
            var rest = monic;
            for (int a = 1; a <= MaxWeightShift && rest.Degree > 0; a++)
            {
                if (rest.Evaluate(new Rational(-a)).IsZero)
                {
                    rest /= Polynomial.Of(new Rational(a), Rational.One);
                }
            }

            return rest.Degree == 0;
        }

        private static Expression? Product(Expression? a, Expression? b)
            => a is null ? b : b is null ? a : (a * b).Simplify();

        private static List<BinomialTerm>? Times(List<BinomialTerm> left, List<BinomialTerm> right)
        {
            if (left.Count * right.Count > MaxAtoms)
            {
                return null;
            }

            var result = new List<BinomialTerm>();
            foreach (var x in left)
            {
                foreach (var y in right)
                {
                    var num = x.Num * y.Num;
                    var den = x.Den * y.Den;

                    // factors of the denominator cancel
                    for (int i = 1; i <= MaxWeightShift && !num.IsZero; i++)
                    {
                        var factor = Polynomial.Of(new Rational(i), Rational.One);
                        while (den.Evaluate(new Rational(-i)).IsZero && num.Evaluate(new Rational(-i)).IsZero)
                        {
                            num /= factor;
                            den /= factor;
                        }
                    }

                    // a repeated factor would need harmonic numbers
                    if (!IsWeight(den))
                    {
                        return null;
                    }

                    if (num.Degree > MaxBinomialDegree)
                    {
                        return null;
                    }

                    result.Add(new BinomialTerm(Product(x.Coefficient, y.Coefficient), num, den,
                        x.FactorialN + y.FactorialN, x.FactorialK + y.FactorialK, x.FactorialRest + y.FactorialRest,
                        x.FactorialSum + y.FactorialSum, Product(x.X, y.X), Product(x.Y, y.Y)));
                }
            }

            return Merge(result);
        }

        private static List<BinomialTerm> Merge(List<BinomialTerm> terms)
        {
            var result = new List<BinomialTerm>();
            foreach (var t in terms)
            {
                int i = result.FindIndex(r => r with { Num = t.Num } == t);
                if (i < 0)
                {
                    result.Add(t);
                }
                else
                {
                    result[i] = t with { Num = result[i].Num + t.Num };
                }
            }

            result.RemoveAll(r => r.Num.IsZero);
            return result;
        }
    }

    private static partial class Summation
    {
        // Sums over binomial coefficients, from the identities
        //   sum_k (k)_j C(n,k) x^k y^(n-k) = (n)_j x^j (x+y)^(n-j),   sum_k (k)_j C(n,k)^2 = (n)_j C(2n-j, n)
        //   and   sum_k (k)_j C(n+k,k) = (n+j)!/n! C(2n+1, n+j+1),
        // where (k)_j = k (k-1) ... (k-j+1) and p(k) = sum_j (Delta^j p)(0)/j! (k)_j.
        public static ClosedSum? Binomial(Expression f, VariableExpression k, VariableExpression n, int from)
        {
            if (from < 0 || from > MaxSkippedTerms)
            {
                return null;
            }

            List<BinomialTerm>? terms;
            using (Steps.Suppress())
            {
                terms = new BinomialReader(k, n).Read(f);
            }

            if (terms is null)
            {
                return null;
            }

            int validFrom = Math.Max(from - 1, 0);
            var parts = new List<Expression>();
            foreach (var t in terms)
            {
                int e = -t.FactorialK;
                // C(n+k,k) has no factorial (n-k)!
                bool rising = e == 1 && t.FactorialRest == 0 && t.FactorialSum == 1;
                if ((!rising && (e is not (1 or 2) || t.FactorialRest != -e || t.FactorialSum != 0))
                    || IsZero(t.X) || IsZero(t.Y))
                {
                    return null;
                }

                if (t.Num.IsZero)
                {
                    continue;
                }

                var sum = rising ? Rising(t, n, ref validFrom) : e == 1 ? Linear(t, n, ref validFrom) : Squared(t, n);
                if (sum is null)
                {
                    return null;
                }

                // the terms below the lower bound
                for (int i = 0; i < from; i++)
                {
                    var weight = t.Num.Evaluate(i) / t.Den.Evaluate(i) / Rational.Pow(new Rational(Combinatorics.Factorial(i)), e);
                    if (weight.IsZero)
                    {
                        continue;
                    }

                    // k!^(-e) times n!/(n-k)! to the power e, or (n+k)!/n!
                    var falling = (rising ? Ascending(i) : Falling(i).Pow(e)).Scale(weight);
                    var term = falling.ToExpression(n);
                    if (t.X is not null && i > 0)
                    {
                        term *= Expression.Pow(t.X, i);
                    }

                    if (t.Y is not null)
                    {
                        term *= Expression.Pow(t.Y, i == 0 ? n : n - i);
                    }

                    sum -= term;
                }

                // what is left of n! after writing n!/(k! (n-k)!) as a binomial coefficient
                int left = t.FactorialN + (rising ? 1 : -e);
                if (left != 0)
                {
                    RegisterFactorial();
                    var factorial = Expression.Function("factorial", n);
                    var power = Math.Abs(left) == 1 ? factorial : Expression.Pow(factorial, Math.Abs(left));
                    sum = left > 0 ? sum * power : sum / power;
                }

                parts.Add(With(t.Coefficient, sum));
            }

            using (Steps.Suppress())
            {
                var value = Total(parts).Simplify();
                Steps.Add("Sum over the binomial coefficients with the binomial theorem, Vandermonde's and the upper summation identity", value,
                    rule: "binomial sum");
                return new ClosedSum(value, n, from, validFrom, []);
            }
        }

        private static bool IsZero(Expression? e) => e is ConstantExpression { Value.IsZero: true };

        // n (n-1) ... (n-j+1)
        private static Poly Falling(int j)
        {
            var product = Polynomial.Of(Rational.One);
            for (int i = 0; i < j; i++)
            {
                product *= Polynomial.Of(-i, Rational.One);
            }

            return product;
        }

        // (Delta^j p)(0) / j!
        private static List<Rational> FallingCoefficients(Poly p)
        {
            var result = new List<Rational>();
            var factorial = Rational.One;
            var differences = Differences(p);
            for (int j = 0; j < differences.Count; j++)
            {
                if (j > 0)
                {
                    factorial *= j;
                }

                result.Add(differences[j].Evaluate(0) / factorial);
            }

            return result;
        }

        // (n+1) (n+2) ... (n+j)
        private static Poly Ascending(int j)
        {
            var product = Polynomial.Of(Rational.One);
            for (int i = 1; i <= j; i++)
            {
                product *= Polynomial.Of(i, Rational.One);
            }

            return product;
        }

        // p/d = q + sum_j r_j / ((k+1)...(k+j)) with a polynomial q; remainders[j-1] = r_j
        private static (Poly Quotient, Rational[] Remainders) SplitWeight(Poly num, Poly den)
        {
            int size = 0;
            for (int a = 1; a <= MaxWeightShift; a++)
            {
                if (den.Evaluate(new Rational(-a)).IsZero)
                {
                    size = a;
                }
            }

            if (size == 0)
            {
                return (num, []);
            }

            var full = Ascending(size);
            var scaled = num * (full / den);
            var quotient = scaled / full;
            var rest = scaled - (quotient * full);
            var remainders = new Rational[size];
            for (int j = size; j >= 1; j--)
            {
                remainders[j - 1] = rest.Evaluate(new Rational(-j));
                rest = (rest - Polynomial.Of(remainders[j - 1])) / Polynomial.Of(new Rational(j), Rational.One);
            }

            return (quotient, remainders);
        }

        // sum_{k=0}^{n} p(k)/d(k) C(n,k) x^k y^(n-k)
        private static Expression? Linear(BinomialTerm t, VariableExpression n, ref int validFrom)
        {
            var x = t.X ?? Expression.Constant(Rational.One);
            var y = t.Y ?? Expression.Constant(Rational.One);
            var s = (x + y).Simplify();
            var (p, remainders) = SplitWeight(t.Num, t.Den);

            var parts = new List<Expression>();
            if (!p.IsZero)
            {
                var c = FallingCoefficients(p);
                int d = c.Count - 1;
                if (IsZero(s))
                {
                    // (n)_j 0^(n-j) vanishes for n > d
                    validFrom = Math.Max(validFrom, d + 1);
                }
                else
                {
                    Expression inner;
                    if (x is ConstantExpression { Value: var xv } && s is ConstantExpression { Value: var sv })
                    {
                        var polynomial = Polynomial.Of(Rational.Zero);
                        for (int j = 0; j <= d; j++)
                        {
                            polynomial += Falling(j).Scale(c[j] * Rational.Pow(xv, j) * Rational.Pow(sv, d - j));
                        }

                        inner = polynomial.ToExpression(n);
                    }
                    else
                    {
                        var sumParts = new List<Expression>();
                        for (int j = 0; j <= d; j++)
                        {
                            if (c[j].IsZero)
                            {
                                continue;
                            }

                            Expression part = Falling(j).Scale(c[j]).ToExpression(n);
                            if (j > 0)
                            {
                                part *= Expression.Pow(x, j);
                            }

                            if (d > j)
                            {
                                part *= Expression.Pow(s, d - j);
                            }

                            sumParts.Add(part);
                        }

                        inner = Total(sumParts);
                    }

                    var power = Expression.Pow(s, d == 0 ? n : n - d);
                    parts.Add(s is ConstantExpression { Value: var one } && one == Rational.One ? inner : power * inner);
                }
            }

            // C(n,k)/((k+1)...(k+j)) = C(n+j,k+j)/((n+1)...(n+j))
            for (int j = 1; j <= remainders.Length; j++)
            {
                if (remainders[j - 1].IsZero)
                {
                    continue;
                }

                Expression difference = IsZero(s) ? Expression.Constant(Rational.Zero) : Expression.Pow(s, n + j);
                var factorial = Rational.One;
                for (int i = 0; i < j; i++)
                {
                    if (i > 0)
                    {
                        factorial *= i;
                    }

                    // the terms C(n+j,i) x^i y^(n+j-i) missing from the binomial theorem
                    Expression missing = Expression.Pow(y, n + (j - i));
                    if (i > 0)
                    {
                        var choose = Polynomial.Of(Rational.One);
                        for (int m = 0; m < i; m++)
                        {
                            choose *= Polynomial.Of(j - m, Rational.One);
                        }

                        missing = choose.Scale(Rational.One / factorial).ToExpression(n) * Expression.Pow(x, i) * missing;
                    }

                    difference -= missing;
                }

                var den = j == 1 ? x * (n + 1) : Expression.Pow(x, j) * Ascending(j).ToExpression(n);
                parts.Add(Expression.Constant(remainders[j - 1]) * difference / den);
            }

            return Total(parts);
        }

        private static bool IsValue(Expression? e, int value)
            => e is null ? value == 1 : e is ConstantExpression { Value: var v } && v == value;

        // sum_{k=0}^{n} p(k)/(k+1) C(n+k,k)
        private static Expression? Rising(BinomialTerm t, VariableExpression n, ref int validFrom)
        {
            var (p, remainders) = SplitWeight(t.Num, t.Den);
            if (remainders.Length > 1 || !IsValue(t.Y, 1))
            {
                return null;
            }

            // sum_{k=0}^{n} C(n+k,k) / 2^k = 2^n
            if (t.X is ConstantExpression { Value: var half } && half == new Rational(1, 2))
            {
                return remainders.Length == 0 && p.Degree == 0
                    ? Expression.Constant(p[0]) * Expression.Pow(Expression.Constant(2), n)
                    : null;
            }

            if (!IsValue(t.X, 1))
            {
                return null;
            }

            RegisterFactorial();
            var twice = Expression.Function("factorial", 2 * n + 1);
            var once = Expression.Function("factorial", n);
            var parts = new List<Expression>();
            if (!p.IsZero)
            {
                // (n+j)!/n! C(2n+1, n+j+1) = (2n+1)!/n!^2 (n)_j/(n+j+1)
                var c = FallingCoefficients(p);
                var num = Polynomial.Of(Rational.Zero);
                var den = Polynomial.Of(Rational.One);
                for (int j = 0; j < c.Count; j++)
                {
                    if (c[j].IsZero)
                    {
                        continue;
                    }

                    var next = Polynomial.Of(j + 1, Rational.One);
                    num = (num * next) + (Falling(j).Scale(c[j]) * den);
                    den *= next;
                    var common = Gcd(num, den);
                    num /= common;
                    den /= common;
                }

                var lead = Rational.One / den.LeadingCoefficient;
                Expression value = twice / Expression.Pow(once, 2) * num.Scale(lead).ToExpression(n);
                parts.Add(den.Degree > 0 ? value / den.Scale(lead).ToExpression(n) : value);
            }

            // sum_{k=0}^{n} C(n+k,k)/(k+1) = (C(2n+1,n) - 1)/n for n >= 1
            if (remainders.Length == 1 && !remainders[0].IsZero)
            {
                validFrom = Math.Max(validFrom, 1);
                var central = twice / (once * Expression.Function("factorial", n + 1));
                parts.Add(Expression.Constant(remainders[0]) * (central - 1) / n);
            }

            return Total(parts);
        }

        // sum_{k=0}^{n} p(k) C(n,k)^2 x^n = x^n C(2n,n) sum_j c_j (n)_j^2 / (2n)_j
        private static Expression? Squared(BinomialTerm t, VariableExpression n)
        {
            var (p, remainders) = SplitWeight(t.Num, t.Den);
            bool alternating = (IsValue(t.X, -1) && IsValue(t.Y, 1)) || (IsValue(t.X, 1) && IsValue(t.Y, -1));
            if (alternating)
            {
                return remainders.Length == 0 && p.Degree == 0 ? Alternating(p[0], n) : null;
            }

            if (remainders.Length > 1 || !Equals(t.X ?? Expression.Constant(Rational.One), t.Y ?? Expression.Constant(Rational.One)))
            {
                return null;
            }

            var c = FallingCoefficients(p);
            var num = Polynomial.Of(Rational.Zero);
            var den = Polynomial.Of(Rational.One);
            for (int j = 0; j < c.Count; j++)
            {
                if (c[j].IsZero)
                {
                    continue;
                }

                var twice = Polynomial.Of(Rational.One);
                for (int i = 0; i < j; i++)
                {
                    twice *= Polynomial.Of(-i, 2);
                }

                var top = Falling(j).Pow(2).Scale(c[j]);
                var g = Gcd(top, twice);
                top /= g;
                var bottom = twice / g;
                num = num * bottom + top * den;
                den *= bottom;
                var common = Gcd(num, den);
                num /= common;
                den /= common;
            }

            var lead = Rational.One / den.LeadingCoefficient;
            num = num.Scale(lead);
            den = den.Scale(lead);
            RegisterFactorial();
            Expression value = Expression.Function("factorial", 2 * n) / Expression.Pow(Expression.Function("factorial", n), 2);
            value *= num.ToExpression(n);
            if (den.Degree > 0)
            {
                value /= den.ToExpression(n);
            }

            // sum_{k=0}^{n} C(n,k)^2/(k+1) = C(2n+1,n)/(n+1)
            if (remainders.Length == 1 && !remainders[0].IsZero)
            {
                value += Expression.Constant(remainders[0]) * Expression.Function("factorial", 2 * n + 1)
                    / (Expression.Function("factorial", n) * Expression.Function("factorial", n + 1) * (n + 1));
            }

            return t.X is null ? value : value * Expression.Pow(t.X, n);
        }

        // sum_{k=0}^{n} (-1)^k C(n,k)^2 is (-1)^m C(2m,m) for n = 2m and 0 for odd n: the coefficient of x^n in (1-x^2)^n
        private static Expression Alternating(Rational factor, VariableExpression n)
        {
            RegisterFactorial();
            var half = Expression.Floor(n / 2);
            var even = (1 + Expression.Pow(Expression.Constant(-Rational.One), n)) / 2;
            return Expression.Constant(factor) * even * Expression.Pow(Expression.Constant(-Rational.One), half)
                * Expression.Function("factorial", n) / Expression.Pow(Expression.Function("factorial", half), 2);
        }
    }
}
