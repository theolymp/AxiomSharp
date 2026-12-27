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
/// Functions of rational square matrices (exponential, logarithm, trigonometric and hyperbolic functions, principal square
/// root and powers), exact where the method terminates and otherwise with a proven error bound.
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
/// powers are kept in fixed point (integers over one power of two, no gcd per operation); $W$ is solved exactly for $A$
/// rounded two places beyond the working precision, which moves it by less than the rounding. With $\tilde W$ the computed
/// $W$ (within $2\delta$ of $W$), $\delta$ a bound for the norm of one rounding error and
/// $r = \|\tilde W\|_\infty$:
/// $\|\operatorname{atanh}W - \operatorname{atanh}\tilde W\|_\infty \le \|W - \tilde W\|_\infty/(1 - \rho^2)$ with
/// $\rho = r + 2\delta$; every computed power is within $2\delta$ of the exact power of $\tilde W$, so $N$ terms add at most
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
/// <para>For a root $Y$ with $\kappa = \|C - I\|_\infty$ it is checked exactly (Routh array) that every eigenvalue of $Y$ has
/// real part above $\kappa \|Y\|_\infty$, so that the sum is the principal logarithm and not another branch.</para>
/// <para>For an exact closed form of $e^{At}$ with irrational entries ($e^{\alpha t}$, $\cos\beta t$, …) use
/// <see cref="GeneralLinearGroup.ExponentialClosedForm"/>, which applies the Jordan decomposition of the LinearAlgebra module.</para>
/// </remarks>
public static partial class MatrixSeries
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
        var tolerance = Rational.Pow(new Rational(10), -digits);
        // guard digits for the accumulated rounding errors: 2 (N + 2) delta with N <= 2 d terms and delta = n 10^-work
        int work = digits + 2 + (int)Math.Ceiling(Math.Log10(8.0 * Math.Max(n, 1) * (digits + 1)));
        var delta = new Rational(n) * Rational.Pow(new Rational(10), -work);
        // fixed point with a unit of at most 10^-work
        var one = BigInteger.One << (int)Math.Ceiling(work * 3.321928094887363);

        // W = (B' + I)^(-1) (B' - I), solved exactly for B' = B rounded to work + 2 places: ||(B + I)^(-1)|| <= 2/3, so
        // ||W(B') - W(B)|| <= ||B' - B||, and with the truncation of W the computed W is within 2 delta of W(B)
        var (m, common) = OverCommonDenominator(b.Map(v => RationalMath.Round(v, work + 2)));
        var system = new BigInteger[n][];
        for (int i = 0; i < n; i++)
        {
            system[i] = new BigInteger[2 * n];
            for (int j = 0; j < n; j++)
            {
                system[i][j] = i == j ? m[i, j] + common : m[i, j];
                system[i][n + j] = i == j ? m[i, j] - common : m[i, j];
            }
        }

        if (!Eliminate(system))
        {
            throw new ArgumentException("B + I is singular.", nameof(b));
        }

        var w = new BigInteger[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                w[i, j] = system[i][n + j] * one / system[i][i];
            }
        }

        var r = RationalMath.Round(new Rational(LargestRowSum(w), one), work) + 2 * delta;
        var rSquared = r * r;
        var square = Quotient(Product(w, w), one);
        var power = w;
        var sum = (BigInteger[,])w.Clone();
        var rPower = r * rSquared;     // r^(2N+3) for the current N, rounded up
        for (int k = 1; ; k++)
        {
            var tail = rPower / (2 * k + 1) / (1 - rSquared);
            if (tail < tolerance / 4)
            {
                // k - 1 = N terms after the first
                var error = 2 * (2 * delta / (1 - rSquared) + new Rational(2 * k) * delta + tail);
                Steps.AddFormula($"Series of atanh W with W = (B − I)(B + I)^(−1), {k} terms",
                    $@"\text{{error}} \le {LatexFormatter.Format(RationalMath.Round(error, digits + 5))}",
                    rule: "remainder bound", approximate: true);
                return new MatrixSeriesResult(FromFixed(sum, one).ScalarMultiply(new Rational(2)), error, k);
            }

            power = Quotient(Product(power, square), one);
            AddTo(sum, Quotient(power, 2 * k + 1));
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
        var algebra = new PolynomialsIn(a, chi);
        using var section = Steps.Section("Inverse scaling and squaring: log A = Σ 2^k log C_k + 2^s log B_s");
        // rounding the coefficients of a polynomial in A is amplified by the powers of A: if a correction factor is not
        // close to I, repeat with more guard digits
        for (int work = digits + 10, attempt = 0; ; work *= 2, attempt++)
        {
            var half = new Rational(1, 2);
            var b = algebra.Mod(ring.X);
            var corrections = new List<Matrix<Rational>>();
            var accurate = true;
            while (accurate && RowSumNorm(algebra.Eval(b).Subtract(identity)) > half)
            {
                if (corrections.Count == 64)
                {
                    throw new ArgumentException("The square-root iteration did not approach I.", nameof(a));
                }

                var (y, its) = algebra.SquareRoot(b, work);
                var c = algebra.Eval(algebra.Mod(ring.Multiply(b, algebra.Inverse(algebra.Mod(ring.Multiply(y, y))))));
                // B = C Y^2. If every eigenvalue of Y has real part above kappa ||Y|| with kappa = ||C - I||, then Y is the principal
                // root of Y^2, |arg y| < pi/2 - kappa and |arg c| <= asin(kappa) < 2 kappa, so log B = log C + 2 log Y is principal
                var kappa = RowSumNorm(c.Subtract(identity));
                var root2 = algebra.Eval(y);
                accurate = kappa < half && EigenvaluesRightOf(root2, RoundUp(kappa * RowSumNorm(root2), work));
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
            var root = LogNearIdentity(algebra.Eval(b), digits + extra);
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
