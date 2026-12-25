using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Poly = AxiomSharp.Core.Algebra.Polynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Combinatorics;

/// <summary>A closed form of $\prod_{k=\text{from}}^{n} f(k)$; see <see cref="FiniteProducts.ClosedForm"/>.</summary>
/// <param name="Value">The product as an expression in the upper bound $n$ (and the parameters of the factor).</param>
/// <param name="UpperBound">The variable $n$ of <see cref="Value"/>.</param>
/// <param name="LowerBound">The lower bound of the product.</param>
/// <param name="ValidFrom">
/// <see cref="Value"/> equals the product for every integer $n \ge$ this number. It is <c>LowerBound - 1</c> (the empty
/// product), except when a factor vanishes at $k = z \ge$ <c>LowerBound</c>: then <see cref="Value"/> is $0$ and this is $z$.
/// </param>
public sealed record ClosedProduct(Expression Value, VariableExpression UpperBound, int LowerBound, int ValidFrom);

/// <summary>Finite products with a symbolic upper bound.</summary>
public static class FiniteProducts
{
    private const int MaxLowerBound = 1_000_000;
    private const int MaxShift = 400;
    private const int MaxFactorial = 1000;

    /// <summary>
    /// Finds a closed form of $\prod_{k=\text{from}}^{n} f(k)$ with a symbolic upper bound $n$. The factor is a product of
    /// a rational function of $k$ with rational coefficients, whose zeros and poles are all rational, constants free of $k$
    /// and powers $q^{p(k)}$ with $q$ free of $k$ and an integer-valued polynomial $p$.
    /// </summary>
    /// <remarks>
    /// <para>With $(k - r)$ for the linear factors, $\prod_{k=m}^{n}(k-r) = \Gamma(n+1-r)/\Gamma(m-r)$. Gamma values whose
    /// arguments differ by integers are reduced to one of them, so telescoping products become rational; what remains is
    /// written with <c>factorial</c> for integer and half-integer $r$ and with the function <c>gamma</c> otherwise (evaluable
    /// after referencing <c>AxiomSharp.AdvancedFunctions</c>). Powers become $q^{\sum p(k)}$ by Faulhaber's formula.</para>
    /// <para>For a parameter $q$ the value assumes $q \ne 0$ if $p$ takes negative values.</para>
    /// <para>Returns <c>null</c> for any other factor, for example $k^2+1$ (complex zeros) or $2^k + 1$.</para>
    /// </remarks>
    /// <param name="f">The factor.</param>
    /// <param name="variable">The index $k$.</param>
    /// <param name="from">The lower bound.</param>
    /// <param name="upper">The upper bound $n$, a variable different from the index.</param>
    /// <exception cref="ArgumentException">
    /// The index or the bound is not a variable, both are the same, or the factor has a pole at an integer $k \ge$
    /// <paramref name="from"/>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">$\lvert$<paramref name="from"/>$\rvert$ exceeds one million.</exception>
    public static ClosedProduct? ClosedForm(Expression f, Expression variable, int from, Expression upper)
    {
        ArgumentNullException.ThrowIfNull(f);
        var k = variable as VariableExpression ?? throw new ArgumentException("The index must be a variable", nameof(variable));
        var n = upper as VariableExpression ?? throw new ArgumentException("The upper bound must be a variable", nameof(upper));
        if (k.Name == n.Name)
        {
            throw new ArgumentException("The upper bound must differ from the index", nameof(upper));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(from, -MaxLowerBound);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(from, MaxLowerBound);

        using (Steps.Section("Closed form of a finite product"))
        {
            var shifts = new List<(Expression Shift, int Exponent)>();
            var rest = SplitParameterShifts(f, k.Name, 1, shifts);
            ProductTerm? term;
            using (Steps.Suppress())
            {
                term = ProductTerm.Read(shifts.Count == 0 ? f : rest, k.Name, from)?.Reduced();
            }

            var closed = term is null ? null : Solve(term, n, from);
            return closed is null || shifts.Count == 0 ? closed : WithParameterShifts(closed, shifts, n, from);
        }
    }

    // factors k + p with a parameter p (free of k, not a number) are taken out of f; what is left is returned
    private static Expression SplitParameterShifts(Expression f, string index, int exponent, List<(Expression, int)> shifts)
    {
        bool Free(Expression e) => !e.GetVariables().Contains(index) && e.GetVariables().Count > 0;
        void Take(Expression shift, int e)
        {
            int i = shifts.FindIndex(x => Equals(x.Item1, shift));
            if (i < 0)
            {
                shifts.Add((shift, e));
            }
            else
            {
                shifts[i] = (shift, shifts[i].Item2 + e);
            }
        }

        switch (f)
        {
            case MultiplyExpression m:
                return SplitParameterShifts(m.Left, index, exponent, shifts) * SplitParameterShifts(m.Right, index, exponent, shifts);
            case DivideExpression d:
                return SplitParameterShifts(d.Left, index, exponent, shifts) * SplitParameterShifts(d.Right, index, -exponent, shifts);
            case PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } m } } power
                when Rational.Abs(m) <= MaxShift && power.Base is AddExpression or SubtractExpression:
                var inner = new List<(Expression, int)>();
                var left = SplitParameterShifts(power.Base, index, 1, inner);
                if (inner.Count == 0)
                {
                    return exponent == 1 ? f : Expression.Pow(f, Expression.Constant(exponent));
                }

                foreach (var (shift, e) in inner)
                {
                    Take(shift, e * (int)m.Numerator * exponent);
                }

                return Expression.Pow(left, Expression.Constant((int)m.Numerator * exponent));
            case AddExpression { Left: VariableExpression v, Right: var p } when v.Name == index && Free(p):
                Take(p, exponent);
                return Expression.Constant(1);
            case AddExpression { Left: var p, Right: VariableExpression v } when v.Name == index && Free(p):
                Take(p, exponent);
                return Expression.Constant(1);
            case SubtractExpression { Left: VariableExpression v, Right: var p } when v.Name == index && Free(p):
                Take(-p, exponent);
                return Expression.Constant(1);
            default:
                return exponent == 1 ? f : Expression.Pow(f, Expression.Constant(exponent));
        }
    }

    // prod_{k=from}^{n} (k + p) = Gamma(n + 1 + p) / Gamma(from + p)
    private static ClosedProduct WithParameterShifts(ClosedProduct closed, List<(Expression Shift, int Exponent)> shifts,
        VariableExpression n, int from)
    {
        var value = closed.Value;
        foreach (var (shift, e) in shifts)
        {
            if (e == 0)
            {
                continue;
            }

            Expression ratio = Expression.Function("gamma", n + 1 + shift) / Expression.Function("gamma", shift + from);
            value *= Raised(ratio, e);
        }

        Steps.Add("Write every factor k + p as a quotient of gamma functions", value, rule: "gamma quotient");
        using (Steps.Suppress())
        {
            return closed with { Value = value.Simplify() };
        }
    }

    private static ClosedProduct? Solve(ProductTerm term, VariableExpression n, int from)
    {
        if (term.Num.IsZero)
        {
            return Vanishing(n, from, from);
        }

        List<(Rational Root, int Multiplicity)> zeros, poles;
        Poly numRest, denRest;
        using (Steps.Suppress())
        {
            var zero = term.Num.RationalRoots().Where(r => r.IsInteger && r >= from).ToList();
            if (zero.Count > 0)
            {
                return zero.Min() > MaxLowerBound ? null : Vanishing(n, from, (int)zero.Min().Numerator);
            }

            (zeros, numRest) = term.Num.RationalRootsWithMultiplicity();
            (poles, denRest) = term.Den.RationalRootsWithMultiplicity();
        }

        if (numRest.Degree > 0 || denRest.Degree > 0)
        {
            return null;
        }

        var exponents = zeros.Concat(poles.Select(p => (p.Root, Multiplicity: -p.Multiplicity))).ToList();
        var num = Polynomial.Of(Rational.One);
        var den = Polynomial.Of(Rational.One);
        var special = new List<(Expression Value, int Exponent)>();
        var constant = Rational.One;
        var divisors = new List<(Expression Value, int Exponent)>();

        // one gamma function for all zeros and poles that differ by integers
        foreach (var group in exponents.GroupBy(x => x.Root - Rational.Floor(x.Root)))
        {
            var fraction = group.Key;
            var reference = group.Max(x => x.Root);
            if (!fraction.IsZero)
            {
                var largest = fraction + (from - 1);
                reference = reference < largest ? reference : largest;
            }

            if (from - reference > MaxFactorial || group.Any(x => Rational.Abs(x.Root - reference) > MaxShift))
            {
                return null;
            }

            int total = 0;
            foreach (var (root, e) in group)
            {
                total += e;
                int shift = (int)(root - reference).Numerator;
                // Gamma(n+1-r) / Gamma(n+1-reference) as a product of linear factors in n
                for (int j = Math.Min(shift, 0); j < Math.Max(shift, 0); j++)
                {
                    var linear = Polynomial.Of(-reference - j, Rational.One);
                    var power = linear.Pow(Math.Abs(e));
                    if ((shift < 0) == (e > 0))
                    {
                        num *= power;
                    }
                    else
                    {
                        den *= power;
                    }

                    if (num.Degree > MaxShift || den.Degree > MaxShift)
                    {
                        return null;
                    }
                }
            }

            if (total == 0)
            {
                continue;
            }

            if (fraction.IsZero)
            {
                FiniteSums.RegisterFactorial();
                special.Add((Expression.Function("factorial", Shifted(n, -reference)), total));
                constant /= Rational.Pow(new Rational(Combinatorics.Factorial((int)(from - 1 - reference).Numerator)), total);
            }
            else if (fraction == new Rational(1, 2))
            {
                // Gamma(M + 1/2) is proportional to (2M)! / (4^M M!)
                FiniteSums.RegisterFactorial();
                var half = new Rational(1, 2);
                var m = Shifted(n, half - reference);
                special.Add((Expression.Function("factorial", 2 * m)
                    / (Expression.Pow(Expression.Constant(4), m) * Expression.Function("factorial", m)), total));
                int start = (int)(from - 1 + half - reference).Numerator;
                var atStart = new Rational(Combinatorics.Factorial(2 * start),
                    Combinatorics.Factorial(start) * System.Numerics.BigInteger.Pow(4, start));
                constant /= Rational.Pow(atStart, total);
            }
            else
            {
                special.Add((Expression.Function("gamma", Shifted(n, 1 - reference)), total));
                divisors.Add((Expression.Function("gamma", Expression.Constant(from - reference)), total));
            }
        }

        using (Steps.Suppress())
        {
            var g = PolyMath.Gcd(num, den);
            num /= g;
            den /= g;
        }

        // the empty product n = from - 1 is 1
        constant *= den.Evaluate(from - 1) / num.Evaluate(from - 1);
        var lead = Rational.One / den.LeadingCoefficient;
        num = num.Scale(lead);
        den = den.Scale(lead);

        var value = num.Scale(constant).ToExpression(n);
        if (den.Degree > 0)
        {
            value /= den.ToExpression(n);
        }

        foreach (var (factor, e) in special)
        {
            value = e > 0 ? value * Raised(factor, e) : value / Raised(factor, -e);
        }

        foreach (var (factor, e) in divisors)
        {
            value = e > 0 ? value / Raised(factor, e) : value * Raised(factor, -e);
        }

        if (Steps.IsRecording)
        {
            Steps.Add("Write every linear factor as a quotient of gamma functions and reduce integer shifts", value,
                rule: "gamma quotient");
        }

        var powers = term.Powers.ToList();
        // the leading coefficient of the rational function is the factor left after the monic linear factors
        var coefficient = term.Num.LeadingCoefficient / term.Den.LeadingCoefficient;
        if (coefficient != Rational.One)
        {
            powers.Add((Expression.Constant(coefficient), Polynomial.Of(Rational.One)));
        }

        foreach (var (q, exponent) in powers)
        {
            var total = ExponentSum(exponent, from);
            if (total.IsZero)
            {
                continue;
            }

            var factor = Expression.Pow(q, total.ToExpression(n));
            value *= factor;
            Steps.Add("Add the exponents by Faulhaber's formula", factor, rule: "Faulhaber formula");
        }

        using (Steps.Suppress())
        {
            return new ClosedProduct(value.Simplify(), n, from, from - 1);
        }
    }

    private static ClosedProduct Vanishing(VariableExpression n, int from, int zero)
    {
        var value = Expression.Constant(Rational.Zero);
        Steps.Add($"The factor vanishes at index {zero}, so the product is 0 from there on", value, rule: "zero factor");
        return new ClosedProduct(value, n, from, zero);
    }

    private static Expression Shifted(VariableExpression n, Rational shift)
        => shift.IsZero ? n : shift.IsNegative ? n - Expression.Constant(-shift) : n + Expression.Constant(shift);

    private static Expression Raised(Expression e, int power)
        => power == 1 ? e : Expression.Pow(e, Expression.Constant(power));

    // sum_{k=from}^{n} p(k) as a polynomial in n
    private static Poly ExponentSum(Poly p, int from)
    {
        var total = Polynomial.Of(Rational.Zero);
        using (Steps.Suppress())
        {
            for (int i = 0; i <= p.Degree; i++)
            {
                if (!p[i].IsZero)
                {
                    total += Polynomial.Of(FiniteSums.PowerSumPolynomial(i)).Scale(p[i]);
                }
            }
        }

        return total - Polynomial.Of(total.Evaluate(from - 1));
    }
}
