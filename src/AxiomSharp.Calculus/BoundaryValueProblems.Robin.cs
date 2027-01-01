namespace AxiomSharp.Calculus;

/// <summary>
/// A homogeneous boundary condition $\alpha\,y + \beta\,y' = 0$ at one end of an interval (Robin condition); $\beta = 0$ is a
/// Dirichlet and $\alpha = 0$ a Neumann condition. Example: heat loss $y'(L) + h\,y(L) = 0$ is <c>new(h, 1)</c> at the right end.
/// </summary>
/// <param name="ValueCoefficient">$\alpha$.</param>
/// <param name="DerivativeCoefficient">$\beta$.</param>
public readonly record struct RobinCondition(Rational ValueCoefficient, Rational DerivativeCoefficient)
{
    /// <summary>$y = 0$.</summary>
    public static RobinCondition Dirichlet => new(Rational.One, Rational.Zero);

    /// <summary>$y' = 0$.</summary>
    public static RobinCondition Neumann => new(Rational.Zero, Rational.One);

    /// <summary>No equation: the smaller (bounded) solution at a singular end, for example at $x = 0$ in Bessel's equation. Only for <see cref="BoundaryValueProblems.SturmLiouvilleCertified"/>.</summary>
    public static RobinCondition Bounded => default;

    /// <summary>Whether this is <see cref="Bounded"/>.</summary>
    public bool IsBounded => ValueCoefficient.IsZero && DerivativeCoefficient.IsZero;
}

/// <summary>An eigenvalue of a Sturm–Liouville problem known to a guaranteed accuracy.</summary>
/// <param name="Index">$n = 1, 2, \dots$ in increasing order.</param>
/// <param name="Eigenvalue">The approximation $\tilde\lambda_n$ (exact when <paramref name="ErrorBound"/> is $0$).</param>
/// <param name="ErrorBound">A bound for $|\lambda_n - \tilde\lambda_n|$.</param>
/// <param name="Frequency">$\tilde k$ with $\lambda = (p\,k^2 - q)/r$; for an eigenvalue below $-q/r$ it is $\tilde s$ with
/// $\lambda = -(p\,s^2 + q)/r$ (see <see cref="IsBelowPotential"/>).</param>
/// <param name="Eigenfunction">$y_n$ with the approximate frequency (unnormalised).</param>
/// <param name="IsBelowPotential"><c>true</c> if $\lambda_n \lt -q/r$ (exponential instead of oscillating eigenfunction).</param>
public sealed record ApproximateEigenpair(int Index, Rational Eigenvalue, Rational ErrorBound, Rational Frequency, Expression Eigenfunction,
    bool IsBelowPotential = false);

/// <summary>The spectrum of a Sturm–Liouville problem with Robin conditions (see <see cref="BoundaryValueProblems.SturmLiouville(Expression, Rational, RobinCondition, RobinCondition, int, Rational?, Rational?, Rational?, Rational?, EvaluationContext?)"/>).</summary>
/// <param name="CharacteristicFunction">$D(k)$ in the variable <paramref name="FrequencyVariable"/>: the eigenvalues
/// $\lambda \gt -q/r$ are $\lambda = (p\,k^2 - q)/r$ for the roots $k \gt 0$ of $D(k) = 0$ (exact).</param>
/// <param name="FrequencyVariable">The variable $k$.</param>
/// <param name="EigenvalueOfFrequency">$\lambda(k) = (p\,k^2 - q)/r$.</param>
/// <param name="Eigenpairs">The first eigenvalues in increasing order with error bounds.</param>
public sealed partial record RobinSpectrum(Expression CharacteristicFunction, Expression FrequencyVariable, Expression EigenvalueOfFrequency,
    IReadOnlyList<ApproximateEigenpair> Eigenpairs);

public static partial class BoundaryValueProblems
{
    /// <summary>
    /// The first <paramref name="count"/> eigenvalues of $-(p\,y')' - q\,y = \lambda\,r\,y$ on $[0, L]$ with constants $p, r \gt 0$, $q$
    /// and Robin conditions $\alpha_0 y(0) + \beta_0 y'(0) = 0$, $\alpha_1 y(L) + \beta_1 y'(L) = 0$.
    /// </summary>
    /// <remarks>
    /// <para>With $k^2 = (\lambda r + q)/p \gt 0$ the solution satisfying the left condition is $y = \beta_0k\cos kx - \alpha_0\sin kx$;
    /// the right condition gives the exact characteristic equation
    /// $D(k) = (\alpha_1\beta_0 - \alpha_0\beta_1)\,k\cos kL - (\alpha_0\alpha_1 + \beta_0\beta_1k^2)\sin kL = 0$, a transcendental
    /// equation such as $\tan kL = -k$ for $y(0) = 0$, $y'(L) + y(L) = 0$. $k = 0$ ($y = \beta_0 - \alpha_0x$) is an eigenvalue iff
    /// $\alpha_0(\alpha_1L + \beta_1) = \alpha_1\beta_0$, and $k^2 = -s^2 \lt 0$ ($y = \beta_0s\cosh sx - \alpha_0\sinh sx$) iff
    /// $(\alpha_1\beta_0 - \alpha_0\beta_1)\,s\cosh sL = (\alpha_0\alpha_1 - \beta_0\beta_1s^2)\sinh sL$ has a root $s \gt 0$
    /// (possible for "wrong-sign" conditions; all such roots lie below an explicit bound).</para>
    /// <para>The roots are isolated by the Prüfer angle: with $y = \rho\sin\theta$, $p\,y' = \rho\cos\theta$ and
    /// $\theta(0) \in [0, \pi)$ fixed by the left condition, $\theta(L; \lambda)$ increases strictly with $\lambda$ and equals
    /// $m\pi + \varphi$ ($m$ the number of zeros of $y$ in $(0, L]$, $\varphi \in [0, \pi)$ the angle of $(p\,y'(L), y(L))$ modulo
    /// $\pi$), so $N(\lambda) = \#\{n \ge 0 : \theta_b + n\pi \lt \theta(L; \lambda)\} = m + [\varphi \gt \theta_b]$
    /// ($\theta_b \in (0, \pi]$ the angle of $(-\alpha_1p, \beta_1)$) is the exact number of eigenvalues below $\lambda$. Intervals are
    /// halved until each holds one eigenvalue, so no eigenvalue is missed however close two of them lie, and then
    /// bisected on the sign of $D(k)/k$. A sign is only used when $|D|$ exceeds the evaluation error of
    /// <see cref="RationalMath"/> at <c>context.Digits</c> digits, so the returned bound
    /// $|\lambda - \tilde\lambda| \le \frac pr\,2k_{\max}\,\delta$ ($\delta$ the half width of the final bracket) is rigorous.
    /// Pure Dirichlet/Neumann ends are delegated to the exact
    /// <see cref="SturmLiouville(Expression, Expression, BoundaryCondition, BoundaryCondition, int, Expression?, Expression?, Expression?)"/>
    /// (error bound $0$ up to the evaluation of $\pi$).</para>
    /// </remarks>
    public static RobinSpectrum SturmLiouville(Expression x, Rational length, RobinCondition left, RobinCondition right, int count = 5,
        Rational? p = null, Rational? q = null, Rational? r = null, Rational? tolerance = null, EvaluationContext? context = null)
    {
        var xn = VariableNames.Of(x);
        if (!length.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(length), "L must be positive.");
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        var (pp, qq, rr) = (p ?? Rational.One, q ?? Rational.Zero, r ?? Rational.One);
        if (!pp.IsPositive || !rr.IsPositive)
        {
            throw new ArgumentException("p and r must be positive.");
        }

        var (a0, b0, a1, b1) = (left.ValueCoefficient, left.DerivativeCoefficient, right.ValueCoefficient, right.DerivativeCoefficient);
        if ((a0.IsZero && b0.IsZero) || (a1.IsZero && b1.IsZero))
        {
            throw new ArgumentException("A boundary condition has α = β = 0.");
        }

        var ctx = context ?? EvaluationContext.Empty;
        int digits = Math.Max(ctx.Digits, 20);
        var tol = tolerance ?? Rational.Pow(10, -Math.Min(15, digits - 5));
        var eps = Rational.Pow(10, -digits);

        var cc = a1 * b0 - a0 * b1;   // coefficient of k cos kL
        var pc = a0 * a1;             // constant part of the coefficient of sin kL
        var qc = b0 * b1;             // k² part
        var kv = Expression.Variable("k");
        var lc = C(length);
        var characteristic = (C(cc) * kv * Expression.Cos(lc * kv) - (C(pc) + C(qc) * kv * kv) * Expression.Sin(lc * kv)).Tidy();
        var lambdaOfK = ((C(pp) * kv * kv - C(qq)) / C(rr)).Tidy();
        Steps.AddFormula("Solution satisfying the left condition", $"y = {LatexFormatter.Format(b0)}\\,k\\cos kx - {LatexFormatter.Format(a0)}\\sin kx, \\quad k^2 = \\frac{{\\lambda r + q}}{{p}}", "Sturm–Liouville");
        Steps.AddFormula("Characteristic equation (right condition)", $"{characteristic.ToLatex()} = 0", "Robin condition");

        var pairs = new List<ApproximateEigenpair>();
        bool simple = (a0.IsZero || b0.IsZero) && (a1.IsZero || b1.IsZero);
        if (simple)
        {
            var kind = (RobinCondition c) => c.DerivativeCoefficient.IsZero ? BoundaryCondition.Dirichlet : BoundaryCondition.Neumann;
            var exact = SturmLiouville(x, C(length), kind(left), kind(right), count, C(pp), C(qq), C(rr));
            foreach (var e in exact)
            {
                var value = e.Eigenvalue.Evaluate(ctx.WithDigits(digits));
                var k = RationalMath.Sqrt((value * rr + qq) / pp, digits);
                pairs.Add(new ApproximateEigenpair(pairs.Count + 1, value, eps * 10 * (1 + Rational.Abs(value)), k, e.Eigenfunction));
            }
            return new RobinSpectrum(characteristic, kv, lambdaOfK, pairs);
        }

        // eigenvalues below -q/r: roots s > 0 of G(s) = C - (P/s - Q s) tanh(sL)   (G(0) = C - P L)
        Rational? G(Rational s)
        {
            var th = RationalMath.Tanh(s * length, digits);
            var value = cc - (pc / s - qc * s) * th;
            var error = (Rational.Abs(pc / s) + Rational.Abs(qc * s) + 1) * eps * 4;
            return Rational.Abs(value) > error ? value : null;
        }
        // eigenvalues above -q/r: roots k > 0 of E(k) = D(k)/k = C cos kL - (P/k + Q k) sin kL
        Rational? E(Rational k)
        {
            var value = cc * RationalMath.Cos(k * length, digits) - (pc / k + qc * k) * RationalMath.Sin(k * length, digits);
            var error = (Rational.Abs(cc) + Rational.Abs(pc / k) + Rational.Abs(qc * k) + 1) * eps * 4;
            return Rational.Abs(value) > error ? value : null;
        }

        // Prüfer counting: with y = ρ sin θ, p y' = ρ cos θ and θ(0) ∈ [0, π), θ(L; λ) = mπ + φ (m = number of zeros of y in (0, L],
        // φ = angle of (p y'(L), y(L)) mod π) increases strictly with λ, and N(λ) = #{n ≥ 0 : θ_b + nπ < θ(L)} = m + [φ > θ_b] is the
        // exact number of eigenvalues below λ (θ_b ∈ (0, π] the angle of (-α₁p, β₁)).
        int Count(int m, Rational c, Rational d)
        {
            if (d.IsZero || b1.IsZero)
            {
                return m;   // φ = 0, or θ_b = π
            }

            if (d.IsNegative)
            {
                (c, d) = (-c, -d);
            }

            return c / d < -a1 * pp / b1 ? m + 1 : m;   // cot φ < cot θ_b
        }
        var pi = RationalMath.Pi(digits);
        int CountAbove(Rational k)   // y = β₀k cos kx - α₀ sin kx = R sin(kx + ψ₀), ψ₀ ∈ [0, π)
        {
            var psi0 = b0.IsZero ? Rational.Zero
                : b0.IsPositive ? RationalMath.Atan2(b0 * k, -a0, digits) : RationalMath.Atan2(-b0 * k, a0, digits);
            var total = k * length + psi0;
            var m = Rational.Floor(total / pi);
            var rest = total - m * pi;
            return Count((int)m.Numerator, pp * k * RationalMath.Cos(rest, digits), RationalMath.Sin(rest, digits));
        }
        int CountBelow(Rational s)   // y / cosh sx = β₀s - α₀ tanh sx
        {
            var th = RationalMath.Tanh(s * length, digits);
            int m = !a0.IsZero && b0 * s / a0 is var t && t.IsPositive && t <= th ? 1 : 0;
            return Count(m, pp * s * (b0 * s * th - a0), b0 * s - a0 * th);
        }
        // λ = -q/r: y = β₀ - α₀x (exact)
        int belowCount = Count(!a0.IsZero && b0 / a0 is var t0 && t0.IsPositive && t0 <= length ? 1 : 0, -a0 * pp, b0 - a0 * length);
        bool zeroIsEigenvalue = (cc - pc * length).IsZero;
        Steps.Add($"Prüfer count: {belowCount} eigenvalue(s) below -q/r{(zeroIsEigenvalue ? ", and k = 0 is one" : "")}", null, "oscillation theorem");

        if (belowCount > 0)
        {
            var sMax = Rational.Max(qc.IsZero
                ? (cc.IsZero ? Rational.One : Rational.Abs(pc) / Rational.Abs(cc) + 1)
                : 4 * (Rational.Abs(cc) + Rational.Abs(pc)) / (3 * Rational.Abs(qc)) + 1, 1 / length);
            sMax = Certified(G, sMax, sMax / 7);
            for (int guard = 0; CountBelow(sMax) > 0 && guard < 200; guard++)
            {
                sMax = Certified(G, 2 * sMax, sMax / 7);
            }

            var below = new List<(Rational Lo, Rational Hi)>();
            Isolate(CountBelow, G, Rational.Zero, belowCount, sMax, CountBelow(sMax), below, 0);
            below.Reverse();   // larger s = smaller λ
            foreach (var (lo, hi) in below)
            {
                var (s, d) = Bisect(G, lo, hi, tol);
                var lambda = -(pp * s * s + qq) / rr;
                var sx = C(s) * x;
                var y = (C(b0 * s) * Expression.Function("cosh", sx) - C(a0) * Expression.Function("sinh", sx)).Tidy();
                pairs.Add(new ApproximateEigenpair(pairs.Count + 1, lambda, pp / rr * 2 * (s + d) * d, s, y, IsBelowPotential: true));
                Steps.AddValue($"Eigenvalue λ_{pairs.Count} below -q/r (s ∈ [{(s - d).ToDouble():G10}, {(s + d).ToDouble():G10}])", $"\\lambda_{{{pairs.Count}}}", lambda);
            }
        }
        if (zeroIsEigenvalue)
        {
            pairs.Add(new ApproximateEigenpair(pairs.Count + 1, -qq / rr, Rational.Zero, Rational.Zero, (C(b0) - C(a0) * x).Tidy()));
            Steps.Add($"k = 0 is an eigenvalue: λ = {-qq / rr}, y = {b0} - {a0}x", null, "Sturm–Liouville");
        }
        // above -q/r: cells of width π/(2L); every cell is subdivided until each part holds one eigenvalue by the count
        var step = pi / (2 * length);
        var above = new List<(Rational Lo, Rational Hi)>();
        int needed = count - pairs.Count;
        Rational a = Rational.Zero;
        int na = belowCount + (zeroIsEigenvalue ? 1 : 0);
        for (int guard = 0; above.Count < needed && guard < 100_000; guard++)
        {
            var b = Certified(E, a + step, step / 7);
            int nb = CountAbove(b);
            Isolate(CountAbove, E, a, na, b, nb, above, 0);
            (a, na) = (b, nb);
        }
        foreach (var (lo, hi) in above.Take(Math.Max(needed, 0)))
        {
            var (k, d) = Bisect(E, lo, hi, tol);
            var lambda = (pp * k * k - qq) / rr;
            var kx = C(k) * x;
            var y = (C(b0 * k) * Expression.Cos(kx) - C(a0) * Expression.Sin(kx)).Tidy();
            pairs.Add(new ApproximateEigenpair(pairs.Count + 1, lambda, pp / rr * 2 * (k + d) * d, k, y));
            Steps.AddValue($"Eigenvalue λ_{pairs.Count} (k ∈ [{(k - d).ToDouble():G15}, {(k + d).ToDouble():G15}])", $"\\lambda_{{{pairs.Count}}}", lambda);
        }
        return new RobinSpectrum(characteristic, kv, lambdaOfK, pairs.Take(count).ToList());
    }

    /// <summary>A point near <paramref name="x"/> (moved by fractions of <paramref name="shift"/>) where the sign of <paramref name="f"/> is certified.</summary>
    private static Rational Certified(Func<Rational, Rational?> f, Rational x, Rational shift)
    {
        for (int i = 1; f(x) is null; i++)
        {
            if (i > 60)
            {
                throw new InvalidOperationException("The eigenvalues could not be separated at the working precision; ask for more digits.");
            }

            x += shift / (7 * i + 3);
        }

        return x;
    }

    /// <summary>
    /// Splits $(a, b]$ by the exact eigenvalue count <paramref name="count"/> until every part holds one eigenvalue and
    /// <paramref name="f"/> has certified opposite signs at its ends (eigenvalues are simple roots); adds the brackets in increasing order.
    /// </summary>
    private static void Isolate(Func<Rational, int> count, Func<Rational, Rational?> f, Rational a, int na, Rational b, int nb,
        List<(Rational, Rational)> brackets, int depth)
    {
        int roots = Math.Abs(na - nb);
        if (roots == 0)
        {
            return;
        }

        if (roots == 1 && !a.IsZero && f(a) is { } fa && f(b) is { } fb && fa.IsPositive != fb.IsPositive)
        {
            brackets.Add((a, b));
            return;
        }
        if (depth > 400)
        {
            throw new InvalidOperationException("The eigenvalues could not be separated at the working precision; ask for more digits.");
        }

        var mid = (a + b) / 2;
        for (int i = 1; f(mid) is null; i++)
        {
            if (i > 60)
            {
                throw new InvalidOperationException("The eigenvalues could not be separated at the working precision; ask for more digits.");
            }

            mid = (a + b) / 2 + (b - a) / (4 * i + 3);
        }

        int nm = count(mid);
        Isolate(count, f, a, na, mid, nm, brackets, depth + 1);
        Isolate(count, f, mid, nm, b, nb, brackets, depth + 1);
    }

    /// <summary>Bisection with certified signs; returns the midpoint and the half width of the final bracket.</summary>
    private static (Rational Mid, Rational HalfWidth) Bisect(Func<Rational, Rational?> f, Rational lo, Rational hi, Rational tolerance)
    {
        var flo = f(lo)!.Value.IsPositive;
        while ((hi - lo) / 2 > tolerance)
        {
            var mid = (lo + hi) / 2;
            var fm = f(mid);
            if (fm is null)
            {
                break;   // |f(mid)| below the evaluation error: the root is within the current bracket
            }

            if (fm.Value.IsPositive == flo)
            {
                lo = mid;
            }
            else
            {
                hi = mid;
            }
        }
        return ((lo + hi) / 2, (hi - lo) / 2);
    }

    // ---- separation of variables with Robin ends -------------------------------------------------------------

    /// <summary>
    /// Heat equation $u_t = a^2u_{xx}$ on $[0, L]$ with $u(x, 0) = f(x)$ and Robin conditions
    /// $\alpha_0u + \beta_0u_x = v_0$ at $x = 0$, $\alpha_1u + \beta_1u_x = v_1$ at $x = L$ (constant $v_0$, $v_1$; for example
    /// Newton cooling $u_x(L) + h\,u(L) = h\,u_\infty$).
    /// </summary>
    /// <remarks>
    /// <para>$u = w + v$: the steady state $w = A + Bx$ solves $\alpha_0A + \beta_0B = v_0$,
    /// $\alpha_1A + (\alpha_1L + \beta_1)B = v_1$ (unique unless $k = 0$ is an eigenvalue), and
    /// $v = \sum_n c_n e^{-a^2\lambda_nt}X_n(x)$ with the eigenpairs $(\lambda_n, X_n)$ of $-X'' = \lambda X$ under the homogeneous
    /// conditions (see <see cref="SturmLiouville(Expression, Rational, RobinCondition, RobinCondition, int, Rational?, Rational?, Rational?, Rational?, EvaluationContext?)"/>)
    /// and the orthogonal projections $c_n = \int_0^L (f - w)X_n\,dx \big/ \int_0^L X_n^2\,dx$.</para>
    /// <para>The eigenvalues are roots of a transcendental equation and known to a certified bound, so the modes carry
    /// rational approximations of $\lambda_n$ and $c_n$ (accurate to about <c>context.Digits</c> digits);
    /// <see cref="SeparatedSolution.GeneralTerm"/> is <c>null</c>. The numerator integral uses the antiderivative of
    /// $(f - w)X_n$ (any polynomial $f$) and otherwise Romberg quadrature; the norm $\int_0^L X_n^2\,dx$ is closed-form.</para>
    /// </remarks>
    /// <exception cref="NotSupportedException">The stationary problem for $w$ is singular and the boundary values are not zero.</exception>
    public static SeparatedSolution HeatEquation(Expression f, Expression x, Expression t, Expression alpha, Rational length,
        RobinCondition left, RobinCondition right, int terms = 5, Rational? leftValue = null, Rational? rightValue = null,
        EvaluationContext? context = null)
        => RobinHeat(f, x, t, alpha, length, left, right, C(Rational.Zero), terms, leftValue, rightValue, context);

    /// <summary>
    /// Heat equation with a time-independent source, $u_t = a^2u_{xx} + q(x)$, and Robin conditions, otherwise as
    /// <see cref="HeatEquation(Expression, Expression, Expression, Expression, Rational, RobinCondition, RobinCondition, int, Rational?, Rational?, EvaluationContext?)"/>.
    /// The steady state is $w = Q + A + Bx$ with $Q'' = -q/a^2$, where $A$, $B$ satisfy
    /// $\alpha_0A + \beta_0B = v_0 - \alpha_0Q(0) - \beta_0Q'(0)$ and $\alpha_1A + (\alpha_1L + \beta_1)B = v_1 - \alpha_1Q(L) - \beta_1Q'(L)$.
    /// </summary>
    /// <param name="source">The source $q(x)$, independent of $t$; it must be continuous on $[0, L]$ (not checked). With a
    /// non-zero source, $q$ and $a$ must not contain further letters.</param>
    /// <param name="f">The initial value $u(x, 0)$.</param>
    /// <param name="x">The space variable.</param>
    /// <param name="t">The time variable.</param>
    /// <param name="alpha">The constant $a$ (diffusivity $a^2$).</param>
    /// <param name="length">The interval length $L$.</param>
    /// <param name="left">The condition at $x = 0$.</param>
    /// <param name="right">The condition at $x = L$.</param>
    /// <param name="terms">The number of series terms.</param>
    /// <param name="leftValue">The value $v_0$.</param>
    /// <param name="rightValue">The value $v_1$.</param>
    /// <param name="context">Accuracy of the numeric eigenvalues.</param>
    /// <exception cref="NotSupportedException">The source depends on $t$ or contains letters, no second antiderivative of it is
    /// found, or the stationary problem is singular ($k = 0$ is an eigenvalue).</exception>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]   // an int after the conditions means terms
    public static SeparatedSolution HeatEquation(Expression f, Expression x, Expression t, Expression alpha, Rational length,
        RobinCondition left, RobinCondition right, Expression source, int terms = 5, Rational? leftValue = null,
        Rational? rightValue = null, EvaluationContext? context = null)
        => RobinHeat(f, x, t, alpha, length, left, right, source, terms, leftValue, rightValue, context);

    private static SeparatedSolution RobinHeat(Expression f, Expression x, Expression t, Expression alpha, Rational length,
        RobinCondition left, RobinCondition right, Expression source, int terms, Rational? leftValue, Rational? rightValue,
        EvaluationContext? context)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(alpha);
        var particular = RobinParticular(source, x, t, alpha, length);
        var (w, modes) = RobinModes(f, x, length, left, right, terms, leftValue, rightValue, context, particular);
        Expression sum = w;
        foreach (var (pair, coefficient) in modes)
        {
            sum += C(coefficient) * Expression.Exp((-(alpha * alpha) * C(pair.Eigenvalue) * t).Tidy()) * pair.Eigenfunction;
        }

        Steps.AddFormula("Separation v = X(x) T(t)", "-X'' = \\lambda X \\ (\\text{Robin ends}), \\quad T' = -a^2\\lambda T", "separation of variables");
        var result = new SeparatedSolution(null, sum.Tidy(), terms, PolynomialSystems.IsZero(w) ? null : w);
        Steps.AddFormula("Solution", $"u = {result.PartialSum.ToLatex()} + \\dots", "superposition");
        return result;
    }

    /// <summary>
    /// Wave equation $u_{tt} = c^2u_{xx}$ on $[0, L]$ with $u(x, 0) = f$, $u_t(x, 0) = g$ and the Robin conditions of
    /// <see cref="HeatEquation(Expression, Expression, Expression, Expression, Rational, RobinCondition, RobinCondition, int, Rational?, Rational?, EvaluationContext?)"/>:
    /// $u = w + \sum_n T_n(t)X_n(x)$ with $T_n = c_n\cos(ck_nt) + \frac{d_n}{ck_n}\sin(ck_nt)$ for $\lambda_n = k_n^2 \gt 0$,
    /// $c_n\cosh(cs_nt) + \frac{d_n}{cs_n}\sinh(cs_nt)$ for $\lambda_n = -s_n^2 \lt 0$ and $c_n + d_nt$ for $\lambda_n = 0$, where $c_n$
    /// and $d_n$ are the projections of $f - w$ and $g$ onto $X_n$.
    /// </summary>
    public static SeparatedSolution WaveEquation(Expression f, Expression g, Expression x, Expression t, Expression c, Rational length,
        RobinCondition left, RobinCondition right, int terms = 5, Rational? leftValue = null, Rational? rightValue = null,
        EvaluationContext? context = null)
        => RobinWave(f, g, x, t, c, length, left, right, C(Rational.Zero), terms, leftValue, rightValue, context);

    /// <summary>
    /// Wave equation with a time-independent source, $u_{tt} = c^2u_{xx} + q(x)$, and Robin conditions, otherwise as
    /// <see cref="WaveEquation(Expression, Expression, Expression, Expression, Expression, Rational, RobinCondition, RobinCondition, int, Rational?, Rational?, EvaluationContext?)"/>;
    /// the steady state $w$ is that of the heat equation with a source, with $c$ in place of $a$.
    /// </summary>
    /// <remarks>The source $q(x)$ in <paramref name="source"/> is independent of $t$; it must be continuous on $[0, L]$
    /// (not checked). With a non-zero source, $q$ and $c$ must not contain further letters.</remarks>
    /// <exception cref="NotSupportedException">The source depends on $t$ or contains letters, no second antiderivative of it is
    /// found, or the stationary problem is singular ($k = 0$ is an eigenvalue).</exception>
    [System.Runtime.CompilerServices.OverloadResolutionPriority(-1)]   // an int after the conditions means terms
    public static SeparatedSolution WaveEquation(Expression f, Expression g, Expression x, Expression t, Expression c, Rational length,
        RobinCondition left, RobinCondition right, Expression source, int terms = 5, Rational? leftValue = null,
        Rational? rightValue = null, EvaluationContext? context = null)
        => RobinWave(f, g, x, t, c, length, left, right, source, terms, leftValue, rightValue, context);

    private static SeparatedSolution RobinWave(Expression f, Expression g, Expression x, Expression t, Expression c, Rational length,
        RobinCondition left, RobinCondition right, Expression source, int terms, Rational? leftValue, Rational? rightValue,
        EvaluationContext? context)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(g);
        ArgumentNullException.ThrowIfNull(c);
        var particular = RobinParticular(source, x, t, c, length);
        var (w, modes) = RobinModes(f, x, length, left, right, terms, leftValue, rightValue, context, particular);
        var velocity = g is ConstantExpression { Value.IsZero: true } ? null : RobinModes(g, x, length, left, right, terms, Rational.Zero, Rational.Zero, context).Modes;
        Expression sum = w;
        for (int i = 0; i < modes.Count; i++)
        {
            var (pair, cn) = modes[i];
            var dn = velocity is null ? Rational.Zero : velocity[i].Coefficient;
            var k = pair.Frequency;
            Expression time;
            if (k.IsZero)
            {
                time = C(cn) + C(dn) * t;
            }
            else
            {
                var arg = (c * C(k) * t).Tidy();
                time = pair.IsBelowPotential
                    ? C(cn) * Expression.Function("cosh", arg) + (C(dn / k) / c).Tidy() * Expression.Function("sinh", arg)
                    : C(cn) * Expression.Cos(arg) + (C(dn / k) / c).Tidy() * Expression.Sin(arg);
            }
            sum += time * pair.Eigenfunction;
        }
        Steps.AddFormula("Separation v = X(x) T(t)", "-X'' = \\lambda X \\ (\\text{Robin ends}), \\quad T'' = -c^2\\lambda T", "separation of variables");
        var result = new SeparatedSolution(null, sum.Tidy(), terms, PolynomialSystems.IsZero(w) ? null : w);
        Steps.AddFormula("Solution", $"u = {result.PartialSum.ToLatex()} + \\dots", "superposition");
        return result;
    }

    /// <summary>$Q$, $Q'$ at both ends for $Q'' = -q/\text{speed}^2$; <c>null</c> for a zero source.</summary>
    private static (Expression Q, Expression Q0, Expression D0, Expression Q1, Expression D1)? RobinParticular(Expression source,
        Expression x, Expression t, Expression speed, Rational length)
    {
        ArgumentNullException.ThrowIfNull(source);
        var (xn, tn) = (VariableNames.Of(x), VariableNames.Of(t));
        if (PolynomialSystems.IsZero(source))
        {
            return null;
        }

        if (source.DependsOn(tn))
        {
            throw new NotSupportedException($"The source must not depend on {tn}.");
        }

        if (source.GetVariables().Concat(speed.GetVariables()).Any(v => v != xn))
        {
            throw new NotSupportedException("With Robin ends the source and the speed must not contain letters.");
        }

        Expression Antiderivative(Expression e) => PolynomialSystems.Normal(
            Antiderivatives.Quiet(() => Antiderivatives.TryIntegrate(e, xn))
            ?? throw new NotSupportedException($"No antiderivative found for {e} (source {source})."));
        var first = Antiderivative(PolynomialSystems.Normal(-source / (speed * speed)));
        var q = Antiderivative(first);
        Steps.AddFormula("Source term", $"Q = {q.ToLatex()}, \\quad Q'' = -\\frac{{{source.ToLatex()}}}{{({speed.ToLatex()})^2}}",
            "two integrations");
        Expression At(Expression e, Rational point) => PolynomialSystems.Normal(e.Substitute(xn, C(point)));
        return (q, At(q, Rational.Zero), At(first, Rational.Zero), At(q, length), At(first, length));
    }

    /// <summary>The steady state $w = Q + A + Bx$ and the projections of $f - w$ onto the first eigenfunctions.</summary>
    private static (Expression W, List<(ApproximateEigenpair Pair, Rational Coefficient)> Modes) RobinModes(Expression f, Expression x,
        Rational length, RobinCondition left, RobinCondition right, int terms, Rational? leftValue, Rational? rightValue, EvaluationContext? context,
        (Expression Q, Expression Q0, Expression D0, Expression Q1, Expression D1)? particular = null)
    {
        var xn = VariableNames.Of(x);
        var (v0, v1) = (leftValue ?? Rational.Zero, rightValue ?? Rational.Zero);
        var (a0, b0, a1, b1) = (left.ValueCoefficient, left.DerivativeCoefficient, right.ValueCoefficient, right.DerivativeCoefficient);
        var det = a0 * (a1 * length + b1) - b0 * a1;
        Expression w = C(Rational.Zero);
        if (!v0.IsZero || !v1.IsZero || particular is not null)
        {
            if (det.IsZero)
            {
                throw new NotSupportedException("The stationary problem for w with these Robin conditions is singular (k = 0 is an eigenvalue).");
            }

            Expression r0 = C(v0), r1 = C(v1);
            if (particular is { } p)
            {
                r0 -= C(a0) * p.Q0 + C(b0) * p.D0;
                r1 -= C(a1) * p.Q1 + C(b1) * p.D1;
            }
            var A = PolynomialSystems.Normal((r0 * C(a1 * length + b1) - C(b0) * r1) / C(det));
            var B = PolynomialSystems.Normal((C(a0) * r1 - C(a1) * r0) / C(det));
            w = PolynomialSystems.Normal((particular?.Q ?? C(Rational.Zero)) + A + B * x);
            Steps.AddFormula("Steady state carrying the source and boundary values", $"w = {w.ToLatex()}", "steady state");
        }
        var data = PolynomialSystems.Normal(f - w);
        var ctx = context ?? EvaluationContext.Empty;
        int digits = Math.Max(ctx.Digits, 20);
        var spectrum = SturmLiouville(x, length, left, right, terms, context: ctx);
        var modes = new List<(ApproximateEigenpair, Rational)>();
        foreach (var pair in spectrum.Eigenpairs)
        {
            var product = PolynomialSystems.Normal(data * pair.Eigenfunction);
            var numerator = Antiderivatives.Quiet(() => Antiderivatives.TryIntegrate(product, xn)) is { } F
                ? Value(F, xn, length, digits) - Value(F, xn, Rational.Zero, digits)
                : NumericalIntegration.RombergIntegration(product, xn, Rational.Zero, length, 20, Rational.Pow(10, -14)).Value;
            var coefficient = numerator / EigenfunctionNorm(pair, left, length, digits);
            Steps.AddValue($"Projection onto X_{pair.Index} (λ ≈ {pair.Eigenvalue.ToDouble():G12})", $"c_{{{pair.Index}}}", coefficient);
            modes.Add((pair, coefficient));
        }
        return (w, modes);
    }

    private static Rational Value(Expression e, string x, Rational at, int digits)
        => e.Substitute(x, C(at)).Evaluate(EvaluationContext.Empty.WithDigits(digits));

    /// <summary>$\int_0^L X^2\,dx$ for $X = A\cos kx + B\sin kx$ ($A\cosh sx + B\sinh sx$, $A + Bx$) with $A = \beta_0k$, $B = -\alpha_0$.</summary>
    private static Rational EigenfunctionNorm(ApproximateEigenpair pair, RobinCondition left, Rational length, int digits)
    {
        var k = pair.Frequency;
        var (A, B) = (left.DerivativeCoefficient * (k.IsZero ? Rational.One : k), -left.ValueCoefficient);
        if (k.IsZero)
        {
            return A * A * length + A * B * length * length + B * B * length * length * length / 3;
        }

        var u = 2 * k * length;
        return pair.IsBelowPotential
            ? (A * A - B * B) * length / 2 + (A * A + B * B) * RationalMath.Sinh(u, digits) / (4 * k) + A * B * (RationalMath.Cosh(u, digits) - 1) / (2 * k)
            : (A * A + B * B) * length / 2 + (A * A - B * B) * RationalMath.Sin(u, digits) / (4 * k) + A * B * (1 - RationalMath.Cos(u, digits)) / (2 * k);
    }
}
