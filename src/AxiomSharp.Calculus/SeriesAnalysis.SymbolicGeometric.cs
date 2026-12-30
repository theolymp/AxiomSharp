using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

public static partial class SeriesAnalysis
{
    /// <summary>
    /// $\sum_{n\ge k}\frac{P(n)}{Q(n)}x^n$ for a ratio $x$ with letters or irrational constants, together with the conditions under
    /// which the value holds. $Q$ must have roots that are integers below $k$ or fractions: integer and half-integer roots may be repeated, those with a denominator from $3$ to $12$ must be simple. <c>null</c> where no closed
    /// form is proved.
    /// </summary>
    /// <remarks>
    /// Division with remainder and partial fractions reduce the sum to $\sum_{m\ge0}m^jx^m = \frac{N_j(x)}{(1-x)^{j+1}}$ with
    /// $N_j = x\sum_{i\lt j}\binom ji N_i(1-x)^{j-1-i}$, to $\sum_{j\ge1}\frac{x^j}{j} = -\ln(1-x)$ for an integer root, and for a
    /// half-integer root to $\sum_{m\ge0}\frac{x^m}{m+1/2} = \frac{1}{s}\ln\frac{1+s}{1-s}$, $s = \sqrt x$, $x \gt 0$
    /// ($\frac{2}{s}\arctan s$ with $s = \sqrt{-x}$ for a constant $x \lt 0$). For $0 \lt b = \frac pq \lt 1$, $t = x^{1/q}$ and
    /// $\omega = e^{2\pi i/q}$ the series is $\sum_{m\ge0}\frac{x^m}{m+b} = -t^{-p}\sum_{j\lt q}\omega^{-jp}\ln(1-\omega^jt)$, written with
    /// real logarithms and arctangents ($x \gt 0$ only). The conditions are $-1 \lt x \lt 1$ ($0 \lt x \lt 1$ for
    /// fractional roots with letters) and $x \ne 0$ where the formula divides by $x$; the ends $\pm1$ are not covered. A constant
    /// $x$ is checked here and needs no condition. A repeated root needs $\sum_{m\ge0}\frac{x^m}{(m+b)^j}$: $\frac{\operatorname{Li}_j(x)}{x}$
    /// for $b = 1$ and $2^{j-1}\frac{\operatorname{Li}_j(s)-\operatorname{Li}_j(-s)}{s}$, $s=\sqrt x$, for $b = \frac12$ ($x \gt 0$), shifted term by term.
    /// </remarks>
    /// <param name="term">The term $\frac{P(n)}{Q(n)}x^n$, possibly with factors free of $n$; $x$ may be any expression free of $n$.</param>
    /// <param name="n">The summation index.</param>
    /// <param name="start">The first index $k$.</param>
    public static ParameterCase<Expression>? SumCases(Expression term, Expression n, int start = 1)
    {
        ArgumentNullException.ThrowIfNull(term);
        var v = VariableNames.Of(n);
        if (start is < -100 or > 100 || !TrySplitSymbolicGeometric(term.Tidy(), v, out var x, out var scale, out var num, out var den))
        {
            return null;
        }

        var (roots, rest) = den.RationalRootsWithMultiplicity();
        if (rest.Degree > 0 || roots.Any(r => r.Multiplicity > (r.Root.Denominator <= 2 ? MaxPoleOrder : 1) || r.Root.Denominator > 12
            || (r.Root.IsInteger && r.Root >= start) || Rational.Abs(r.Root) > 100))
        {
            return null;
        }

        bool fractional = roots.Any(r => !r.Root.IsInteger);    // needs a root x^(1/q), real for x > 0
        bool constant = x.GetVariables().IsEmpty;
        int sign = 0;
        if (constant)
        {
            if (LimitAlgebra.Approximate(x) is not { } value || Rational.Abs(value) >= 1 - new Rational(1, 1_000_000_000)
                || Rational.Abs(value) < new Rational(1, 1_000_000_000))
            {
                return null;        // divergent, at the boundary, or not provably away from it
            }

            sign = value.IsNegative ? -1 : 1;
            if (sign < 0 && roots.Any(r => r.Root.Denominator > 2 || (r.Multiplicity > 1 && !r.Root.IsInteger)))
            {
                return null;
            }
        }

        Expression one = C(Rational.One);
        Expression Power(Expression e, int k) => k == 0 ? one : k == 1 ? e : k > 0 ? Expression.Pow(e, C(k)) : one / Power(e, -k);
        Expression Polynomial(Polynomial<Rational> p)
        {
            Expression sum = C(Rational.Zero);
            for (int i = 0; i <= p.Degree; i++)
            {
                sum += C(p[i]) * Power(x, i);
            }

            return sum;
        }

        var reduced = RationalFunctions.Reduce(num, den);
        var (quotient, remainder) = reduced.Num.DivRem(reduced.Den);
        Expression total = C(Rational.Zero);
        bool dividesByX = false;
        if (!quotient.IsZero)
        {
            // Σ_{n≥k} S(n) x^n = x^k Σ_j s_j M_j with S(k + m) = Σ_j s_j m^j
            var oneMinus = AxiomSharp.Core.Algebra.Polynomial.Of(Rational.One, -Rational.One);
            var moments = new List<Polynomial<Rational>> { AxiomSharp.Core.Algebra.Polynomial.Of(Rational.One) };
            var row = new List<Rational> { Rational.One };
            for (int j = 1; j <= quotient.Degree; j++)
            {
                row = [Rational.One, .. row.Zip(row.Skip(1), (a, b) => a + b), Rational.One];
                var next = AxiomSharp.Core.Algebra.Polynomial.Of(Rational.Zero);
                for (int i = 0; i < j; i++)
                {
                    var term1 = moments[i] * AxiomSharp.Core.Algebra.Polynomial.Of(row[i]);
                    for (int e = 0; e < j - 1 - i; e++)
                    {
                        term1 *= oneMinus;
                    }

                    next += term1;
                }

                moments.Add(next * AxiomSharp.Core.Algebra.Polynomial.Of(Rational.Zero, Rational.One));
            }

            var shifted = quotient;
            Rational factorial = 1;
            for (int j = 0; j <= quotient.Degree; j++)
            {
                var s = shifted.Evaluate(start) / factorial;
                if (!s.IsZero)
                {
                    total += C(s) * Polynomial(moments[j]) / Power(one - x, j + 1);
                }

                shifted = shifted.Derivative();
                factorial *= j + 1;
            }

            total *= Power(x, start);
            dividesByX |= start < 0;
        }

        Expression? phi = null;
        foreach (var (root, multiplicity) in reduced.Den.RationalRootsWithMultiplicity().Roots)
        {
            var coefficients = PartialFractionCoefficients(remainder, reduced.Den, root, multiplicity);
            var shiftedStart = start - root;
            for (int order = 2; order <= multiplicity; order++)
            {
                if (coefficients[order - 1].IsZero)
                {
                    continue;
                }

                // a = b + L with b = 1 or 1/2:  Φ(a) = x^{-L}(Φ(b) - Σ_{i<L} x^i/(b+i)^j), and for L < 0 the missing terms are added
                var b = shiftedStart.IsInteger ? Rational.One : Rational.Half;
                int steps = (int)(shiftedStart - b).Numerator;
                Expression basis;
                if (shiftedStart.IsInteger)
                {
                    basis = Expression.PolyLog(order, x) / x;
                }
                else
                {
                    var s = Expression.Sqrt(x);
                    basis = C(Rational.Pow(2, order - 1)) * (Expression.PolyLog(order, s) - Expression.PolyLog(order, -s)) / s;
                }

                Expression part = Power(x, start - steps) * basis;
                for (int i = 0; i < steps; i++)
                {
                    part -= C(1 / Rational.Pow(b + i, order)) * Power(x, start + i - steps);
                    dividesByX |= start + i - steps < 0;
                }

                for (int i = 0; i < -steps; i++)
                {
                    part += C(1 / Rational.Pow(shiftedStart + i, order)) * Power(x, start + i);
                    dividesByX |= start + i < 0;
                }

                dividesByX = true;
                total += C(coefficients[order - 1]) * part;
            }

            var c = coefficients[0];
            if (c.IsZero)
            {
                continue;
            }

            var a = start - root;           // n = k + m: c x^k Σ_m x^m/(m + a)
            Expression sum = C(Rational.Zero);
            if (a.IsInteger)
            {
                // Σ_m x^m/(m + a) = x^{-a} (-ln(1 - x) - Σ_{1≤j<a} x^j/j)
                int order = (int)a.Numerator;
                sum = -Expression.Function("ln", one - x) * Power(x, start - order);
                dividesByX |= start - order < 0;
                for (int j = 1; j < order; j++)
                {
                    sum -= Power(x, start - order + j) / C(j);
                    dividesByX |= start - order + j < 0;
                }
            }
            else if (a.Denominator == 2)
            {
                if (sign < 0)
                {
                    var s = Expression.Sqrt((-x).Tidy());
                    phi ??= C(2) * Expression.Function("arctan", s) / s;
                }
                else
                {
                    var s = Expression.Sqrt(x);
                    phi ??= Expression.Function("ln", (one + s) / (one - s)) / s;
                }

                var b = a - Rational.Ceiling(a) + 1;          // 1/2
                int steps = (int)(a - b).Numerator;
                for (int i = 0; i < steps; i++)
                {
                    sum -= Power(x, start + i - steps) / C(b + i);
                    dividesByX |= start + i - steps < 0;
                }

                for (int i = 0; i < -steps; i++)
                {
                    sum += Power(x, start + i) / C(a + i);
                    dividesByX |= start + i < 0;
                }

                sum += Power(x, start - steps) * phi;
                dividesByX = true;
            }
            else
            {
                // a = b + steps with 0 < b = p/q < 1; with t = x^(1/q) and ω = e^(2πi/q):
                // Σ_m x^m/(m + b) = -t^(-p) Σ_{j<q} ω^(-jp) ln(1 - ω^j t)
                int q = (int)a.Denominator;
                var b = a - Rational.Floor(a);
                int p = (int)b.Numerator, steps = (int)(a - b).Numerator;
                var t = Expression.Pow(x, C(new Rational(1, q)));
                var logs = Expression.Function("ln", one - t);
                if (q % 2 == 0)
                {
                    logs += C(p % 2 == 0 ? 1 : -1) * Expression.Function("ln", one + t);
                }

                for (int j = 1; 2 * j < q; j++)
                {
                    var theta = C(new Rational(2 * j, q)) * Expression.Pi;
                    var phase = C(new Rational(2 * (j * p % q), q)) * Expression.Pi;
                    var cos = Expression.Cos(theta).Tidy();
                    logs += Expression.Cos(phase).Tidy() * Expression.Function("ln", one - C(2) * t * cos + Expression.Pow(t, C(2)))
                        - C(2) * Expression.Sin(phase).Tidy()
                            * Expression.Function("arctan", t * Expression.Sin(theta).Tidy() / (one - t * cos));
                }

                for (int i = 0; i < steps; i++)
                {
                    sum -= Power(x, start + i - steps) / C(b + i);
                    dividesByX |= start + i - steps < 0;
                }

                for (int i = 0; i < -steps; i++)
                {
                    sum += Power(x, start + i) / C(a + i);
                    dividesByX |= start + i < 0;
                }

                sum -= Power(x, start - steps) * logs / Expression.Pow(x, C(b));
                dividesByX = true;
            }

            total += C(c) * sum;
        }

        var conditions = ImmutableArray.CreateBuilder<Requirement>();
        if (!constant)
        {
            if (fractional)
            {
                conditions.Add(new Requirement(x > C(Rational.Zero), "convergence and real root"));
            }
            else
            {
                conditions.Add(new Requirement(x > C(-Rational.One), "convergence"));
                if (dividesByX)
                {
                    conditions.Add(new Requirement(new Condition.Relation(x, RelationKind.NotEqual, C(Rational.Zero)), "the formula divides by the ratio"));
                }
            }

            conditions.Add(new Requirement(x < C(Rational.One), "convergence"));
        }

        var result = (scale * total).Tidy();
        Steps.AddFormula("Power series with a rational coefficient", $"\\sum_{{{v}={start}}}^{{\\infty}} {term.ToLatex()} = {result.ToLatex()}",
            "partial fractions and the logarithmic series");
        return new ParameterCase<Expression>(result, conditions.ToImmutable());
    }

    /// <summary>Splits a term into $c\cdot x^n\cdot P(n)/Q(n)$ with $c$ and $x$ free of $n$ and rational polynomials $P$, $Q$.</summary>
    private static bool TrySplitSymbolicGeometric(Expression term, string n, out Expression ratio, out Expression scale,
        out Polynomial<Rational> numerator, out Polynomial<Rational> denominator)
    {
        Expression one = C(Rational.One), x = one, c = one;
        var (num, den) = (AxiomSharp.Core.Algebra.Polynomial.Of(Rational.One), AxiomSharp.Core.Algebra.Polynomial.Of(Rational.One));
        bool found = false;
        var ok = Split(term, 1);
        (ratio, scale, numerator, denominator) = (ok ? x.Tidy() : one, ok ? c.Tidy() : one, num, den);
        return ok && found && !den.IsZero && !num.IsZero;

        bool Split(Expression e, int sign)
        {
            if (!e.DependsOn(n))
            {
                c = sign > 0 ? c * e : c / e;
                return true;
            }

            switch (e)
            {
                case MultiplyExpression m when m.GetType() == typeof(MultiplyExpression):
                    return Split(m.Left, sign) && Split(m.Right, sign);
                case DivideExpression d when d.GetType() == typeof(DivideExpression):
                    return Split(d.Left, sign) && Split(d.Right, -sign);
                case NegateExpression g:
                    c = -c;
                    return Split(g.Operand, sign);
                case PowerExpression pw when !pw.Base.DependsOn(n):
                    // b^(c1 n + c0) with integers c1, c0
                    if (!AxiomSharp.Core.Algebra.Polynomial.TryFrom(pw.Exponent, n, out var exponent) || exponent.Degree != 1
                        || !exponent[0].IsInteger || !exponent[1].IsInteger || Rational.Abs(exponent[0]) > 100 || Rational.Abs(exponent[1]) > 12)
                    {
                        return false;
                    }

                    var (c1, c0) = ((int)exponent[1].Numerator * sign, (int)exponent[0].Numerator * sign);
                    x *= c1 == 1 ? pw.Base : Expression.Pow(pw.Base, C(c1));
                    c *= c0 == 0 ? one : Expression.Pow(pw.Base, C(c0));
                    found = true;
                    return true;
                case PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } k } } pw when k >= -12 && k <= 12:
                    for (int i = 0; i < Math.Abs((int)k.Numerator); i++)
                    {
                        if (!Split(pw.Base, k.IsNegative ? -sign : sign))
                        {
                            return false;
                        }
                    }

                    return true;
                default:
                    if (!AxiomSharp.Core.Algebra.Polynomial.TryFrom(e, n, out var poly) || poly.IsZero || poly.Degree > 12)
                    {
                        return false;
                    }

                    (num, den) = sign > 0 ? (num * poly, den) : (num, den * poly);
                    return true;
            }
        }
    }
}
