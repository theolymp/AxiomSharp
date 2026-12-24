using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Poly = AxiomSharp.Core.Algebra.Polynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Combinatorics;

/// <summary>How the partial products of an infinite product behave.</summary>
public enum ProductBehaviour
{
    /// <summary>The partial products tend to a limit other than $0$.</summary>
    Converges,

    /// <summary>A factor is $0$, so all partial products from there on are $0$.</summary>
    ZeroFactor,

    /// <summary>No factor is $0$, but the partial products tend to $0$ (the product is said to diverge to $0$).</summary>
    DivergesToZero,

    /// <summary>The partial products eventually keep their sign and their modulus grows without bound.</summary>
    DivergesToInfinity,

    /// <summary>The partial products alternate in sign and do not tend to $0$: there is no limit.</summary>
    Oscillates,
}

/// <summary>The result of <see cref="InfiniteProducts.Evaluate"/>.</summary>
/// <param name="Behaviour">What the partial products do.</param>
/// <param name="Value">
/// The limit: $0$ for <see cref="ProductBehaviour.ZeroFactor"/> and <see cref="ProductBehaviour.DivergesToZero"/>, the
/// exact value of a convergent product, and <c>null</c> if there is no finite limit or no exact value is proven.
/// </param>
public sealed record InfiniteProduct(ProductBehaviour Behaviour, Expression? Value);

/// <summary>Infinite products of rational functions.</summary>
public static class InfiniteProducts
{
    private const int MaxLowerBound = 1_000_000;
    private const int MaxGammaShift = 1000;

    /// <summary>
    /// Decides the convergence of $\prod_{k=\text{from}}^{\infty} R(k)$ for a rational function $R$ with rational
    /// coefficients and evaluates it where possible.
    /// </summary>
    /// <remarks>
    /// <para>Apart from zero factors, the product converges to a limit other than $0$ exactly if
    /// $R(k) = 1 + O(k^{-2})$: numerator and denominator have the same degree, the same leading coefficient and the same
    /// sum of roots. If all zeros $a_i$ and poles $b_i$ are rational, then
    /// $\prod_{k=m}^{\infty} \prod_i \dfrac{k-a_i}{k-b_i} = \prod_i \dfrac{\Gamma(m-b_i)}{\Gamma(m-a_i)}$. Gamma values are
    /// shifted to arguments in $(0, 1]$, and the reflection formula $\Gamma(x)\Gamma(1-x) = \pi/\sin \pi x$ and
    /// $\Gamma(\tfrac12) = \sqrt\pi$ are applied; other values stay as <c>gamma</c> expressions. With irrational or complex
    /// zeros or poles <see cref="InfiniteProduct.Value"/> is <c>null</c>.</para>
    /// <para>Returns <c>null</c> if the factor is not a rational function of $k$ with rational coefficients.</para>
    /// </remarks>
    /// <param name="f">The factor.</param>
    /// <param name="variable">The index $k$.</param>
    /// <param name="from">The lower bound.</param>
    /// <exception cref="ArgumentException">
    /// The index is not a variable or the factor has a pole at an integer $k \ge$ <paramref name="from"/>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">$\lvert$<paramref name="from"/>$\rvert$ exceeds one million.</exception>
    public static InfiniteProduct? Evaluate(Expression f, Expression variable, int from)
    {
        ArgumentNullException.ThrowIfNull(f);
        var k = variable as VariableExpression ?? throw new ArgumentException("The index must be a variable", nameof(variable));
        ArgumentOutOfRangeException.ThrowIfLessThan(from, -MaxLowerBound);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(from, MaxLowerBound);

        using (Steps.Section("Infinite product"))
        {
            ProductTerm? term;
            using (Steps.Suppress())
            {
                term = ProductTerm.Read(f, k.Name, from)?.Reduced();
            }

            if (term is not { Powers.Count: 0 })
            {
                return null;
            }

            var (num, den) = (term.Num, term.Den);
            bool vanishes;
            using (Steps.Suppress())
            {
                vanishes = num.IsZero || num.RationalRoots().Any(r => r.IsInteger && r >= from);
            }

            if (vanishes)
            {
                return Result(ProductBehaviour.ZeroFactor, Expression.Constant(Rational.Zero), "a factor is 0", f);
            }

            var behaviour = Behaviour(num, den);
            if (behaviour != ProductBehaviour.Converges)
            {
                return Result(behaviour, behaviour == ProductBehaviour.DivergesToZero ? Expression.Constant(Rational.Zero) : null,
                    "R(k) is not 1 + O(1/k^2)", f);
            }

            return Result(behaviour, GammaQuotient(num, den, from), "R(k) = 1 + O(1/k^2)", f);
        }
    }

    private static InfiniteProduct Result(ProductBehaviour behaviour, Expression? value, string reason, Expression factor)
    {
        Steps.Add($"{reason}: {behaviour}", value ?? factor, rule: "convergence test");
        return new InfiniteProduct(behaviour, value);
    }

    // R(k) = c k^d (1 + a/k + O(1/k^2))
    private static ProductBehaviour Behaviour(Poly num, Poly den)
    {
        int d = num.Degree - den.Degree;
        var c = num.LeadingCoefficient / den.LeadingCoefficient;
        var a = Next(num) - Next(den);
        int growth = d != 0 ? Math.Sign(d)
            : Rational.Abs(c) != Rational.One ? (Rational.Abs(c) > 1 ? 1 : -1)
            : a.IsZero ? 0 : a.IsNegative ? -1 : 1;
        return growth < 0 ? ProductBehaviour.DivergesToZero
            : c.IsNegative ? ProductBehaviour.Oscillates
            : growth > 0 ? ProductBehaviour.DivergesToInfinity
            : ProductBehaviour.Converges;

        static Rational Next(Poly p) => p.Degree < 1 ? Rational.Zero : p[p.Degree - 1] / p.LeadingCoefficient;
    }

    private static Expression? GammaQuotient(Poly num, Poly den, int from)
    {
        var factors = new List<(Rational Argument, int Exponent)>();
        using (Steps.Suppress())
        {
            var (zeros, numRest) = num.RationalRootsWithMultiplicity();
            var (poles, denRest) = den.RationalRootsWithMultiplicity();
            if (numRest.Degree > 0 || denRest.Degree > 0)
            {
                return null;
            }

            factors.AddRange(zeros.Select(z => (from - z.Root, -z.Multiplicity)));
            factors.AddRange(poles.Select(p => (from - p.Root, p.Multiplicity)));
        }

        // Gamma(x + s) = Gamma(x) x (x+1) ... (x+s-1) with x in (0, 1]; every argument here is positive or not an integer
        var rational = Rational.One;
        var basic = new SortedDictionary<Rational, int>();
        foreach (var (argument, e) in factors)
        {
            var x = argument - Rational.Ceiling(argument) + 1;
            var shift = argument - x;
            if (Rational.Abs(shift) > MaxGammaShift)
            {
                return null;
            }

            int s = (int)shift.Numerator;
            var product = Rational.One;
            for (int j = Math.Min(s, 0); j < Math.Max(s, 0); j++)
            {
                product *= x + j;
            }

            rational *= Rational.Pow(product, s >= 0 ? e : -e);
            if (x != Rational.One)
            {
                basic[x] = basic.GetValueOrDefault(x) + e;
            }
        }

        var pi = Expression.Pi;
        var parts = new List<(Expression Value, int Exponent)>();
        int halfPi = 0;
        var half = new Rational(1, 2);
        foreach (var x in basic.Keys.ToList())
        {
            int e = basic[x];
            if (x == half)
            {
                halfPi += e;
                basic[x] = 0;
                continue;
            }

            var mirror = Rational.One - x;
            if (x < half && basic.TryGetValue(mirror, out var other) && Math.Sign(other) == Math.Sign(e) && e != 0)
            {
                int pairs = Math.Sign(e) * Math.Min(Math.Abs(e), Math.Abs(other));
                basic[x] -= pairs;
                basic[mirror] -= pairs;
                halfPi += 2 * pairs;
                parts.Add((Sine(x), -pairs));
            }
        }

        parts.AddRange(basic.Where(b => b.Value != 0)
            .Select(b => ((Expression)Expression.Function("gamma", Expression.Constant(b.Key)), b.Value)));
        if (halfPi != 0)
        {
            var power = new Rational(Math.Abs(halfPi), 2);
            parts.Insert(0, (power == Rational.One ? pi : Expression.Pow(pi, Expression.Constant(power)), Math.Sign(halfPi)));
        }

        Expression top = Expression.Constant(new Rational(rational.Numerator));
        Expression bottom = Expression.Constant(new Rational(rational.Denominator));
        foreach (var (value, e) in parts)
        {
            var raised = Math.Abs(e) == 1 ? value : Expression.Pow(value, Expression.Constant(Math.Abs(e)));
            if (e > 0)
            {
                top *= raised;
            }
            else
            {
                bottom *= raised;
            }
        }

        using (Steps.Suppress())
        {
            return (top / bottom).Simplify();
        }
    }

    // sin(pi x) for x in (0, 1/2), with the familiar radicals
    private static Expression Sine(Rational x)
    {
        if (x == new Rational(1, 6))
        {
            return Expression.Constant(new Rational(1, 2));
        }

        if (x == new Rational(1, 4))
        {
            return Expression.Sqrt(Expression.Constant(2)) / 2;
        }

        return x == new Rational(1, 3) ? Expression.Sqrt(Expression.Constant(3)) / 2
            : Expression.Sin(Expression.Constant(x) * Expression.Pi);
    }
}
