using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using MPoly = AxiomSharp.Core.Algebra.MultivariatePolynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Combinatorics;

public static partial class FiniteSums
{
    // Recurrences of order one whose coefficients contain parameters
    private sealed partial class Telescoping
    {
        private const int SpecialisationBase = 1009;
        private const int MaxLeading = 4;

        // a quotient of polynomials in the parameters (and n)
        private readonly record struct Ratio(MPoly Num, MPoly Den);

        // the factor (n + s)^Power with s = Shift depending on the parameters
        private sealed record ParameterFactor(MPoly Shift, int Power);

        private ClosedSum? ParametricClosedForm(Result result, VariableExpression n, int from, int u, int v)
        {
            ClosedSum sum;
            var poles = new List<Expression>();
            using (Steps.Suppress())
            {
                try
                {
                    if (BuildParametric(result, n, from, u, v, poles) is not { } built)
                    {
                        return null;
                    }

                    sum = built;
                }
                catch (SizeExceededException)
                {
                    return null;
                }
            }

            foreach (var pole in poles)
            {
                Steps.Add("The formula assumes that the argument of this gamma function is not 0, -1, -2, ...", pole,
                    rule: "condition");
            }

            Steps.Add("Solve the recurrence of order one with parameters from its first value", sum.Value,
                rule: "creative telescoping");
            return sum;
        }

        // S(n+1) = -c0/c1 S(n) with c0 and c1 split into factors a n + t, t linear in the parameters, times factors without n
        private ClosedSum? BuildParametric(Result result, VariableExpression n, int from, int u, int v, List<Expression> poles)
        {
            var c0 = result.Recurrence.ParameterCoefficients[0];
            var c1 = result.Recurrence.ParameterCoefficients[1];
            if (c0.IsZero || LinearFactors(c0) is not var (top, restTop) || LinearFactors(c1) is not var (bottom, restBottom))
            {
                return null;
            }

            var zTop = -restTop;
            var zBottom = restBottom;
            var roots = new List<(Rational Root, int Power)>();
            var factors = new List<ParameterFactor>();
            foreach (var (list, power) in new[] { (top, 1), (bottom, -1) })
            {
                foreach (var (a, t) in list)
                {
                    if (power > 0)
                    {
                        zTop *= Number(a);
                    }
                    else
                    {
                        zBottom *= Number(a);
                    }

                    if (t.IsConstant)
                    {
                        roots.Add((t.IsZero ? Rational.Zero : -t.LeadingCoefficient / a, power));
                    }
                    else
                    {
                        factors.Add(new ParameterFactor(t * Number(new Rational(1, a)), power));
                    }
                }
            }

            // equal factors of numerator and denominator cancel
            Cancel(factors);
            var z = Reduce(new Ratio(zTop, zBottom));

            var largest = roots.Select(x => x.Root).Append(Rational.Zero).Max();
            if (largest > MaxClosedStart)
            {
                return null;
            }

            int start = Math.Max(result.Recurrence.ValidFrom, (int)Rational.Floor(largest).Numerator + 1);
            var constant = Rational.One;
            if (Product(roots, n, start, ref constant) is not { } product)
            {
                return null;
            }

            z = Reduce(new Ratio(z.Num * Number(constant), z.Den));
            if (ParametricSumAt(result.Term, start) is not { } initial)
            {
                return null;
            }

            // S(m) = initial z^(m-start) product(m) prod (start + s)...(m - 1 + s), and the reciprocal below start
            bool Matches(int m)
            {
                if (ParametricSumAt(result.Term, m) is not { } direct)
                {
                    return false;
                }

                var rational = product.Evaluate(new Dictionary<string, Rational> { [n.Name] = m });
                var num = initial.Num * Number(rational);
                var den = initial.Den;
                int steps = Math.Abs(m - start);
                bool forward = m >= start;
                num *= (forward ? z.Num : z.Den).Power(steps);
                den *= (forward ? z.Den : z.Num).Power(steps);
                foreach (var (shift, power) in factors)
                {
                    for (int j = Math.Min(m, start); j < Math.Max(m, start); j++)
                    {
                        var factor = shift + Number(j);
                        if ((power > 0) == forward)
                        {
                            num *= factor.Power(Math.Abs(power));
                        }
                        else
                        {
                            den *= factor.Power(Math.Abs(power));
                        }

                        if (num.Terms.Count > MaxTerms || den.Terms.Count > MaxTerms)
                        {
                            throw new SizeExceededException();
                        }
                    }
                }

                return !den.IsZero && (num * direct.Den).Equals(direct.Num * den);
            }

            for (int m = start; m < start + 4; m++)
            {
                if (!Matches(m))
                {
                    return null;
                }
            }

            int validFrom = start;
            while (validFrom > 0 && InRange(result.Term, validFrom - 1, from, u, v) && Below(validFrom - 1))
            {
                validFrom--;
            }

            bool Below(int m)
            {
                try
                {
                    return Matches(m);
                }
                catch (Exception e) when (e is ArgumentException or ArithmeticException)
                {
                    return false;
                }
            }

            var closed = ToExpression(initial);
            if (!z.Num.Equals(z.Den))
            {
                var exponent = start == 0 ? (Expression)n : n - start;
                closed *= Expression.Pow(ToExpression(z), exponent);
            }

            closed *= product;
            foreach (var group in factors.GroupBy(x => x.Shift))
            {
                int power = group.Sum(x => x.Power);
                closed *= GammaQuotient(group.Key, n, start, power, poles);
            }

            var requirements = (1 / (initial.Den.ToExpression() * z.Den.ToExpression())).DefinitionConditions();
            return new ClosedSum(closed.Simplify(), n, from, validFrom, []) { Requirements = requirements };
        }

        // prod_{m=start}^{n-1} (m + s)^power as a quotient of gamma functions
        private Expression GammaQuotient(MPoly s, VariableExpression n, int start, int power, List<Expression> poles)
        {
            var index = _ring.Variable(0);
            var coefficients = s.Terms.Where(t => !t.Monomial.IsOne).Select(t => t.Coefficient).ToList();
            var total = coefficients.Aggregate(Rational.Zero, (a, b) => a + b);
            // (s + start)_(n - start) = Gamma(n + s) / Gamma(start + s); for s = -t with t mostly positive it is
            // (-1)^(n - start) Gamma(t - start + 1) / Gamma(t - n + 1), defined for t >= n - 1
            bool rising = total.IsPositive || (total.IsZero && coefficients[0].IsPositive);
            var first = rising ? (s + Number(start)).ToExpression() : (-s - Number(start - 1)).ToExpression();
            var last = rising ? (index + s).ToExpression() : (-s - index + One).ToExpression();
            var top = Expression.Function("gamma", rising ? last : first);
            var bottom = Expression.Function("gamma", rising ? first : last);
            poles.Add(first);
            poles.Add(last);

            Expression quotient = top / bottom;
            if (!rising)
            {
                quotient *= Expression.Pow(Expression.Constant(-Rational.One), start == 0 ? (Expression)n : n - start);
            }

            return power == 1 ? quotient : Expression.Pow(quotient, power);
        }

        private Expression ToExpression(Ratio r)
            => r.Den.Equals(One) ? r.Num.ToExpression() : r.Num.ToExpression() / r.Den.ToExpression();

        private static void Cancel(List<ParameterFactor> factors)
        {
            for (int i = 0; i < factors.Count; i++)
            {
                int j = factors.FindIndex(x => x.Power == -factors[i].Power && x.Shift.Equals(factors[i].Shift));
                if (j >= 0)
                {
                    factors.RemoveAt(Math.Max(i, j));
                    factors.RemoveAt(Math.Min(i, j));
                    i = -1;
                }
            }
        }

        private Ratio Reduce(Ratio r)
        {
            if (r.Den.IsZero)
            {
                throw new SizeExceededException();
            }

            if (r.Num.IsZero)
            {
                return new Ratio(Zero, One);
            }

            var g = Gcd(r.Num, r.Den);
            var num = Divide(r.Num, g);
            var den = Divide(r.Den, g);
            var lead = Number(Rational.One / den.LeadingCoefficient);
            return new Ratio(num * lead, den * lead);
        }

        // c = rest * prod (a n + t) with rest free of n; null if some factor in n is not of this form.
        // Roots are found at a point where the parameters are powers of a large base, so that the integer coefficients of t
        // can be read off as digits; every factor is confirmed by exact division.
        private (List<(int A, MPoly T)> Factors, MPoly Remaining)? LinearFactors(MPoly c)
        {
            var factors = new List<(int A, MPoly T)>();
            var rest = c;
            while (rest.Terms.Any(t => t.Monomial[0] > 0))
            {
                if (NextFactor(rest) is not var (a, t, quotient))
                {
                    return null;
                }

                factors.Add((a, t));
                rest = quotient;
            }

            return (factors, rest);
        }

        private (int A, MPoly T, MPoly Quotient)? NextFactor(MPoly c)
        {
            var values = new Rational[_ring.Variables.Count];
            values[0] = Rational.Zero;
            for (int i = 1; i < values.Length; i++)
            {
                values[i] = Rational.Pow(SpecialisationBase, i);
            }

            var coefficients = new Rational[c.Terms.Max(t => t.Monomial[0]) + 1];
            Array.Fill(coefficients, Rational.Zero);
            foreach (var (monomial, coefficient) in c.Terms)
            {
                var value = coefficient;
                for (int i = 1; i < values.Length; i++)
                {
                    value *= Rational.Pow(values[i], monomial[i]);
                }

                coefficients[monomial[0]] += value;
            }

            foreach (var root in Polynomial.Of(coefficients).RationalRoots())
            {
                if (root.Denominator > MaxArgument)
                {
                    continue;
                }

                for (int g = 1; g <= MaxLeading; g++)
                {
                    int a = (int)root.Denominator * g;
                    var w = -root * a;
                    if (!w.IsInteger || Shift(w.Numerator) is not { } t)
                    {
                        continue;
                    }

                    var factor = _ring.Variable(0) * Number(a) + t;
                    if (TryDivide(c, factor) is { } quotient && (quotient * factor).Equals(c))
                    {
                        return (a, t, quotient);
                    }
                }
            }

            return null;
        }

        // w = c + sum b_i base^i with small integers c, b_i as the polynomial c + sum b_i p_i
        private MPoly? Shift(BigInteger w)
        {
            var t = Zero;
            for (int i = 0; i < _ring.Variables.Count; i++)
            {
                var digit = w % SpecialisationBase;
                if (digit > SpecialisationBase / 2)
                {
                    digit -= SpecialisationBase;
                }
                else if (digit < -(SpecialisationBase / 2))
                {
                    digit += SpecialisationBase;
                }

                w = (w - digit) / SpecialisationBase;
                t += i == 0 ? Number(new Rational(digit)) : _ring.Variable(i) * Number(new Rational(digit));
            }

            return w.IsZero ? t : null;
        }

        private MPoly AtBound(MPoly p, int n)
            => p.Terms.Aggregate(Zero, (sum, t) =>
            {
                var exponents = (int[])t.Monomial.Exponents.Clone();
                int e = exponents[0];
                exponents[0] = 0;
                return sum + _ring.Term(t.Coefficient * Rational.Pow(n, e), new Monomial(exponents));
            });

        // S(n) as a quotient of polynomials in the parameters; a factorial with parameters is read together with another one
        // with the same parameter part, as a finite product. Null if one has no partner.
        private Ratio? ParametricSumAt(Term term, int n)
        {
            var (low, high) = Support(term, n);
            if (high - (long)low > MaxGosperDegree)
            {
                return null;
            }

            var parts = term.Up.Keys.Concat(term.Down.Keys).Where(x => x.P.Length > 0).Select(x => x.P).Distinct().ToList();
            var total = new Ratio(Zero, One);
            for (int k = low; k <= high; k++)
            {
                var num = Zero;
                for (int i = term.Polynomial.Length - 1; i >= 0; i--)
                {
                    num = num * Number(k) + AtBound(term.Polynomial[i], n);
                }

                if (num.IsZero)
                {
                    continue;
                }

                var den = term.Denominator ?? One;
                num *= (k >= 0 ? term.XNum : term.XDen).Power(Math.Abs(k)) * term.YNum.Power(n);
                den *= (k >= 0 ? term.XDen : term.XNum).Power(Math.Abs(k)) * term.YDen.Power(n);
                var numeric = Rational.One;
                foreach (var ((a, b, c, part), e) in term.Up)
                {
                    if (part.Length == 0)
                    {
                        numeric *= Rational.Pow(new Rational(Combinatorics.Factorial(a * n + b * k + c)), e);
                    }
                }

                foreach (var ((a, b, c, part), e) in term.Down)
                {
                    if (part.Length == 0)
                    {
                        numeric /= Rational.Pow(new Rational(Combinatorics.Factorial(a * n + b * k + c)), e);
                    }
                }

                num *= Number(numeric);
                foreach (var part in parts)
                {
                    List<int> Offsets(SortedList<Argument, int> from)
                        => [.. from.Where(x => x.Key.P == part)
                            .SelectMany(x => Enumerable.Repeat(x.Key.A * n + x.Key.B * k + x.Key.C, x.Value)).Order()];

                    var up = Offsets(term.Up);
                    var down = Offsets(term.Down);
                    if (up.Count != down.Count)
                    {
                        return null;
                    }

                    var p = Parameters(part);
                    foreach (var (x, y) in up.Zip(down))
                    {
                        if (Math.Abs(x - (long)y) > MaxGosperDegree)
                        {
                            return null;
                        }

                        for (int i = Math.Min(x, y) + 1; i <= Math.Max(x, y); i++)
                        {
                            if (x > y)
                            {
                                num *= p + Number(i);
                            }
                            else
                            {
                                den *= p + Number(i);
                            }

                            if (num.Terms.Count > MaxTerms || den.Terms.Count > MaxTerms)
                            {
                                throw new SizeExceededException();
                            }
                        }
                    }
                }

                total = Reduce(new Ratio(total.Num * den + num * total.Den, total.Den * den));
            }

            return total;
        }
    }
}
