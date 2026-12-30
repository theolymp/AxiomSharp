using AxiomSharp.Core.NumberSystems;
using TrigTerm = AxiomSharp.Calculus.FourierSeriesResult.TrigTerm;

namespace AxiomSharp.Calculus;

/// <summary>The heat equation with Robin ends of different ratios: the enclosed spectrum and the truncated series.</summary>
/// <param name="Spectrum">The eigenvalue equation and the first eigenvalues, each with its error bound.</param>
/// <param name="Solution">The lifting of the end values plus the truncated eigenfunction series (approximate coefficients).</param>
public sealed record RobinHeatSolution(RobinSpectrum Spectrum, SeparatedSolution Solution);

/// <summary>The solution of the wave equation with Robin ends of different ratios.</summary>
/// <param name="Spectrum">The transcendental equation and the enclosed eigenvalues.</param>
/// <param name="Solution">The partial sum of the series.</param>
public sealed record RobinWaveSolution(RobinSpectrum Spectrum, SeparatedSolution Solution);

public static partial class BoundaryValueProblems
{
    /// <summary>
    /// $u_t = a^2u_{xx} + S(x,t)$ on $[0, L]$ with $u(x,0) = f(x)$ and $\alpha_0u + \beta_0u_x = g_0(t)$ at $x = 0$,
    /// $\alpha_1u + \beta_1u_x = g_1(t)$ at $x = L$, for conditions without elementary eigenvalues (different ratios, not both of them
    /// plain Dirichlet or Neumann ends).
    /// </summary>
    /// <remarks>
    /// <para>$u = w + \sum T_n(t)X_n(x)$: $w$ is a polynomial in $x$ with coefficients in $t$ that takes the end values, and
    /// $T_n = c_ne^{-a^2\lambda_nt} + \int_0^t e^{-a^2\lambda_n(t-s)}F_n(s)\,ds$ with the projections $c_n$ of $f - w(\cdot,0)$ and $F_n$ of
    /// $S - w_t + a^2w_{xx}$. The eigenvalues come from
    /// <see cref="SturmLiouville(Expression, Rational, RobinCondition, RobinCondition, int, Rational?, Rational?, Rational?, Rational?, EvaluationContext?)"/>:
    /// the number of eigenvalues below any $\lambda$ is counted by the Prüfer angle, each is bracketed by certain signs, and negative and
    /// zero eigenvalues are included.</para>
    /// <para>Error bounds: each eigenvalue lies within its <see cref="ApproximateEigenpair.ErrorBound"/> ($\le 10^{-d}$, $d$ =
    /// <paramref name="digits"/>). The coefficients and eigenfunctions use the rational approximations of $\lambda_n$ and carry no proved
    /// bound, and the series is cut after <paramref name="terms"/> terms without a bound for the tail. A forcing rate
    /// very close to an eigenvalue rate costs correct digits in that coefficient.</para>
    /// </remarks>
    /// <exception cref="ArgumentException">The eigenvalues have a closed form: use the overload without <paramref name="digits"/>.</exception>
    /// <exception cref="NotSupportedException">Letters in the data, a forcing rate that cannot be separated from an eigenvalue rate, or a
    /// projection without an antiderivative.</exception>
    /// <exception cref="InvalidOperationException">The eigenvalues could not be separated at the working precision: ask for more
    /// <paramref name="digits"/>.</exception>
    public static RobinHeatSolution HeatEquation(Expression f, Expression x, Expression t, Expression alpha, Rational length,
        RobinCondition left, RobinCondition right, (Expression Left, Expression Right) endValues, Expression? source, int terms, int digits)
    {
        var (spectrum, solution) = RobinSeries(f, null, x, t, alpha, length, left, right, endValues, source, terms, digits);
        return new RobinHeatSolution(spectrum, solution);
    }

    /// <summary>
    /// Wave equation $u_{tt} = c^2u_{xx} + q(x,t)$ on $[0, L]$ with $u(x,0) = f$, $u_t(x,0) = g$ and
    /// $\alpha_0u + \beta_0u_x = a(t)$ at $0$, $\alpha_1u + \beta_1u_x = b(t)$ at $L$ for different ratios $\alpha/\beta$, with enclosed eigenvalues
    /// as in the heat equation. With $u = w + v$ each mode solves $T_n'' + c^2\lambda_nT_n = F_n$, $F = q - w_{tt} + c^2w_{xx}$: it oscillates for
    /// $\lambda_n \gt 0$, grows and decays for $\lambda_n \lt 0$ and is $c_n + d_nt + \int_0^t (t-s)F_n(s)\,ds$ for $\lambda_n = 0$.
    /// </summary>
    /// <remarks>An eigenfrequency $ck_n$ with $\lambda_n \ne 0$ is transcendental (Lindemann–Weierstrass: $k_nL$ solves $\tan$ or $\tanh$ of it
    /// equal to an algebraic function of $k_n$), so a forcing frequency with algebraic value is never exactly resonant; near resonance the
    /// eigenvalues are enclosed more narrowly until the two rates are separated.</remarks>
    /// <exception cref="NotSupportedException">The data contain letters, an antiderivative is missing, or a forcing rate cannot be separated
    /// from an eigenfrequency within the largest precision.</exception>
    public static RobinWaveSolution WaveEquation(Expression f, Expression g, Expression x, Expression t, Expression c, Rational length,
        RobinCondition left, RobinCondition right, (Expression Left, Expression Right) endValues, Expression? source, int terms, int digits)
    {
        ArgumentNullException.ThrowIfNull(g);
        var (spectrum, solution) = RobinSeries(f, g, x, t, c, length, left, right, endValues, source, terms, digits);
        return new RobinWaveSolution(spectrum, solution);
    }

    // heat (g = null) and wave equation with Robin ends of different ratios
    private static (RobinSpectrum, SeparatedSolution) RobinSeries(Expression f, Expression? g, Expression x, Expression t, Expression alpha, Rational length,
        RobinCondition left, RobinCondition right, (Expression Left, Expression Right) endValues, Expression? source, int terms, int digits)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(alpha);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(terms);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(digits);
        if (!length.IsPositive)
        {
            throw new ArgumentOutOfRangeException(nameof(length));
        }

        var (xn, tn) = (VariableNames.Of(x), VariableNames.Of(t));
        var (a0, b0, a1, b1) = (left.ValueCoefficient, left.DerivativeCoefficient, right.ValueCoefficient, right.DerivativeCoefficient);
        if (left.IsBounded || right.IsBounded || (a0.IsZero && b0.IsZero) || (a1.IsZero && b1.IsZero))
        {
            throw new ArgumentException("Each end needs a condition with α or β not zero.");
        }

        if (((a0.IsZero || b0.IsZero) && (a1.IsZero || b1.IsZero)) || a0 * b1 == a1 * b0)
        {
            throw new ArgumentException("These conditions have closed-form eigenvalues: use the overload without digits.");
        }

        source ??= C(Rational.Zero);
        var (g0, g1) = endValues;
        if (f.GetVariables().Any(v => v != xn) || alpha.GetVariables().Count > 0 || source.GetVariables().Any(v => v != xn && v != tn)
            || g0.GetVariables().Concat(g1.GetVariables()).Any(v => v != tn) || (g is not null && g.GetVariables().Any(v => v != xn)))
        {
            throw new NotSupportedException($"With enclosed eigenvalues the data must not contain letters besides {xn} and {tn}.");
        }

        if (PolynomialSystems.IsZero(alpha))
        {
            throw new ArgumentException("The diffusivity must not be zero.", nameof(alpha));
        }

        // w = Σ A_j x^j takes the end values; x^j with j ≥ 2 is used where 1 and x cannot
        (Rational Left, Rational Right) Column(int j) => (
            j == 0 ? a0 : j == 1 ? b0 : Rational.Zero,
            a1 * Rational.Pow(length, j) + (j == 0 ? Rational.Zero : j * b1 * Rational.Pow(length, j - 1)));
        var (first, second) = new[] { (0, 1), (0, 2), (1, 2), (0, 3), (1, 3) }
            .First(p => !(Column(p.Item1).Left * Column(p.Item2).Right - Column(p.Item2).Left * Column(p.Item1).Right).IsZero);
        var (m, n) = (Column(first), Column(second));
        var det = m.Left * n.Right - n.Left * m.Right;
        var cm = PolynomialSystems.Normal((g0 * C(n.Right) - g1 * C(n.Left)) / C(det));
        var cn = PolynomialSystems.Normal((g1 * C(m.Left) - g0 * C(m.Right)) / C(det));
        Expression Monomial(int j) => j == 0 ? C(Rational.One) : j == 1 ? x : Expression.Pow(x, C(new Rational(j)));
        var w = PolynomialSystems.Normal(cm * Monomial(first) + cn * Monomial(second));
        Expression Dt(Expression e) => e.DependsOn(tn) ? e.Differentiate(tn).Tidy() : C(Rational.Zero);
        var square = PolynomialSystems.Normal(alpha * alpha);
        var wave = g is not null;
        var forcing = PolynomialSystems.Normal(source - (wave ? Dt(Dt(w)) : Dt(w)) + square * w.Differentiate(xn).Differentiate(xn));
        var velocity = wave ? PolynomialSystems.Normal(g! - Dt(w).Substitute(tn, C(Rational.Zero))) : C(Rational.Zero);
        var initial = PolynomialSystems.Normal(f - w.Substitute(tn, C(Rational.Zero)));
        var parts = PolynomialSystems.IsZero(forcing) ? [] : Separate(forcing, xn, tn)
            .Select(p => (Space: p.X, Time: TimeTerms(p.T, tn))).ToList();

        int extra = 0;
        RobinSpectrum spectrum;
        EvaluationContext context;
        int working;
        while (true)
        {
            working = digits + 20 + extra;
            context = EvaluationContext.Empty.WithDigits(working);
            spectrum = SturmLiouville(x, length, left, right, terms, tolerance: Rational.Pow(10, -(digits + 6 + extra)), context: context);
            // a mode e^(±sx) cancels about 0.87·sL digits, so steep modes need that many more digits of s
            var steep = spectrum.Eigenpairs.Where(e => e.IsBelowPotential).Select(e => e.Frequency * length).DefaultIfEmpty(Rational.Zero).Max();
            if (steep > 4)
            {
                if (steep > 200)
                {
                    throw new NotSupportedException("A boundary mode is too steep for the eigenfunction to be computed reliably.");
                }

                var more = (int)Rational.Ceiling(steep).Numerator;
                working += more;
                context = EvaluationContext.Empty.WithDigits(working);
                spectrum = SturmLiouville(x, length, left, right, terms, tolerance: Rational.Pow(10, -(digits + 6 + extra + more)), context: context);
            }

            var bound = Rational.Pow(10, -digits);
            if (spectrum.Eigenpairs.Any(e => e.ErrorBound > bound))
            {
                throw new NotSupportedException("An eigenvalue could not be enclosed to the requested digits; ask for fewer digits or fewer terms.");
            }

            var near = NearRate(parts.SelectMany(p => p.Time), spectrum, square.Evaluate(context), wave, context, digits);
            if (near is null)
            {
                break;
            }

            extra = extra == 0 ? 20 : 2 * extra;
            if (extra > 160)
            {
                throw new NotSupportedException($"The forcing rate {near} cannot be separated from an eigenvalue rate.");
            }
        }

        var squareValue = square.Evaluate(context);
        Expression sum = w;
        foreach (var pair in spectrum.Eigenpairs)
        {
            var norm = EigenfunctionNorm(pair, left, length, working);
            Rational Project(Expression u)
            {
                var product = PolynomialSystems.Normal(u * pair.Eigenfunction);
                var F = Antiderivatives.Quiet(() => Antiderivatives.TryIntegrate(product, xn))
                    ?? throw new NotSupportedException($"No antiderivative found for the projection of {u}.");
                return (Value(F, xn, length, working) - Value(F, xn, Rational.Zero, working)) / norm;
            }

            var kappa = PolynomialSystems.Normal(-(square * C(pair.Eigenvalue)));
            var zero = C(Rational.Zero);
            var c = Project(initial);
            var d = wave ? Project(velocity) : Rational.Zero;
            // wave: T = c cos(ωt) + d/ω sin(ωt), with cosh and sinh below the potential and c + d t for λ = 0
            var rate = zero;
            if (wave && !pair.Eigenvalue.IsZero)
            {
                rate = PolynomialSystems.Normal(alpha * C(pair.Frequency));
                if (rate.Evaluate(context).IsNegative)
                {
                    rate = PolynomialSystems.Normal(-rate);
                }
            }

            var argument = (rate * t).Tidy();
            Expression time = zero;
            if (!wave)
            {
                time = c.IsZero ? zero : C(c) * (pair.Eigenvalue.IsZero ? C(Rational.One) : Expression.Exp((kappa * t).Tidy()));
            }
            else if (pair.Eigenvalue.IsZero)
            {
                time = C(c) + C(d) * t;
            }
            else
            {
                if (!c.IsZero)
                {
                    time += C(c) * (pair.IsBelowPotential ? Expression.Cosh(argument) : Expression.Cos(argument));
                }

                if (!d.IsZero)
                {
                    time += PolynomialSystems.Normal(C(d) / rate) * (pair.IsBelowPotential ? Expression.Sinh(argument) : Expression.Sin(argument));
                }
            }

            foreach (var (space, forcingTerms) in parts)
            {
                var coefficient = Project(space);
                if (coefficient.IsZero)
                {
                    continue;
                }

                foreach (var term in forcingTerms)
                {
                    // resonance is exact only for λ = 0: the other eigenvalues are transcendental and were separated above
                    var exact = pair.Eigenvalue.IsZero;
                    if (!wave)
                    {
                        var resonant = exact && PolynomialSystems.IsZero(term.B) && PolynomialSystems.IsZero(PolynomialSystems.Normal(term.A - kappa));
                        time += C(coefficient) * Part(term, Duhamel(term, t, kappa, zero, resonant));
                    }
                    else if (exact)
                    {
                        // ∫(t - s) F(s) ds is the integral of the integral
                        var once = PolynomialSystems.Normal(Part(term, Duhamel(term, t, zero, zero, IsPolynomialTerm(term))));
                        foreach (var inner in TimeTerms(once, tn))
                        {
                            time += C(coefficient) * Part(inner, Duhamel(inner, t, zero, zero, IsPolynomialTerm(inner)));
                        }
                    }
                    else if (pair.IsBelowPotential)
                    {
                        var plus = Duhamel(term, t, rate, zero, false);
                        var minus = Duhamel(term, t, PolynomialSystems.Normal(-rate), zero, false);
                        time += C(coefficient) * Part(term, ((plus.Re - minus.Re) / (2 * rate), (plus.Im - minus.Im) / (2 * rate)));
                    }
                    else
                    {
                        time += C(coefficient) * Part(term, OscillatorKernel(term, t, rate, 0));
                    }
                }
            }

            sum += time.Tidy() * pair.Eigenfunction;
        }

        Steps.AddFormula("Lifting of the end values", $"w = {w.ToLatex()}", "Robin ends");
        Steps.AddFormula("Modes of u - w", wave ? "T_n'' + c^2\\lambda_n T_n = F_n(t),\\quad T_n(0) = c_n,\\ T_n'(0) = d_n"
            : "T_n' = -a^2\\lambda_n T_n + F_n(t),\\quad T_n(0) = c_n", "Duhamel's principle");
        return (spectrum, new SeparatedSolution(null, sum.Tidy(), spectrum.Eigenpairs.Count, w));
    }

    // a forcing rate which the enclosure of an eigenvalue does not yet separate from the eigen-rate to the requested accuracy, or null:
    // the error of the difference quotient is about δ/gap², so δ ≤ 10^-digits·gap² is asked for
    private static Expression? NearRate(IEnumerable<TrigTerm> forcing, RobinSpectrum spectrum, Rational square, bool wave,
        EvaluationContext context, int digits)
    {
        var tolerance = Rational.Pow(10, -digits);
        foreach (var term in forcing)
        {
            foreach (var pair in spectrum.Eigenpairs.Where(p => !p.ErrorBound.IsZero))
            {
                var oscillating = wave && !pair.IsBelowPotential;
                if (!PolynomialSystems.IsZero(oscillating ? term.A : term.B))
                {
                    continue;
                }

                var given = oscillating ? term.B : term.A;
                var value = given.Evaluate(context);
                Rational gap, error;
                if (!wave)
                {
                    gap = Rational.Abs(value + square * pair.Eigenvalue);
                    error = Rational.Abs(square) * pair.ErrorBound;
                }
                else
                {
                    var speed = RationalMath.Sqrt(Rational.Abs(square), context.Digits);
                    gap = Rational.Abs(Rational.Abs(value) - speed * pair.Frequency);
                    error = speed * pair.ErrorBound / pair.Frequency;
                }

                var small = Rational.Min(gap, Rational.One);
                if (gap <= 2 * error || error > tolerance * small * small)
                {
                    return given;
                }
            }
        }

        return null;
    }
}
