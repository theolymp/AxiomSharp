using System.Numerics;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.AlgebraicStructures;

/// <summary>
/// A matrix computed by a power series: the value, a proven bound for the error of every entry, and whether the value is
/// exact (the series terminated, e.g. for a nilpotent argument).
/// </summary>
/// <param name="Value">The (approximate or exact) matrix.</param>
/// <param name="ErrorBound">Upper bound for $|\text{entry} - \text{true entry}|$, the same for all entries; $0$ if exact.</param>
/// <param name="Terms">The number of series terms summed.</param>
public sealed record MatrixSeriesResult(Matrix<Rational> Value, Rational ErrorBound, int Terms)
{
    /// <summary>True if the series terminated and <see cref="Value"/> is exact.</summary>
    public bool IsExact => ErrorBound.IsZero;
}

/// <summary>
/// Exponential and logarithm of rational square matrices by their power series, exact when the series terminates and
/// otherwise with a proven error bound.
/// </summary>
/// <remarks>
/// <para>The bounds use the maximum row sum norm $\|A\|_\infty = \max_i \sum_j |a_{ij}|$, which is submultiplicative
/// ($\|AB\|_\infty \le \|A\|_\infty \|B\|_\infty$) and bounds every entry ($|a_{ij}| \le \|A\|_\infty$).</para>
/// <para><b>Exponential.</b> $e^{A} = \sum_{k \ge 0} A^k / k!$. If $A$ is nilpotent ($A^n = 0$ for an $n \times n$ matrix) the
/// sum is finite and exact. Otherwise, with $s = \|A\|_\infty$ and $N + 2 \gt s$, the remainder satisfies
/// $\big\|\sum_{k \gt N} A^k/k!\big\|_\infty \le \frac{s^{N+1}}{(N+1)!} \sum_{j \ge 0} \left(\frac{s}{N+2}\right)^j
/// = \frac{s^{N+1}}{(N+1)!} \cdot \frac{1}{1 - s/(N+2)}$.</para>
/// <para><b>Logarithm.</b> $\log A$ is exact when $X = A - I$ is nilpotent ($A$ unipotent): the series
/// $\log(I + X) = \sum_{k \ge 1} (-1)^{k+1} X^k / k$ is then finite. Otherwise it is evaluated in the atanh form
/// $\log A = 2\,\operatorname{atanh} W = 2 \sum_{k \ge 0} W^{2k+1}/(2k+1)$ with $W = (A - I)(A + I)^{-1}$ (computed exactly).
/// For $q = \|X\|_\infty \le \tfrac12$ one has $W = X(2I + X)^{-1}$ and $\|W\|_\infty \le q/(2 - q) \le \tfrac13$. $W$ and the
/// powers are rounded; with $\tilde W$ the rounded $W$, $\delta$ a bound for the norm of one rounding error and
/// $r = \|\tilde W\|_\infty$:
/// $\|\operatorname{atanh}W - \operatorname{atanh}\tilde W\|_\infty \le \|W - \tilde W\|_\infty/(1 - \rho^2)$ with
/// $\rho = r + \delta$; every computed power is within $2\delta$ of the exact power of $\tilde W$, so $N$ terms add at most
/// $2N\delta$; and the tail after $\tilde W^{2N+1}/(2N+1)$ is at most $r^{2N+3}/((2N+3)(1 - r^2))$.</para>
/// <para><b>Logarithm far from $I$.</b> For $\|A - I\|_\infty \gt \tfrac12$ the principal logarithm (eigenvalues of $\log A$ with
/// imaginary part in $(-\pi, \pi)$) exists when $A$ has no real eigenvalue $\le 0$, which is checked exactly with a Sturm
/// sequence of the characteristic polynomial $\chi_A$. Inverse scaling and squaring takes square roots $B_0 = A$,
/// $B_{k+1} \approx B_k^{1/2}$ until $\|B_s - I\|_\infty \le \tfrac12$. Each root comes from the Denman–Beavers iteration
/// $Y_0 = B$, $Z_0 = I$, $Y_{j+1} = \tfrac12(Y_j + Z_j^{-1})$, $Z_{j+1} = \tfrac12(Z_j + Y_j^{-1})$ ($Y_j \to B^{1/2}$,
/// $Z_j \to B^{-1/2}$), computed in the commutative algebra $\mathbb{Q}[A] \cong \mathbb{Q}[t]/(\chi_A)$ with rounded rational
/// coefficients, so every iterate is a polynomial in $A$ and all of them commute. The rounding is made exact by the
/// correction factors $C_k = B_k B_{k+1}^{-2}$ (computed exactly, $C_k \approx I$):
/// $A = C_0 C_1^2 C_2^4 \cdots C_{s-1}^{2^{s-1}} B_s^{2^s}$ holds exactly, and for commuting factors near $I$ resp. near
/// principal roots</para>
/// <para>$$\log A = 2^s \log B_s + \sum_{k=0}^{s-1} 2^k \log C_k .$$</para>
/// <para>Each logarithm on the right is the atanh series above, computed to
/// $d + \lceil \log_{10}(2^{s+1}(s+1)) \rceil + 2$ digits, so that the total error stays below $10^{-d}$; the result is rounded
/// to $d + 3$ digits (included in the bound).</para>
/// <para>For an exact closed form of $e^{At}$ with irrational entries ($e^{\alpha t}$, $\cos\beta t$, …) use
/// <see cref="GeneralLinearGroup.ExponentialClosedForm"/>, which applies the Jordan decomposition of the LinearAlgebra module.</para>
/// </remarks>
public static class MatrixSeries
{
    /// <summary>The maximum row sum norm $\|A\|_\infty$.</summary>
    public static Rational RowSumNorm(Matrix<Rational> a)
    {
        var norm = Rational.Zero;
        for (int i = 0; i < a.Rows; i++)
        {
            var sum = Rational.Zero;
            for (int j = 0; j < a.Columns; j++)
            {
                sum += Rational.Abs(a[i, j]);
            }

            if (sum > norm)
            {
                norm = sum;
            }
        }
        return norm;
    }

    /// <summary>The smallest $k \le n$ with $A^k = 0$, or <c>null</c> if $A$ is not nilpotent (then $A^n \ne 0$).</summary>
    public static int? NilpotencyIndex(Matrix<Rational> a)
    {
        RequireSquare(a);
        var power = Matrix<Rational>.Identity(a.Rows);
        for (int k = 1; k <= a.Rows; k++)
        {
            power = power.Multiply(a);
            if (power.IsZero)
            {
                return k;
            }
        }
        return a.Rows == 0 ? 0 : null;
    }

    /// <summary>
    /// $e^{A}$: exact for nilpotent $A$, otherwise summed until the remainder bound is below $10^{-d}$ with $d$ =
    /// <see cref="EvaluationContext.Digits"/>.
    /// </summary>
    public static MatrixSeriesResult Exp(Matrix<Rational> a, EvaluationContext? context = null)
    {
        RequireSquare(a);
        int n = a.Rows;
        var digits = (context ?? EvaluationContext.Empty).Digits;
        var tolerance = Rational.Pow(new Rational(10), -digits);
        var nilpotent = NilpotencyIndex(a);
        var result = Matrix<Rational>.Identity(n);
        var term = Matrix<Rational>.Identity(n);
        if (nilpotent is { } m)
        {
            for (int k = 1; k < m; k++)
            {
                term = term.Multiply(a).ScalarMultiply(new Rational(1, k));
                result = result.Add(term);
            }
            Steps.Add($"A^{m} = 0: the exponential series ends after {m} terms and is exact", rule: "nilpotent exponential");
            return new MatrixSeriesResult(result, Rational.Zero, m);
        }
        var s = RowSumNorm(a);
        var sPower = Rational.One;          // s^N / N!
        for (int k = 1; ; k++)
        {
            term = term.Multiply(a).ScalarMultiply(new Rational(1, k));
            result = result.Add(term);
            sPower *= s / k;
            if (k + 2 <= 2 * s)
            {
                continue;   // the geometric bound needs s/(N+2) < 1/2
            }

            var bound = sPower * s / (k + 1) / (1 - s / (k + 2));
            if (bound < tolerance)
            {
                Steps.AddFormula($"Exponential series after {k + 1} terms, ‖A‖∞ = {s}",
                    $@"\left\|\sum_{{j > {k}}} \frac{{A^j}}{{j!}}\right\|_\infty \le {LatexFormatter.Format(RationalMath.Round(bound, digits + 5))}",
                    rule: "remainder bound", approximate: true);
                return new MatrixSeriesResult(result, bound, k + 1);
            }
        }
    }

    /// <summary>
    /// The principal $\log A$: exact for unipotent $A$ ($X = A - I$ nilpotent), by the atanh series for
    /// $\|X\|_\infty \le \tfrac12$, and otherwise by inverse scaling and squaring (see the class remarks); the error is below
    /// $10^{-d}$ with $d$ = <see cref="EvaluationContext.Digits"/>.
    /// </summary>
    /// <exception cref="ArgumentException">$A$ is singular or has a real eigenvalue $\le 0$ (no real principal logarithm).</exception>
    public static MatrixSeriesResult Log(Matrix<Rational> a, EvaluationContext? context = null)
    {
        RequireSquare(a);
        int n = a.Rows;
        var digits = (context ?? EvaluationContext.Empty).Digits;
        var x = a.Subtract(Matrix<Rational>.Identity(n));
        if (NilpotencyIndex(x) is { } m)
        {
            var sum = new Matrix<Rational>(n, n);
            var power = Matrix<Rational>.Identity(n);
            for (int k = 1; k < m; k++)
            {
                power = power.Multiply(x);
                sum = sum.Add(power.ScalarMultiply(new Rational(k % 2 == 1 ? 1 : -1, k)));
            }

            Steps.Add($"(A - I)^{m} = 0: the logarithm series ends after {m - 1} terms and is exact", rule: "unipotent logarithm");
            return new MatrixSeriesResult(sum, Rational.Zero, Math.Max(m - 1, 0));
        }

        // the final rounding to digits + 3 decimals is part of the bound
        var result = RowSumNorm(x) <= new Rational(1, 2)
            ? LogNearIdentity(a, digits + 1)
            : LogByInverseScaling(a, digits + 1);
        var value = result.Value.Map(v => RationalMath.Round(v, digits + 3));
        return new MatrixSeriesResult(value, result.ErrorBound + Rational.Pow(new Rational(10), -(digits + 3)), result.Terms);
    }

    /// <summary>
    /// $\log B = 2\,\operatorname{atanh}\bigl((B - I)(B + I)^{-1}\bigr)$ for $\|B - I\|_\infty \le \tfrac12$ with rounded powers and
    /// a proven error bound below $10^{-d}$ (see the class remarks).
    /// </summary>
    private static MatrixSeriesResult LogNearIdentity(Matrix<Rational> b, int digits)
    {
        int n = b.Rows;
        var identity = Matrix<Rational>.Identity(n);
        var exact = b.Subtract(identity).Multiply(b.Add(identity).Inverse());
        var tolerance = Rational.Pow(new Rational(10), -digits);
        // guard digits for the accumulated rounding errors: 2 (N + 1) delta with N <= 2 d terms and delta = n 10^-work
        int work = digits + 2 + (int)Math.Ceiling(Math.Log10(8.0 * Math.Max(n, 1) * (digits + 1)));
        var delta = new Rational(n) * Rational.Pow(new Rational(10), -work);
        Matrix<Rational> Round(Matrix<Rational> m) => m.Map(v => RationalMath.Round(v, work));

        var w = Round(exact);
        var r = RationalMath.Round(RowSumNorm(w), work) + delta;
        var rSquared = r * r;
        var square = Round(w.Multiply(w));
        var power = w;
        var sum = w;
        var rPower = r * rSquared;     // r^(2N+3) for the current N, rounded up
        for (int k = 1; ; k++)
        {
            var tail = rPower / (2 * k + 1) / (1 - rSquared);
            if (tail < tolerance / 4)
            {
                // k - 1 = N terms after the first
                var error = 2 * (delta / (1 - rSquared) + new Rational(2 * k) * delta + tail);
                Steps.AddFormula($"Series of atanh W with W = (B − I)(B + I)^(−1), {k} terms",
                    $@"\text{{error}} \le {LatexFormatter.Format(RationalMath.Round(error, digits + 5))}",
                    rule: "remainder bound", approximate: true);
                return new MatrixSeriesResult(sum.ScalarMultiply(new Rational(2)), error, k);
            }

            power = Round(power.Multiply(square));
            var term = new Rational(1, 2 * k + 1);
            sum = sum.Add(power.Map(v => RationalMath.Round(v * term, work)));
            rPower = RationalMath.Round(rPower * rSquared, work) + delta / n;
        }
    }

    /// <summary>
    /// Inverse scaling and squaring: repeated principal square roots (Denman–Beavers, kept as polynomials in $A$) until the root
    /// is within $\tfrac12$ of $I$, with the exact correction factors $C_k = B_k B_{k+1}^{-2}$.
    /// </summary>
    private static MatrixSeriesResult LogByInverseScaling(Matrix<Rational> a, int digits)
    {
        int n = a.Rows;
        var ring = RationalPolynomials.Ring;
        var chi = a.CharacteristicPolynomial();
        if (chi[0].IsZero)
        {
            throw new ArgumentException("A is singular: it has no logarithm.", nameof(a));
        }

        if (HasNonPositiveRealRoot(chi))
        {
            throw new ArgumentException("A has a real eigenvalue ≤ 0: there is no real principal logarithm.", nameof(a));
        }

        var identity = Matrix<Rational>.Identity(n);
        var powers = new Matrix<Rational>[n];
        powers[0] = identity;
        for (int k = 1; k < n; k++)
        {
            powers[k] = powers[k - 1].Multiply(a);
        }

        Matrix<Rational> Eval(Polynomial<Rational> p)
        {
            var m = new Matrix<Rational>(n, n);
            for (int k = 0; k <= p.Degree; k++)
            {
                if (!p[k].IsZero)
                {
                    m = m.Add(powers[k].ScalarMultiply(p[k]));
                }
            }

            return m;
        }
        Polynomial<Rational> Mod(Polynomial<Rational> p) => ring.DivideWithRemainder(p, chi).Remainder;
        Polynomial<Rational> Inv(Polynomial<Rational> p)
        {
            var (g, s, _) = ring.ExtendedGcd(p, chi);
            if (g.Degree != 0)
            {
                throw new ArgumentException("A square-root iterate is singular.", nameof(a));
            }

            return Mod(ring.Scale(1 / g[0], s));
        }
        using var section = Steps.Section("Inverse scaling and squaring: log A = Σ 2^k log C_k + 2^s log B_s");
        // rounding the coefficients of a polynomial in A is amplified by the powers of A: if a correction factor is not
        // close to I, repeat with more guard digits
        for (int work = digits + 10, attempt = 0; ; work *= 2, attempt++)
        {
            Polynomial<Rational> Round(Polynomial<Rational> p) => ring.Create(p.Coefficients.Select(c => RationalMath.Round(c, work)));
            var tolerance = Rational.Pow(new Rational(10), -(work - 4));
            var half = new Rational(1, 2);
            var b = Mod(ring.X);
            var corrections = new List<Matrix<Rational>>();
            var accurate = true;
            while (accurate && RowSumNorm(Eval(b).Subtract(identity)) > half)
            {
                if (corrections.Count == 64)
                {
                    throw new ArgumentException("The square-root iteration did not approach I.", nameof(a));
                }

                // Denman–Beavers: Y_{j+1} = (Y_j + Z_j^{-1})/2, Z_{j+1} = (Z_j + Y_j^{-1})/2 -> B^{1/2}, B^{-1/2}
                Polynomial<Rational> y = b, z = ring.One;
                for (int j = 0; j < 200; j++)
                {
                    var yNext = Round(ring.Scale(half, ring.Add(y, Inv(z))));
                    var zNext = Round(ring.Scale(half, ring.Add(z, Inv(y))));
                    bool done = ring.Subtract(yNext, y).Coefficients.All(c => Rational.Abs(c) < tolerance);
                    (y, z) = (yNext, zNext);
                    if (done)
                    {
                        break;
                    }
                }
                var c = Eval(Mod(ring.Multiply(b, Inv(Mod(ring.Multiply(y, y))))));
                accurate = RowSumNorm(c.Subtract(identity)) < half;
                corrections.Add(c);
                b = y;
                Steps.Add($"Square root {corrections.Count} by the Denman–Beavers iteration; exact correction C = B / (B^(1/2))^2 ≈ I", rule: "inverse scaling and squaring");
            }

            if (!accurate)
            {
                if (attempt == 4)
                {
                    throw new ArgumentException("The square roots are not accurate enough; the matrix is too ill-conditioned.", nameof(a));
                }

                continue;
            }

            int s = corrections.Count;
            var weight = BigInteger.Pow(2, s);
            int extra = (int)Math.Ceiling(BigInteger.Log10(weight * 2 * (s + 1))) + 2;
            var root = LogNearIdentity(Eval(b), digits + extra);
            var value = root.Value.ScalarMultiply(new Rational(weight));
            var bound = root.ErrorBound * new Rational(weight);
            int terms = root.Terms;
            for (int k = 0; k < s; k++)
            {
                var part = LogNearIdentity(corrections[k], digits + extra);
                var w = new Rational(BigInteger.Pow(2, k));
                value = value.Add(part.Value.ScalarMultiply(w));
                bound += part.ErrorBound * w;
                terms += part.Terms;
            }
            Steps.AddFormula($"{s} square roots", $@"\log A = 2^{{{s}}} \log B_{{{s}}} + \sum_{{k<{s}}} 2^k \log C_k", rule: "inverse scaling and squaring",
                approximate: true);
            return new MatrixSeriesResult(value, bound, terms);
        }
    }


    /// <summary>True if $p$ has a real root in $(-\infty, 0]$ (Sturm sequence of the square-free part).</summary>
    private static bool HasNonPositiveRealRoot(Polynomial<Rational> p)
    {
        var ring = RationalPolynomials.Ring;
        if (p[0].IsZero)
        {
            return true;
        }

        var f = ring.DivideExact(p, ring.Gcd(p, p.Derivative()));
        var sturm = new List<Polynomial<Rational>> { f, f.Derivative() };
        while (sturm[^1].Degree > 0)
        {
            sturm.Add(ring.AdditiveInverse(ring.DivideWithRemainder(sturm[^2], sturm[^1]).Remainder));
        }

        var bound = Rational.One + f.Coefficients.Take(f.Degree).Select(c => Rational.Abs(c / f.LeadingCoefficient)).DefaultIfEmpty(Rational.Zero).Max();
        int Variations(Rational x)
        {
            int count = 0, last = 0;
            foreach (var q in sturm)
            {
                if (q.IsZero)
                {
                    continue;
                }

                int sign = q.Evaluate(x).Numerator.Sign;
                if (sign == 0)
                {
                    continue;
                }

                if (last != 0 && sign != last)
                {
                    count++;
                }

                last = sign;
            }
            return count;
        }
        return Variations(-bound) - Variations(Rational.Zero) > 0;
    }

    private static void RequireSquare(Matrix<Rational> a)
    {
        if (a.Rows != a.Columns)
        {
            throw new ArgumentException("The matrix must be square.", nameof(a));
        }
    }
}
