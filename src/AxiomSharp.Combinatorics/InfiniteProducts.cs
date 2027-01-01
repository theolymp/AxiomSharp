using System.Collections.Immutable;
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
public sealed partial record InfiniteProduct(ProductBehaviour Behaviour, Expression? Value)
{
    /// <summary>
    /// What has to hold for <see cref="Behaviour"/> and <see cref="Value"/> (empty for most products): $\lvert x\rvert \lt 1$
    /// or $y \ne 0$ for the trigonometric and dyadic families with a letter.
    /// </summary>
    public ImmutableArray<Requirement> Requirements { get; init; } = [];
}

/// <summary>Infinite products of rational functions.</summary>
public static partial class InfiniteProducts
{
    private const int MaxLowerBound = 1_000_000;
    private const int MaxGammaShift = 1000;

    /// <summary>
    /// Decides the convergence of $\prod_{k=\text{from}}^{\infty} R(k)$ for a rational function $R$ with rational
    /// coefficients or letters and evaluates it where possible.
    /// </summary>
    /// <remarks>
    /// <para>Apart from zero factors, the product converges to a limit other than $0$ exactly if
    /// $R(k) = 1 + O(k^{-2})$: numerator and denominator have the same degree, the same leading coefficient and the same
    /// sum of roots. If all zeros $a_i$ and poles $b_i$ are rational, then
    /// $\prod_{k=m}^{\infty} \prod_i \dfrac{k-a_i}{k-b_i} = \prod_i \dfrac{\Gamma(m-b_i)}{\Gamma(m-a_i)}$. Gamma values are
    /// shifted to arguments in $(0, 1]$, and the reflection formula $\Gamma(x)\Gamma(1-x) = \pi/\sin \pi x$ and
    /// $\Gamma(\tfrac12) = \sqrt\pi$ are applied; other values stay as <c>gamma</c> expressions. Before that, every complete set
    /// $\Gamma(z), \Gamma(z+\tfrac1n), \dots, \Gamma(z+\tfrac{n-1}{n})$ with exponents of one sign is replaced by Gauss's
    /// multiplication formula $\prod_{j=0}^{n-1}\Gamma(z+\tfrac jn) = (2\pi)^{(n-1)/2}\, n^{1/2-nz}\,\Gamma(nz)$.</para>
    /// <para>Irrational and complex zeros and poles are evaluated if they belong to an irreducible factor over
    /// $\mathbb{Q}$ that is a quadratic $k^2+pk+q$ with an integer $p$, or a quartic $(k-c)^4 + a(k-c)^2 + b$ with an integer
    /// $2c$: the zeros then come in pairs $c \pm s$ with $\Gamma(m-c-s)\,\Gamma(m-c+s)$ reducing by the reflection formula to
    /// $\pi s/\sin \pi s$ (integer $m - c$) or $\pi/\cos \pi s$ (half-integer $m - c$) times a rational number. Imaginary $s$
    /// give $\sinh$ and $\cosh$; a complex conjugate pair $s^2 = t, \bar t$ with $s = u + iv$ gives
    /// $\lvert\sin \pi s\rvert^2 = (\cosh 2\pi v - \cos 2\pi u)/2$ and
    /// $\lvert\cos \pi s\rvert^2 = (\cosh 2\pi v + \cos 2\pi u)/2$. For example
    /// $\prod_{k\ge1}(1+1/k^2) = \sinh\pi/\pi$. Other factors up to degree $16$ give
    /// $\exp$ of root sums of <c>lngamma</c>, $\ln\Gamma(m-\alpha)$ over the roots $\alpha$.</para>
    /// <para>The coefficients may contain up to four letters if $R(k) = 1 + O(k^{-2})$ holds for all their values. The same
    /// formulas apply to the factors over $\mathbb{Q}$: $\prod_{k\ge1}(1 - x^2/k^2) = \sin(\pi x)/(\pi x)$. Zeros and poles that differ
    /// by an integer telescope, those with an integer sum are paired by the reflection formula, and other linear factors leave
    /// <c>gamma</c> values. An irreducible quadratic factor needs a discriminant of known sign, as a square times a number or
    /// through the domains of the letters. The value belongs to general values of the letters: where it reads $0/0$ (here at
    /// $x = 0$) the limit is meant, and it does not exist where a factor has a pole.</para>
    /// <para>Besides rational functions, these telescoping families are recognised. With $\theta_k = a\,r^k$ (for example
    /// $x/2^k$, with $\theta = \theta_{\text{from}}$): $r = \tfrac12$ gives $\prod\cos\theta_k = \sin 2\theta/2\theta$,
    /// $\prod(2\cos\theta_k - 1) = (2\cos 2\theta + 1)/3$, $\prod(1 - \tan^2\theta_k) = 2\theta/\tan 2\theta$, and $r = \tfrac13$
    /// gives $\prod(1 - \tfrac43\sin^2\theta_k) = \sin 3\theta/3\theta$; the hyperbolic versions (with $+$ for the last two) hold
    /// in the same way. With $y_k = x^{b^k}$, $\lvert x\rvert \lt 1$, an integer $b \ge 2$ and $y = x^{b^{\text{from}}}$:
    /// $\prod (1 + y_k + \dots + y_k^{b-1}) = 1/(1-y)$ and, for $b = 2$, $\prod(1 - y_k + y_k^2) = 1/(1 + y + y^2)$.
    /// What a letter must satisfy so that the value is defined and no factor is zero is stated in
    /// <see cref="InfiniteProduct.Requirements"/>; the $\tan^2$ product with a letter is stated for
    /// $\lvert\theta\rvert \lt \pi/2$, where no factor has a pole.</para>
    /// <para>Returns <c>null</c> if the factor is neither.</para>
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

        // other variables that share a name get stand-ins while the name-based methods run
        return SymbolIsolation.Distinct([f], [k], (e, v) => EvaluateDistinct(e[0], v[0], from), (product, back) => product is null ? null : product with
        {
            Value = product.Value is null ? null : back(product.Value),
            Requirements = [.. product.Requirements.Select(q => q with { Condition = Back(q.Condition, back) })],
        });
    }

    private static Condition Back(Condition condition, Func<Expression, Expression> back) => condition is Condition.Relation r
        ? r with { Left = back(r.Left), Right = back(r.Right) }
        : condition;

    private static InfiniteProduct? EvaluateDistinct(Expression f, VariableExpression k, int from)
    {
        using (Steps.Section("Infinite product"))
        {
            if (Telescoping(f, k.Name, from) is { } special)
            {
                return special;
            }

            ProductTerm? term;
            using (Steps.Suppress())
            {
                term = ProductTerm.Read(f, k.Name, from)?.Reduced();
            }

            if (term is not { Powers.Count: 0 })
            {
                return term is null ? WithLetters(f, k, from) : null;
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

    // prod_{k>=m} R(k) = prod Gamma(m - b)/prod Gamma(m - a) over the zeros a and poles b, with log-gamma sums over the
    // roots of the irrational factors; the sign is that of the finitely many negative factors
    private static Expression? LogGammaQuotient(Poly num, Poly den, int from)
    {
        var sign = 1;
        Expression log = Expression.Constant(Rational.Zero), gammas = Expression.Constant(Rational.One);
        foreach (var (p, direction) in new[] { (num, 1), (den, -1) })
        {
            foreach (var (factor, multiplicity) in Irreducible(p))
            {
                if (factor.Degree == 0)
                {
                    continue;
                }

                var e = direction * multiplicity;
                if (!AlgebraicFactors.TrySign(factor, from, out var s, out _))
                {
                    return null;
                }

                sign = e % 2 == 0 ? sign : sign * s;
                if (factor.Degree == 1)
                {
                    // the sign is already counted, so the absolute value of the gamma value
                    var at = from + factor[0] / factor[1];
                    var gamma = Expression.Function("gamma", Expression.Constant(at));
                    gamma = at.IsPositive ? gamma : Expression.Function("abs", gamma);
                    gammas = e > 0 ? gammas / Expression.Pow(gamma, e) : gammas * Expression.Pow(gamma, -e);
                }
                else
                {
                    log -= e * AlgebraicFactors.LogGammaSum(factor, Expression.Constant(from));
                }
            }
        }

        return (sign * gammas * Expression.Exp(log)).Simplify();

        static IEnumerable<(Poly Factor, int Multiplicity)> Irreducible(Poly p) =>
            p.Degree < 1 ? [] : PolynomialRoots.Factor(p.Coefficients).Factors.Select(f => (f.Factor, f.Multiplicity));
    }

    private static Expression? GammaQuotient(Poly num, Poly den, int from)
    {
        var factors = new List<(Rational Argument, int Exponent)>();
        var reflected = new Reflected();
        using (Steps.Suppress())
        {
            var (zeros, numRest) = num.RationalRootsWithMultiplicity();
            var (poles, denRest) = den.RationalRootsWithMultiplicity();
            if (!reflected.TryAdd(numRest, -1, from) || !reflected.TryAdd(denRest, 1, from))
            {
                return LogGammaQuotient(num, den, from);
            }

            factors.AddRange(zeros.Select(z => (from - z.Root, -z.Multiplicity)));
            factors.AddRange(poles.Select(p => (from - p.Root, p.Multiplicity)));
        }

        // Gamma(x + s) = Gamma(x) x (x+1) ... (x+s-1) with x in (0, 1]; every argument here is positive or not an integer
        var rational = reflected.Rational;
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
        var parts = new List<(Expression Value, int Exponent)>(reflected.Parts);
        int halfPi = 2 * reflected.PiExponent;
        Multiplication(basic, ref rational, ref halfPi, parts);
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

        if (reflected.Parts.Count > 0 && Steps.IsRecording)
        {
            Steps.Add("Pair the irrational and complex zeros and poles by the reflection formula", top / bottom,
                rule: "reflection formula");
        }

        using (Steps.Suppress())
        {
            return (top / bottom).Simplify();
        }
    }

    // Gauss: Gamma(z) Gamma(z + 1/n) ... Gamma(z + (n-1)/n) = (2 pi)^((n-1)/2) n^(1/2 - nz) Gamma(nz), applied to every
    // complete set whose exponents have one sign; z is in (0, 1/n], so the only argument missing from basic can be 1
    private static void Multiplication(SortedDictionary<Rational, int> basic, ref Rational rational, ref int halfPi,
        List<(Expression Value, int Exponent)> parts)
    {
        var primes = new SortedDictionary<int, Rational>();
        while (FindSet(basic) is var (n, z, count))
        {
            for (int j = 0; j < n; j++)
            {
                var x = z + new Rational(j, n);
                if (x != Rational.One)
                {
                    basic[x] -= count;
                }
            }

            if (n * z != Rational.One)
            {
                basic[n * z] = basic.GetValueOrDefault(n * z) + count;
            }

            halfPi += (n - 1) * count;
            Raise(2, new Rational((n - 1) * count, 2));
            var power = (new Rational(1, 2) - n * z) * count;
            for (int p = 2, rest = n; rest > 1; p++)
            {
                for (; rest % p == 0; rest /= p)
                {
                    Raise(p, power);
                }
            }

            if (Steps.IsRecording)
            {
                Steps.Add($"Gauss multiplication formula for the {n} gamma values from {z} in steps of 1/{n}",
                    Expression.Function("gamma", Expression.Constant(n * z)), rule: "Gauss multiplication formula");
            }
        }

        foreach (var (p, exponent) in primes)
        {
            var whole = Rational.Truncate(exponent);
            var fraction = exponent - whole;
            rational *= Rational.Pow(p, (int)whole.Numerator);
            if (!fraction.IsZero)
            {
                parts.Add((Expression.Pow(Expression.Constant(p), Expression.Constant(Rational.Abs(fraction))),
                    fraction.IsNegative ? -1 : 1));
            }
        }

        void Raise(int p, Rational exponent) => primes[p] = primes.GetValueOrDefault(p) + exponent;
    }

    // the largest complete set; count is the common exponent with its sign
    private static (int N, Rational Z, int Count)? FindSet(SortedDictionary<Rational, int> basic)
    {
        var present = basic.Where(b => b.Value != 0).Select(b => b.Key).ToList();
        for (int n = present.Count + 1; n >= 2; n--)
        {
            var step = new Rational(1, n);
            foreach (var x in present)
            {
                var z = x - (Rational.Ceiling(x * n) - 1) * step;
                int count = 0;
                bool complete = true;
                for (int j = 0; j < n && complete; j++)
                {
                    var y = z + j * step;
                    if (y == Rational.One)
                    {
                        continue;
                    }

                    int e = basic.GetValueOrDefault(y);
                    complete = e != 0 && (count == 0 || Math.Sign(e) == Math.Sign(count));
                    count = count == 0 || Math.Abs(e) < Math.Abs(count) ? e : count;
                }

                if (complete)
                {
                    return (n, z, count);
                }
            }
        }

        return null;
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
