using System.Numerics;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.AlgebraicStructures;

public static partial class MatrixSeries
{
    /// <summary>
    /// $\sin A = \sum_{k \ge 0} (-1)^k A^{2k+1}/(2k+1)!$: exact for nilpotent $A$, otherwise with a proven error below $10^{-d}$,
    /// $d$ = <see cref="EvaluationContext.Digits"/>.
    /// </summary>
    public static MatrixSeriesResult Sin(Matrix<Rational> a, EvaluationContext? context = null)
    {
        RequireSquare(a);
        return Series(a, a.Multiply(a).ScalarMultiply(-1), k => 2 * k * (2 * k + 1), false, Digits(context), "sine");
    }

    /// <summary>
    /// $\cos A = \sum_{k \ge 0} (-1)^k A^{2k}/(2k)!$: exact for nilpotent $A$, otherwise with a proven error below $10^{-d}$,
    /// $d$ = <see cref="EvaluationContext.Digits"/>.
    /// </summary>
    public static MatrixSeriesResult Cos(Matrix<Rational> a, EvaluationContext? context = null)
    {
        RequireSquare(a);
        return Series(Matrix<Rational>.Identity(a.Rows), a.Multiply(a).ScalarMultiply(-1), k => (2 * k - 1) * (2 * k), false,
            Digits(context), "cosine");
    }

    /// <summary>
    /// $\sinh A = \sum_{k \ge 0} A^{2k+1}/(2k+1)!$: exact for nilpotent $A$, otherwise with a proven error below $10^{-d}$,
    /// $d$ = <see cref="EvaluationContext.Digits"/>.
    /// </summary>
    public static MatrixSeriesResult Sinh(Matrix<Rational> a, EvaluationContext? context = null)
    {
        RequireSquare(a);
        return Series(a, a.Multiply(a), k => 2 * k * (2 * k + 1), false, Digits(context), "hyperbolic sine");
    }

    /// <summary>
    /// $\cosh A = \sum_{k \ge 0} A^{2k}/(2k)!$: exact for nilpotent $A$, otherwise with a proven error below $10^{-d}$,
    /// $d$ = <see cref="EvaluationContext.Digits"/>.
    /// </summary>
    public static MatrixSeriesResult Cosh(Matrix<Rational> a, EvaluationContext? context = null)
    {
        RequireSquare(a);
        return Series(Matrix<Rational>.Identity(a.Rows), a.Multiply(a), k => (2 * k - 1) * (2 * k), false, Digits(context),
            "hyperbolic cosine");
    }

    /// <summary>
    /// The principal square root $X$ of $A$ ($X^2 = A$, every eigenvalue of $X$ with positive real part), with a proven error
    /// below $10^{-d}$, $d$ = <see cref="EvaluationContext.Digits"/>; exact (bound $0$) for unipotent $A$ and when the entries of
    /// a rational root are recovered from the iterate. <see cref="MatrixSeriesResult.Terms"/> counts the iteration steps.
    /// </summary>
    /// <remarks>
    /// <para>The Denman–Beavers iteration runs in $\mathbb{Q}[A]$, so the approximation $Y$ is a polynomial in $A$. The bound is
    /// checked afterwards with exact arithmetic. Let $R = Y^2 - A$, $M = (2Y)^{-1}$, $\eta = \|RM\|_\infty$,
    /// $m = \|M\|_\infty$ and $4 m \eta \lt 1$. The matrix $Y - E$ is a square root of $A$ if $E = RM + E^2 M$. The map
    /// $G(E) = RM + E^2 M$ sends the ball $\|E\|_\infty \le 2\eta$ of $\mathbb{C}[A]$ into itself
    /// ($\eta + 4 m \eta^2 \le 2\eta$) and contracts it ($\|G(E) - G(F)\|_\infty \le 4 m \eta \|E - F\|_\infty$), so it has a
    /// fixed point there: a square root $X = Y - E$ with $\|X - Y\|_\infty \le 2\eta$.</para>
    /// <para>$X$ is the principal root: $E$ commutes with $Y$, so the eigenvalues of $X$ are differences $\mu - \varepsilon$ of
    /// eigenvalues of $Y$ and $E$ with $|\varepsilon| \le 2\eta$, and it is checked exactly (Routh array of
    /// $\chi_Y(2\eta - z)$) that every $\mu$ has $\operatorname{Re}\mu \gt 2\eta$.</para>
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// $A$ is singular or has a real eigenvalue $\lt 0$ (decided exactly with a Sturm sequence), or is too ill-conditioned for the
    /// iteration. Singular matrices are rejected even where a square root exists.
    /// </exception>
    public static MatrixSeriesResult Sqrt(Matrix<Rational> a, EvaluationContext? context = null)
    {
        RequireSquare(a);
        int n = a.Rows;
        var digits = Digits(context);
        var identity = Matrix<Rational>.Identity(n);
        if (n == 0)
        {
            return new MatrixSeriesResult(identity, Rational.Zero, 0);
        }

        var x = a.Subtract(identity);
        if (NilpotencyIndex(x) is { } m)
        {
            // (I + X)^(1/2) = sum of binomial(1/2, k) X^k, finite for nilpotent X
            var sum = identity;
            var power = identity;
            var binomial = Rational.One;
            for (int k = 1; k < m; k++)
            {
                binomial *= new Rational(3 - 2 * k, 2 * k);
                power = power.Multiply(x);
                sum = sum.Add(power.ScalarMultiply(binomial));
            }

            Steps.Add($"(A - I)^{m} = 0: the binomial series of the square root ends and is exact", rule: "unipotent square root");
            return new MatrixSeriesResult(sum, Rational.Zero, m);
        }

        // sqrt(A) = 10^k sqrt(A / 100^k) keeps the iteration for very large entries near 1
        if (DecimalDigits(RowSumNorm(a)) is var size and > 20)
        {
            int k = size / 2;
            var scale = Rational.Pow(new Rational(10), k);
            var scaled = Sqrt(a.ScalarMultiply(1 / (scale * scale)), (context ?? EvaluationContext.Empty).WithDigits(digits + k));
            return new MatrixSeriesResult(scaled.Value.ScalarMultiply(scale), scaled.ErrorBound * scale, scaled.Terms);
        }

        var chi = a.CharacteristicPolynomial();
        if (chi[0].IsZero)
        {
            throw new ArgumentException("A is singular: the principal square root is computed for invertible matrices only.", nameof(a));
        }

        if (HasNonPositiveRealRoot(chi))
        {
            throw new ArgumentException("A has a real eigenvalue < 0: there is no real principal square root.", nameof(a));
        }

        var algebra = new PolynomialsIn(a, chi);
        var ten = new Rational(10);
        // the coefficients of a polynomial in A are multiplied by powers of A up to A^(n-1)
        int work = digits + 12 + (n * DecimalDigits(RowSumNorm(a)));
        for (int attempt = 0; attempt < 5; attempt++, work *= 2)
        {
            var (p, steps) = algebra.SquareRoot(algebra.Mod(RationalPolynomials.Ring.X), work);
            var y = algebra.Eval(p);

            var tolerance = Rational.Pow(ten, -(digits + 4));
            var candidate = y.Map(v => Simplest(v, tolerance));
            if (candidate.Multiply(candidate).Equals(a) && EigenvaluesRightOf(candidate, Rational.Zero))
            {
                Steps.Add("The rational matrix recovered from the iterate squares to A exactly", rule: "exact square root");
                return new MatrixSeriesResult(candidate, Rational.Zero, steps);
            }

            if (y.CharacteristicPolynomial()[0].IsZero)
            {
                continue;
            }

            var inverse = y.ScalarMultiply(new Rational(2)).Inverse();
            var eta = RowSumNorm(y.Multiply(y).Subtract(a).Multiply(inverse));
            if (4 * RowSumNorm(inverse) * eta >= Rational.One)
            {
                continue;
            }

            var radius = RoundUp(2 * eta, digits + 8);
            if (radius >= Rational.Pow(ten, -(digits + 1)) || !EigenvaluesRightOf(y, radius))
            {
                continue;
            }

            var bound = radius + Rational.Pow(ten, -(digits + 3));
            Steps.AddFormula($"Denman–Beavers iteration, {steps} steps; bound from the exact residual Y² − A",
                $@"\|Y - A^{{1/2}}\|_\infty \le {LatexFormatter.Format(RationalMath.Round(radius, digits + 10))}",
                rule: "residual bound", approximate: true);
            return new MatrixSeriesResult(y.Map(v => RationalMath.Round(v, digits + 3)), bound, steps);
        }

        throw new ArgumentException("The square root is not accurate enough; the matrix is too ill-conditioned.", nameof(a));
    }

    /// <summary>
    /// The principal power $A^{p/q} = \exp\bigl(\tfrac pq \log A\bigr)$ with a proven error below $10^{-d}$,
    /// $d$ = <see cref="EvaluationContext.Digits"/>. Exact (bound $0$) for integer exponents (negative ones need an invertible
    /// $A$), unipotent $A$, and when $A^{p/q}$ is a rational matrix that is recovered from an approximation (see the remarks).
    /// $A^{1/2}$ is <see cref="Sqrt"/>.
    /// </summary>
    /// <remarks>
    /// <para><b>Exact roots.</b> With $p/q$ in lowest terms and $up + vq = 1$, the principal root is
    /// $A^{1/q} = (A^{p/q})^u A^v$, so $A^{p/q}$ is rational exactly when $X = A^{1/q}$ is. Then $\det X^q = \det A$, so
    /// $\det A$ must be the $q$-th power of a rational number; only then is $X$ looked for. The entries of an approximation of
    /// $X$ are replaced by simple fractions, and the candidate is accepted if exact arithmetic proves both $X^q = A$ and that
    /// every eigenvalue $\mu$ of $X$ has $|\arg \mu| \lt \pi/q$, which makes it the principal root. For the latter a rational
    /// $t \lt \tan(\pi/q)$ is chosen (checked by $\operatorname{Im}(1 + it)^j \gt 0$ for $j \le q$), and a Routh array shows
    /// that all roots of $\chi_X\bigl(w/(t+i)\bigr) \chi_X\bigl(w/(t-i)\bigr)$ lie in $\operatorname{Re} w \gt 0$, that is,
    /// $|\operatorname{Im} \mu| \lt t \operatorname{Re} \mu$. Then $p/q$ gives $X^p$, exactly.</para>
    /// <para>A root is not found, and the result is approximate, if $q \gt 64$, if a denominator of $X$ is too large for the
    /// working precision (about $10^{100}$ at most), or if an eigenvalue has an argument within about $2^{-60}$ of $\pi/q$.</para>
    /// <para><b>Error bound.</b> With $L = \log A$, its approximation $\tilde L$, $r = p/q$, $M = r \tilde L$ and
    /// $\eta \ge |r| \, \|L - \tilde L\|_\infty$ ($n$ times the entrywise bound of <see cref="Log"/>):
    /// $\|e^{M} - e^{rL}\|_\infty \le \eta \, e^{\|M\|_\infty + \eta}$. The exponential of $M$ is summed with its own bound,
    /// and $e$ is replaced by a larger rational number.</para>
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// The exponent is not an integer and $A$ is singular or has a real eigenvalue $\lt 0$; or the exponent is a negative integer
    /// and $A$ is singular.
    /// </exception>
    public static MatrixSeriesResult Pow(Matrix<Rational> a, Rational exponent, EvaluationContext? context = null)
    {
        RequireSquare(a);
        if (exponent.IsInteger)
        {
            return new MatrixSeriesResult(IntegerPower(a, exponent.Numerator), Rational.Zero, 0);
        }

        if (exponent == new Rational(1, 2))
        {
            return Sqrt(a, context);
        }

        var (p, q) = (exponent.Numerator, exponent.Denominator);
        if (q == 2 && DeterminantIsPower(a, 2, out _))
        {
            var root = Sqrt(a, context);
            if (root.IsExact)
            {
                return root with { Value = IntegerPower(root.Value, p) };
            }
        }

        var log = Log(a, context);
        if (!log.IsExact && q <= MaxRootIndex && DeterminantIsPower(a, (int)q, out var determinant)
            && RationalRoot(a, (int)q, determinant, log, context) is { } exact)
        {
            return exact with { Value = IntegerPower(exact.Value, p) };
        }

        int n = a.Rows;
        var digits = Digits(context);
        var ten = new Rational(10);
        var absolute = Rational.Abs(exponent);
        if (!log.IsExact)
        {
            // request enough more digits of the logarithm to make up for the factor |r| n e^||M||
            var size = absolute * (RowSumNorm(log.Value) + n * log.ErrorBound);
            int extra = (int)Rational.Ceiling(new Rational(4343, 10000) * (size + 2)).Numerator
                + DecimalDigits(absolute * n) + 3;
            log = Log(a, (context ?? EvaluationContext.Empty).WithDigits(digits + extra));
        }

        var scaled = log.Value.ScalarMultiply(exponent);
        var series = Series(Matrix<Rational>.Identity(n), scaled, k => k, true, digits + 1, "exponential");

        if (log.IsExact && series.IsExact)
        {
            return series;
        }

        var eta = absolute * n * log.ErrorBound;
        var propagated = Rational.Zero;
        if (!eta.IsZero)
        {
            int power = (int)Rational.Ceiling(RowSumNorm(scaled) + eta).Numerator;
            propagated = RoundUp(eta * Rational.Pow(new Rational(2718281829, 1000000000), power), digits + 8);
        }

        var total = propagated + series.ErrorBound + Rational.Pow(ten, -(digits + 3));
        Steps.AddFormula("Power as exp(r log A) with the error of the logarithm carried through",
            $@"\text{{error}} \le {LatexFormatter.Format(RationalMath.Round(total, digits + 10))}", rule: "error propagation",
            approximate: true);
        return new MatrixSeriesResult(series.Value.Map(v => RationalMath.Round(v, digits + 3)), total, log.Terms + series.Terms);
    }

    private const int MaxRootIndex = 64;

    /// <summary>True if $\det A$ is the $k$-th power of a positive rational number (or $0$), returned in <paramref name="root"/>.</summary>
    private static bool DeterminantIsPower(Matrix<Rational> a, int k, out Rational root)
    {
        var chi = a.CharacteristicPolynomial();
        var determinant = chi[0] / chi.LeadingCoefficient * (a.Rows % 2 == 0 ? 1 : -1);
        root = Rational.Zero;
        if (determinant.Numerator.Sign < 0)
        {
            return false;
        }

        root = new Rational(RationalMath.IntegerRoot(determinant.Numerator, k), RationalMath.IntegerRoot(determinant.Denominator, k));
        return Rational.Pow(root, k) == determinant;
    }

    /// <summary>
    /// The principal $q$-th root of $A$ if it is found to be a rational matrix, proved by exact arithmetic (see the remarks of
    /// <see cref="Pow"/>); <c>null</c> otherwise. <paramref name="determinant"/> is the $q$-th root of $\det A$.
    /// </summary>
    private static MatrixSeriesResult? RationalRoot(Matrix<Rational> a, int q, Rational determinant, MatrixSeriesResult log,
        EvaluationContext? context)
    {
        // twice the number of digits expected in a denominator of the root, from the size of A
        BigInteger denominator = 1;
        for (int i = 0; i < a.Rows; i++)
        {
            for (int j = 0; j < a.Columns; j++)
            {
                denominator *= a[i, j].Denominator / BigInteger.GreatestCommonDivisor(denominator, a[i, j].Denominator);
            }
        }

        int height = DecimalDigits(new Rational(denominator)) + (a.Rows * DecimalDigits(RowSumNorm(a)));
        int digits = Math.Clamp((2 * height) + 12, 20, 200);
        // the logarithm at hand usually suffices: a candidate is verified exactly, its precision only decides whether it is found
        var scale = new Rational(1, q);
        int needed = digits + (int)Rational.Ceiling(new Rational(4343, 10000) * (RowSumNorm(log.Value) * scale + 1)).Numerator
            + DecimalDigits(a.Rows) + 2;
        if (needed > Digits(context))
        {
            log = Log(a, (context ?? EvaluationContext.Empty).WithDigits(needed));
        }

        var approximation = Series(Matrix<Rational>.Identity(a.Rows), log.Value.ScalarMultiply(scale), k => k, true, digits + 1,
            "exponential");
        var tolerance = Rational.Pow(new Rational(10), -digits);
        var candidate = approximation.Value.Map(v => Simplest(v, tolerance));

        // the determinant is compared first: it rejects a wrong candidate before its large powers are formed
        var chi = candidate.CharacteristicPolynomial();
        if (chi[0] / chi.LeadingCoefficient * (a.Rows % 2 == 0 ? 1 : -1) != determinant
            || !IsPrincipalRootSpectrum(candidate, q)
            || !IntegerPower(candidate, q).Equals(a))
        {
            return null;
        }

        Steps.Add($"The rational matrix X recovered from the approximation satisfies X^{q} = A exactly and has its eigenvalues in |arg| < π/{q}",
            rule: "exact root");
        return new MatrixSeriesResult(candidate, Rational.Zero, approximation.Terms);
    }

    /// <summary>True if it is proved that every eigenvalue $\mu$ of <paramref name="x"/> has $|\arg \mu| \lt \pi/q$, $q \ge 2$.</summary>
    private static bool IsPrincipalRootSpectrum(Matrix<Rational> x, int q)
    {
        if (q == 2)
        {
            return EigenvaluesRightOf(x, Rational.Zero);
        }

        // bisection towards tan(pi/q) <= sqrt(3) from below; a sector inside the one of angle pi/q is enough
        Rational low = Rational.Zero, high = new(2);
        for (int step = 1; step <= 64; step++)
        {
            var mid = (low + high) / 2;
            if (IsBelowTan(mid, q))
            {
                low = mid;
            }
            else
            {
                high = mid;
            }

            if (step % 8 == 0 && !low.IsZero && EigenvaluesInSector(x, low))
            {
                return true;
            }
        }

        return false;
    }

    // for 0 < t < 2 the argument a of 1 + it is below pi/2, so q a < pi exactly when (1 + it)^j, j <= q, all lie above the axis
    private static bool IsBelowTan(Rational t, int q)
    {
        Rational re = Rational.One, im = Rational.Zero;
        for (int j = 1; j <= q; j++)
        {
            (re, im) = (re - (im * t), im + (re * t));
            if (im.Numerator.Sign <= 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// True if every eigenvalue $\mu$ of <paramref name="x"/> has $|\operatorname{Im}\mu| \lt t \operatorname{Re}\mu$: with
    /// $\chi_X(w/(t+i))(t+i)^n = P(w) + iQ(w)$, all roots of $P^2 + Q^2$ (the numbers $\mu(t+i)$ and their conjugates) lie in
    /// the open right half-plane.
    /// </summary>
    private static bool EigenvaluesInSector(Matrix<Rational> x, Rational t)
    {
        var ring = RationalPolynomials.Ring;
        var chi = x.CharacteristicPolynomial();
        var real = new Rational[chi.Degree + 1];
        var imaginary = new Rational[chi.Degree + 1];
        Rational re = Rational.One, im = Rational.Zero;     // (t + i)^(n - k)
        for (int k = chi.Degree; k >= 0; k--)
        {
            (real[k], imaginary[k]) = (chi[k] * re, chi[k] * im);
            (re, im) = ((re * t) - im, re + (im * t));
        }

        var p = ring.Create(real);
        var s = ring.Create(imaginary);
        var product = ring.Add(ring.Multiply(p, p), ring.Multiply(s, s));
        // w -> -w turns the right half-plane into the left one
        return IsHurwitz(ring.Create(product.Coefficients.Select((c, k) => k % 2 == 0 ? c : -c)));
    }

    private static int Digits(EvaluationContext? context) => (context ?? EvaluationContext.Empty).Digits;

    // at least log10(v + 1) for v >= 0, from the bit length, so that no size of v overflows
    private static int DecimalDigits(Rational v) => (int)(Rational.Ceiling(v).Numerator.GetBitLength() * 30103 / 100000) + 1;

    private static Rational RoundUp(Rational x, int places) => RationalMath.Round(x, places) + Rational.Pow(new Rational(10), -places);

    private static Matrix<Rational> IntegerPower(Matrix<Rational> a, BigInteger exponent)
    {
        if (exponent.Sign < 0)
        {
            if (a.CharacteristicPolynomial()[0].IsZero)
            {
                throw new ArgumentException("A is singular: it has no negative powers.", nameof(a));
            }

            a = a.Inverse();
            exponent = -exponent;
        }

        var result = Matrix<Rational>.Identity(a.Rows);
        while (exponent > 0)
        {
            if (!exponent.IsEven)
            {
                result = result.Multiply(a);
            }

            exponent >>= 1;
            if (exponent > 0)
            {
                a = a.Multiply(a);
            }
        }

        return result;
    }

    /// <summary>
    /// The sum of $T_0$ = <paramref name="first"/>, $T_k = T_{k-1} S / p_k$ with $S$ = <paramref name="step"/> and increasing
    /// $p_k$ = <paramref name="divisor"/>. For nilpotent $S$ the sum is exact. Otherwise every term is rounded and, with
    /// $b = \|S\|_\infty$ and $\delta$ a bound for the norm of one rounding error, the error of the computed $T_k$ is at most
    /// $e_k = e_{k-1} b / p_k + \delta$, $e_0 = \delta$. The exact terms satisfy $\|T_k\|_\infty \le u_k = u_{k-1} b / p_k$,
    /// $u_0 = \|T_0\|_\infty$, so once $p_{N+2} \ge 2b$ the tail after $T_N$ is at most $u_{N+1}/(1 - b/p_{N+2})$. The bound is
    /// $\sum_{k \le N} e_k$ plus the tail plus the final rounding.
    /// </summary>
    private static MatrixSeriesResult Series(Matrix<Rational> first, Matrix<Rational> step, Func<int, int> divisor, bool exponential,
        int digits, string name)
    {
        int n = first.Rows;
        if (NilpotencyIndex(step) is { } m)
        {
            var total = first;
            var next = first;
            for (int k = 1; k < m; k++)
            {
                next = next.Multiply(step).ScalarMultiply(new Rational(1, divisor(k)));
                total = total.Add(next);
            }

            Steps.Add($"Nilpotent argument: the {name} series ends after {Math.Max(m, 1)} terms and is exact", rule: "nilpotent series");
            return new MatrixSeriesResult(total, Rational.Zero, Math.Max(m, 1));
        }

        var ten = new Rational(10);
        var b = RowSumNorm(step);
        var tolerance = Rational.Pow(ten, -digits) / 2;
        // the terms grow like e^b (exponential) or e^sqrt(b) before they decay
        var growth = exponential ? b.ToDouble() : Math.Sqrt(b.ToDouble());
        var (s, denominator) = OverCommonDenominator(step);
        for (int work = digits + 10 + (int)Math.Ceiling(0.4343 * growth); ; work += 20 + (work / 2))
        {
            // fixed point with a unit of at most 10^-work
            var one = BigInteger.One << (int)Math.Ceiling(work * 3.321928094887363);
            var delta = n * Rational.Pow(ten, -work);
            var (start, common) = OverCommonDenominator(first);
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    start[i, j] = start[i, j] * one / common;
                }
            }

            var term = start;
            var sum = (BigInteger[,])start.Clone();
            var error = delta;
            var errors = delta;
            var size = RoundUp(RowSumNorm(first), work);
            for (int k = 1; ; k++)
            {
                var factor = new Rational(1, divisor(k));
                term = Quotient(Product(term, s), denominator * divisor(k));
                AddTo(sum, term);
                error = RoundUp((error * b * factor) + delta, work);
                errors += error;
                size = RoundUp(size * b * factor, work);
                if (errors >= tolerance)
                {
                    break;      // too few guard digits
                }

                if (divisor(k + 2) < 2 * b)
                {
                    continue;
                }

                var tail = size * b / divisor(k + 1) / (1 - (b / divisor(k + 2)));
                if (errors + tail < tolerance)
                {
                    var bound = RoundUp(errors + tail, work) + Rational.Pow(ten, -(digits + 3));
                    Steps.AddFormula($"Series of the {name}, {k + 1} terms",
                        $@"\text{{error}} \le {LatexFormatter.Format(RationalMath.Round(bound, digits + 5))}",
                        rule: "remainder bound", approximate: true);
                    return new MatrixSeriesResult(FromFixed(sum, one).Map(v => RationalMath.Round(v, digits + 3)), bound, k + 1);
                }
            }
        }
    }

    /// <summary>The first continued-fraction convergent of <paramref name="value"/> within <paramref name="tolerance"/>.</summary>
    private static Rational Simplest(Rational value, Rational tolerance)
    {
        BigInteger p0 = 0, p1 = 1, q0 = 1, q1 = 0;
        var x = value;
        while (true)
        {
            var floor = Rational.Floor(x).Numerator;
            (p0, p1) = (p1, (floor * p1) + p0);
            (q0, q1) = (q1, (floor * q1) + q0);
            var convergent = new Rational(p1, q1);
            if (Rational.Abs(convergent - value) <= tolerance || x == new Rational(floor))
            {
                return convergent;
            }

            x = 1 / (x - new Rational(floor));
        }
    }

    /// <summary>
    /// True if every eigenvalue of <paramref name="y"/> has real part above <paramref name="shift"/>: all roots of
    /// $\chi_Y(\text{shift} - z)$ lie in the open left half-plane, decided by the exact Routh array.
    /// </summary>
    private static bool EigenvaluesRightOf(Matrix<Rational> y, Rational shift)
    {
        var ring = RationalPolynomials.Ring;
        var chi = y.CharacteristicPolynomial();
        var argument = ring.Create(new[] { shift, -Rational.One });
        var q = ring.Create(new[] { chi[chi.Degree] });
        for (int k = chi.Degree - 1; k >= 0; k--)
        {
            q = ring.Add(ring.Multiply(q, argument), ring.Create(new[] { chi[k] }));
        }

        return IsHurwitz(q);
    }

    /// <summary>True if every root of <paramref name="q"/> lies in the open left half-plane, by the exact Routh array.</summary>
    private static bool IsHurwitz(Polynomial<Rational> q)
    {
        // rows of the Routh array: coefficients of every second power, highest first
        int degree = q.Degree;
        var upper = Enumerable.Range(0, (degree / 2) + 1).Select(i => q[degree - (2 * i)]).ToArray();
        var lower = Enumerable.Range(0, (degree + 1) / 2).Select(i => q[degree - 1 - (2 * i)]).ToArray();
        int sign = q[degree].Numerator.Sign;
        for (int row = 1; row <= degree; row++)
        {
            if (lower[0].Numerator.Sign != sign)
            {
                return false;
            }

            var ratio = upper[0] / lower[0];
            var next = Enumerable.Range(0, upper.Length - 1)
                .Select(i => upper[i + 1] - (i + 1 < lower.Length ? ratio * lower[i + 1] : Rational.Zero))
                .ToArray();
            (upper, lower) = (lower, next);
        }

        return true;
    }

    /// <summary>The algebra $\mathbb{Q}[A] \cong \mathbb{Q}[t]/(\chi_A)$ of the polynomials in one matrix.</summary>
    private sealed class PolynomialsIn
    {
        private readonly Matrix<Rational>[] _powers;
        private readonly Polynomial<Rational> _chi;

        public PolynomialsIn(Matrix<Rational> a, Polynomial<Rational> chi)
        {
            _chi = chi;
            _powers = new Matrix<Rational>[a.Rows];
            _powers[0] = Matrix<Rational>.Identity(a.Rows);
            for (int k = 1; k < a.Rows; k++)
            {
                _powers[k] = _powers[k - 1].Multiply(a);
            }
        }

        public Matrix<Rational> Eval(Polynomial<Rational> p)
        {
            var m = new Matrix<Rational>(_powers.Length, _powers.Length);
            for (int k = 0; k <= p.Degree; k++)
            {
                if (!p[k].IsZero)
                {
                    m = m.Add(_powers[k].ScalarMultiply(p[k]));
                }
            }

            return m;
        }

        public Polynomial<Rational> Mod(Polynomial<Rational> p) => RationalPolynomials.Ring.DivideWithRemainder(p, _chi).Remainder;

        /// <summary>
        /// The inverse of $p$ modulo $\chi_A$: the linear system $\sum_j u_j \, t^j p \equiv 1$, cleared of denominators and
        /// solved exactly by fraction-free (Bareiss) Gauss-Jordan elimination. Unlike the extended Euclidean algorithm over
        /// $\mathbb{Q}$ its intermediate integers are minors of the system, so they stay small.
        /// </summary>
        public Polynomial<Rational> Inverse(Polynomial<Rational> p)
        {
            var ring = RationalPolynomials.Ring;
            int n = _chi.Degree;
            var reduced = Mod(p);
            var column = new Rational[n];
            for (int i = 0; i < n; i++)
            {
                column[i] = reduced[i];
            }

            var system = new Rational[n, n];
            BigInteger common = 1;
            for (int j = 0; j < n; j++)
            {
                for (int i = 0; i < n; i++)
                {
                    system[i, j] = column[i];
                    common *= column[i].Denominator / BigInteger.GreatestCommonDivisor(common, column[i].Denominator);
                }

                // column := t * column modulo chi
                var lead = column[n - 1] / _chi.LeadingCoefficient;
                for (int i = n - 1; i >= 0; i--)
                {
                    column[i] = (i > 0 ? column[i - 1] : Rational.Zero) - lead * _chi[i];
                }
            }

            var m = new BigInteger[n][];
            for (int i = 0; i < n; i++)
            {
                m[i] = new BigInteger[n + 1];
                for (int j = 0; j < n; j++)
                {
                    m[i][j] = system[i, j].Numerator * (common / system[i, j].Denominator);
                }
            }

            m[0][n] = common;
            if (!Eliminate(m))
            {
                throw new ArgumentException("A square-root iterate is singular.");
            }

            return ring.Create(Enumerable.Range(0, n).Select(i => new Rational(m[i][n], m[i][i])));
        }

        /// <summary>
        /// Denman–Beavers: $Y_{j+1} = (Y_j + Z_j^{-1})/2$, $Z_{j+1} = (Z_j + Y_j^{-1})/2$ with $Y_0 = B$, $Z_0 = I$, so
        /// $Y_j \to B^{1/2}$; coefficients rounded to <paramref name="work"/> digits.
        /// </summary>
        public (Polynomial<Rational> Root, int Steps) SquareRoot(Polynomial<Rational> b, int work)
        {
            var ring = RationalPolynomials.Ring;
            Polynomial<Rational> Round(Polynomial<Rational> p) => ring.Create(p.Coefficients.Select(c => RationalMath.Round(c, work)));
            var tolerance = Rational.Pow(new Rational(10), -(work - 4));
            var half = new Rational(1, 2);
            Polynomial<Rational> y = b, z = ring.One;
            int j = 0;
            while (j < 200)
            {
                var yNext = Round(ring.Scale(half, ring.Add(y, Inverse(z))));
                var zNext = Round(ring.Scale(half, ring.Add(z, Inverse(y))));
                bool done = ring.Subtract(yNext, y).Coefficients.All(c => Rational.Abs(c) < tolerance);
                (y, z) = (yNext, zNext);
                j++;
                if (done)
                {
                    break;
                }
            }

            return (y, j);
        }
    }
}
