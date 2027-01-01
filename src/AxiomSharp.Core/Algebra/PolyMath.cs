#nullable enable

using AxiomSharp.Core.Solving;
using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Algebra;

/// <summary>
/// Dense univariate polynomial kernels over a field witness. Coefficients are stored lowest degree first
/// ($p = \sum_k p_k x^k$); trailing zeros are allowed. These are the shared routines the polynomial types of the
/// modules forward to.
/// </summary>
public static class PolyMath
{
    /// <summary>The degree of <paramref name="p"/>: the index of the last non-zero coefficient, $-1$ for the zero polynomial.</summary>
    public static int Degree<T, TField>(ReadOnlySpan<T> p) where TField : IFieldOps<T>
    {
        int d = p.Length - 1;
        while (d >= 0 && TField.IsZero(p[d]))
        {
            d--;
        }

        return d;
    }

    /// <summary>
    /// Long division $a = q\,b + r$ with $\deg r &lt; \deg b$. The quotient has $\deg a - \deg b + 1$ coefficients
    /// (empty if $\deg a &lt; \deg b$), the remainder $\deg b$ coefficients; neither is trimmed.
    /// Throws <see cref="DivideByZeroException"/> if $b = 0$.
    /// </summary>
    public static (T[] Quotient, T[] Remainder) DivRem<T, TField>(ReadOnlySpan<T> a, ReadOnlySpan<T> b) where TField : IFieldOps<T>
    {
        int db = Degree<T, TField>(b);
        if (db < 0)
        {
            throw new DivideByZeroException("Division by the zero polynomial.");
        }

        return DivRemByUnit(a, b[..(db + 1)], TField.Divide(TField.One, b[db]), default(RingValuesOf<T, TField>));
    }

    /// <summary>
    /// Long division $a = q\,b + r$ over a ring whose operations are passed as a value (a runtime structure), for a
    /// divisor whose last coefficient $b_n$ is a unit with inverse <paramref name="leadInverse"/>; <paramref name="b"/>
    /// must not have trailing zeros. Quotient and remainder are shaped as in <see cref="DivRem{T, TField}"/>.
    /// </summary>
    public static (T[] Quotient, T[] Remainder) DivRemByUnit<T, TOps>(ReadOnlySpan<T> a, ReadOnlySpan<T> b, T leadInverse, TOps ops)
        where TOps : IRingValues<T>
    {
        int db = b.Length - 1;
        if (db < 0)
        {
            throw new DivideByZeroException("Division by the zero polynomial.");
        }

        int da = a.Length - 1;
        while (da >= 0 && ops.IsZero(a[da]))
        {
            da--;
        }

        var rem = a[..(da + 1)].ToArray();
        if (da < db)
        {
            var r = new T[db];
            for (int i = 0; i < db; i++)
            {
                r[i] = i < rem.Length ? rem[i] : ops.Zero;
            }

            return ([], r);
        }
        var q = new T[da - db + 1];
        for (int k = da - db; k >= 0; k--)
        {
            T f = ops.Multiply(rem[k + db], leadInverse);
            q[k] = f;
            rem[k + db] = ops.Zero;
            if (ops.IsZero(f))
            {
                continue;
            }

            for (int j = 0; j < db; j++)
            {
                rem[k + j] = ops.Subtract(rem[k + j], ops.Multiply(f, b[j]));
            }
        }
        return (q, rem[..db]);
    }

    /// <summary>Below this many coefficients in the shorter factor, <see cref="Multiply{T, TOps}"/> uses the schoolbook method.</summary>
    public const int KaratsubaThreshold = 24;

    /// <summary>
    /// The product of two coefficient spans (lowest degree first) over a domain, $\operatorname{len} a + \operatorname{len} b - 1$
    /// coefficients (untrimmed; empty if a factor is empty). Schoolbook below <see cref="KaratsubaThreshold"/>, above it
    /// Karatsuba: $a = a_0 + x^h a_1$, $b = b_0 + x^h b_1$, $ab = z_0 + x^h\bigl((a_0+a_1)(b_0+b_1) - z_0 - z_2\bigr) + x^{2h} z_2$
    /// with $z_0 = a_0 b_0$, $z_2 = a_1 b_1$ (three half-size products instead of four).
    /// </summary>
    public static T[] Multiply<T, TOps>(ReadOnlySpan<T> a, ReadOnlySpan<T> b, TOps ops) where TOps : IRingValues<T>
    {
        if (a.IsEmpty || b.IsEmpty)
        {
            return [];
        }

        var c = new T[a.Length + b.Length - 1];
        Array.Fill(c, ops.Zero);
        MultiplyInto(a, b, c, ops);
        return c;
    }

    private static void MultiplyInto<T, TOps>(ReadOnlySpan<T> a, ReadOnlySpan<T> b, Span<T> c, TOps ops) where TOps : IRingValues<T>
    {
        if (a.Length < KaratsubaThreshold || b.Length < KaratsubaThreshold)
        {
            for (int i = 0; i < a.Length; i++)
            {
                var ai = a[i];
                if (ops.IsZero(ai))
                {
                    continue;
                }

                for (int j = 0; j < b.Length; j++)
                {
                    c[i + j] = ops.Add(c[i + j], ops.Multiply(ai, b[j]));
                }
            }
            return;
        }
        if (a.Length < b.Length) { var t = a; a = b; b = t; }
        int h = (a.Length + 1) / 2;
        if (b.Length <= h)
        {
            // Unbalanced: cut the long factor into blocks of the length of the short one.
            for (int s = 0; s < a.Length; s += b.Length)
            {
                MultiplyInto(a.Slice(s, Math.Min(b.Length, a.Length - s)), b, c[s..], ops);
            }

            return;
        }
        var a0 = a[..h]; var a1 = a[h..];
        var b0 = b[..h]; var b1 = b[h..];
        var z0 = Multiply(a0, b0, ops);
        var z2 = Multiply(a1, b1, ops);
        var z1 = Multiply<T, TOps>(SumOf(a0, a1, ops), SumOf(b0, b1, ops), ops);
        for (int i = 0; i < z0.Length; i++)
        {
            z1[i] = ops.Subtract(z1[i], z0[i]);
        }

        for (int i = 0; i < z2.Length; i++)
        {
            z1[i] = ops.Subtract(z1[i], z2[i]);
        }

        for (int i = 0; i < z0.Length; i++)
        {
            c[i] = ops.Add(c[i], z0[i]);
        }

        for (int i = 0; i < z1.Length && h + i < c.Length; i++)
        {
            c[h + i] = ops.Add(c[h + i], z1[i]);
        }

        for (int i = 0; i < z2.Length; i++)
        {
            c[2 * h + i] = ops.Add(c[2 * h + i], z2[i]);
        }
    }

    private static T[] SumOf<T, TOps>(ReadOnlySpan<T> low, ReadOnlySpan<T> high, TOps ops) where TOps : IRingValues<T>
    {
        var r = low.ToArray();
        for (int i = 0; i < high.Length; i++)
        {
            r[i] = ops.Add(r[i], high[i]);
        }

        return r;
    }

    /// <summary>The $k$-fold sum $k \cdot a = a + \dots + a$ by doubling ($k \ge 0$); valid in every characteristic.</summary>
    public static T Times<T>(ICoefficientRing<T> domain, int k, T a)
    {
        var result = domain.Zero;
        var b = a;
        while (k > 0)
        {
            if ((k & 1) == 1)
            {
                result = domain.Add(result, b);
            }

            k >>= 1;
            if (k > 0)
            {
                b = domain.Add(b, b);
            }
        }
        return result;
    }

    /// <summary>The monic $\gcd(a, b)$ over a field; $\gcd(0, 0) = 0$. Records the Euclidean algorithm when <see cref="Steps.IsRecording"/>.</summary>
    public static Polynomial<T> Gcd<T>(Polynomial<T> a, Polynomial<T> b)
    {
        if (Steps.IsRecording)
        {
            return ExtendedGcd(a, b).Gcd;
        }

        Polynomial<T>.RequireSameDomain(a, b);
        RequireField(a.Domain, "gcd");
        // Over Q with the built-in arithmetic the gcd is computed on integer coefficients (same monic result, much faster).
        if (a is Polynomial<Rational> p && b is Polynomial<Rational> q && !p.IsZero && !q.IsZero
            && p.Domain is WitnessField<Rational, FieldOf<Rational>>)
        {
            return (Polynomial<T>)(object)IntegerGcd.Monic(p, q);
        }

        // Monic remainders keep the divisions free of coefficient inverses and the coefficients small over Q.
        b = b.MakeMonic();
        while (!b.IsZero)
        {
            (a, b) = (b, (a % b).MakeMonic());
        }

        return a.MakeMonic();
    }

    /// <summary>
    /// The extended Euclidean algorithm over a field: the monic $g = \gcd(a, b)$ and Bézout cofactors $s, t$ with
    /// $s a + t b = g$; $(0, 0, 0)$ for $a = b = 0$.
    /// </summary>
    public static (Polynomial<T> Gcd, Polynomial<T> S, Polynomial<T> T) ExtendedGcd<T>(Polynomial<T> a, Polynomial<T> b)
    {
        Polynomial<T>.RequireSameDomain(a, b);
        RequireField(a.Domain, "gcd");
        using var _ = Steps.IsRecording ? Steps.Section($"Euclidean algorithm for gcd({a}, {b})") : null;
        Polynomial<T> r0 = a, r1 = b, s0 = a.One, s1 = a.Zero, t0 = a.Zero, t1 = a.One;
        while (!r1.IsZero)
        {
            var (q, r) = r0.DivRem(r1);
            if (Steps.IsRecording)
            {
                Steps.AddFormula("Divide with remainder", $@"{r0.ToLatex()} = \left({q.ToLatex()}\right)\left({r1.ToLatex()}\right) + {r.ToLatex()}", "Euclidean division");
            }

            (r0, r1) = (r1, r);
            (s0, s1) = (s1, s0 - q * s1);
            (t0, t1) = (t1, t0 - q * t1);
        }
        if (r0.IsZero)
        {
            return (a.Zero, a.Zero, a.Zero);
        }

        a.Domain.TryInverse(r0.LeadingCoefficient, out var inv);
        var g = r0.Scale(inv);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Normalise the last non-zero remainder", $@"\gcd = {g.ToLatex()}", "monic gcd");
        }

        return (g, s0.Scale(inv), t0.Scale(inv));
    }

    /// <summary>The monic $\operatorname{lcm}(a, b) = ab / \gcd(a, b)$ over a field; $0$ if a factor is $0$.</summary>
    public static Polynomial<T> Lcm<T>(Polynomial<T> a, Polynomial<T> b)
    {
        if (a.IsZero || b.IsZero)
        {
            return a.Zero;
        }

        return (a * b / Gcd(a, b)).MakeMonic();
    }

    /// <summary>
    /// The solution of $s a + t b = c$ with $\deg s &lt; \deg b$ over a field (exists iff $\gcd(a, b) \mid c$; null otherwise).
    /// From $s_0 a + t_0 b = g$: $s = (s_0 c / g) \bmod b$, $t = (c - s a) / b$.
    /// </summary>
    public static (Polynomial<T> S, Polynomial<T> T)? Diophantine<T>(Polynomial<T> a, Polynomial<T> b, Polynomial<T> c)
    {
        var (g, s0, _) = ExtendedGcd(a, b);
        if (g.IsZero)
        {
            return c.IsZero ? (a.Zero, a.Zero) : null;
        }

        var (k, rest) = c.DivRem(g);
        if (!rest.IsZero)
        {
            return null;
        }

        var s = s0 * k;
        if (!b.IsConstant)
        {
            s %= b;
        }
        else if (!b.IsZero)
        {
            s = a.Zero;
        }

        var t = (c - s * a) / (b.IsZero ? b.One : b);
        return (s, t);
    }

    /// <summary>
    /// The resultant $\operatorname{Res}(a, b) = \operatorname{lc}(a)^{\deg b} \prod_{a(\alpha)=0} b(\alpha)$ over a field by the
    /// Euclidean recursion $\operatorname{Res}(a, b) = (-1)^{\deg a \deg b} \operatorname{lc}(b)^{\deg a - \deg r} \operatorname{Res}(b, r)$,
    /// $r = a \bmod b$; $0$ if a polynomial is $0$.
    /// </summary>
    public static T Resultant<T>(Polynomial<T> a, Polynomial<T> b)
    {
        Polynomial<T>.RequireSameDomain(a, b);
        var f = a.Domain;
        RequireField(f, "resultant");
        if (a.IsZero || b.IsZero)
        {
            return f.Zero;
        }

        T result = f.One;
        while (true)
        {
            WorkBudget.Current?.Charge(SearchStage.Elimination, (a.Degree + b.Degree + 1L) * WorkBudget.Words(b.LeadingCoefficient));
            if (b.Degree == 0)
            {
                return f.Multiply(result, Power(f, b.LeadingCoefficient, a.Degree));
            }

            if (a.Degree == 0)
            {
                return f.Multiply(result, Power(f, a.LeadingCoefficient, b.Degree));
            }

            if (a.Degree < b.Degree)
            {
                if ((a.Degree * b.Degree) % 2 == 1)
                {
                    result = f.Negate(result);
                }

                (a, b) = (b, a);
            }
            var r = a % b;
            if (r.IsZero)
            {
                return f.Zero;
            }

            if ((a.Degree * b.Degree) % 2 == 1)
            {
                result = f.Negate(result);
            }

            result = f.Multiply(result, Power(f, b.LeadingCoefficient, a.Degree - r.Degree));
            (a, b) = (b, r);
        }
    }

    /// <summary>$a^e \bmod m$ by repeated squaring ($e \ge 0$; the leading coefficient of $m$ must be a unit).</summary>
    public static Polynomial<T> PowerMod<T>(Polynomial<T> a, BigInteger exponent, Polynomial<T> modulus)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(exponent);
        var result = a.One % modulus;
        var b = a % modulus;
        while (!exponent.IsZero)
        {
            if (!exponent.IsEven)
            {
                result = result * b % modulus;
            }

            exponent >>= 1;
            if (!exponent.IsZero)
            {
                b = b * b % modulus;
            }
        }
        return result;
    }

    /// <summary>
    /// The square-free decomposition $p = \operatorname{lc}(p) \prod_i a_i^i$ over a field of characteristic $0$ (Yun's
    /// algorithm): monic, pairwise coprime, square-free $a_i$ of positive degree, listed by increasing multiplicity $i$.
    /// </summary>
    public static IReadOnlyList<FactorPower<Polynomial<T>>> SquarefreeDecomposition<T>(Polynomial<T> p)
    {
        RequireField(p.Domain, "square-free decomposition");
        if (p.Domain.Characteristic != 0)
        {
            throw new NotSupportedException("Yun's algorithm needs characteristic 0; use PolynomialRing<T>.SquareFreeFactorization over finite fields.");
        }

        if (p.IsZero)
        {
            throw new ArgumentException("The zero polynomial has no factorisation.", nameof(p));
        }

        var result = new List<FactorPower<Polynomial<T>>>();
        var f = p.MakeMonic();
        if (f.Degree < 1)
        {
            return result;
        }

        var d = f.Derivative();
        var g = Gcd(f, d);
        var b = f / g;
        var e = d / g - b.Derivative();
        for (int i = 1; b.Degree > 0; i++)
        {
            var ai = Gcd(b, e);
            b /= ai;
            e = e / ai - b.Derivative();
            if (ai.Degree > 0)
            {
                result.Add(new(ai, i));
            }
        }
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Square-free decomposition", string.Join(" ", result.Select(x => $@"\left({x.Factor.ToLatex()}\right)^{{{x.Multiplicity}}}")), "square-free factorisation");
        }

        return result;
    }

    private static T Power<T>(ICoefficientRing<T> f, T x, int k)
    {
        T p = f.One;
        var b = x;
        while (k > 0)
        {
            if ((k & 1) == 1)
            {
                p = f.Multiply(p, b);
            }

            k >>= 1;
            if (k > 0)
            {
                b = f.Multiply(b, b);
            }
        }
        return p;
    }

    private static void RequireField<T>(ICoefficientRing<T> domain, string operation)
    {
        if (!domain.IsField)
        {
            throw new InvalidOperationException($"The {operation} of polynomials needs a coefficient field; {domain} is not one.");
        }
    }

    /// <summary>Long division in a type that is its own field (<see cref="FieldOf{T}"/>).</summary>
    public static (T[] Quotient, T[] Remainder) DivRem<T>(ReadOnlySpan<T> a, ReadOnlySpan<T> b)
        where T : INumberBase<T>, IDivisionOperators<T, T, T>, ISubtractionOperators<T, T, T>
        => DivRem<T, FieldOf<T>>(a, b);
}

/// <summary>
/// Ring operations as a value: the bridge from runtime structures (a ring chosen at run time, e.g. $\mathbb{Z}/n$ with a
/// runtime $n$) to the shared kernels. Implement it on a struct so the JIT specialises the kernel per implementation.
/// </summary>
/// <typeparam name="T">The element type.</typeparam>
public interface IRingValues<T>
{
    /// <summary>The additive identity.</summary>
    T Zero { get; }
    /// <summary>$a + b$.</summary>
    T Add(T a, T b);
    /// <summary>$a - b$.</summary>
    T Subtract(T a, T b);
    /// <summary>$a \cdot b$.</summary>
    T Multiply(T a, T b);
    /// <summary>True for the additive identity.</summary>
    bool IsZero(T a);
}

/// <summary>The value form of a static ring witness <typeparamref name="TRing"/> (no state, no cost).</summary>
public readonly struct RingValuesOf<T, TRing> : IRingValues<T> where TRing : IRingOps<T>
{
    /// <inheritdoc/>
    public T Zero => TRing.Zero;
    /// <inheritdoc/>
    public T Add(T a, T b) => TRing.Add(a, b);
    /// <inheritdoc/>
    public T Subtract(T a, T b) => TRing.Subtract(a, b);
    /// <inheritdoc/>
    public T Multiply(T a, T b) => TRing.Multiply(a, b);
    /// <inheritdoc/>
    public bool IsZero(T a) => TRing.IsZero(a);
}

/// <summary>
/// The coefficient kernels of a domain whose operations are a static witness: run with the struct
/// <see cref="RingValuesOf{T, TRing}"/>, so the JIT specialises and inlines them instead of calling the domain interface.
/// </summary>
internal interface IPolynomialKernels<T>
{
    T[] Multiply(ReadOnlySpan<T> a, ReadOnlySpan<T> b);
    (T[] Quotient, T[] Remainder) DivRemByUnit(ReadOnlySpan<T> a, ReadOnlySpan<T> b, T leadInverse);
}
