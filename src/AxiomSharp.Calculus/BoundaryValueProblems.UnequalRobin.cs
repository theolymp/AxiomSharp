using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Calculus;

/// <summary>The heat equation with Robin ends of different ratios: the enclosed spectrum and the truncated series.</summary>
/// <param name="Spectrum">The eigenvalue equation and the first eigenvalues, each with its error bound.</param>
/// <param name="Solution">The lifting of the end values plus the truncated eigenfunction series (approximate coefficients).</param>
public sealed record RobinHeatSolution(RobinSpectrum Spectrum, SeparatedSolution Solution);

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
            || g0.GetVariables().Concat(g1.GetVariables()).Any(v => v != tn))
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
        var forcing = PolynomialSystems.Normal(source - Dt(w) + square * w.Differentiate(xn).Differentiate(xn));
        var initial = PolynomialSystems.Normal(f - w.Substitute(tn, C(Rational.Zero)));
        var parts = PolynomialSystems.IsZero(forcing) ? [] : Separate(forcing, xn, tn)
            .Select(p => (Space: p.X, Time: TimeTerms(p.T, tn))).ToList();

        int working = digits + 20;
        var context = EvaluationContext.Empty.WithDigits(working);
        var spectrum = SturmLiouville(x, length, left, right, terms, tolerance: Rational.Pow(10, -(digits + 6)), context: context);
        // a mode e^(±sx) cancels about 0.87·sL digits, so steep modes need that many more digits of s
        var steep = spectrum.Eigenpairs.Where(e => e.IsBelowPotential).Select(e => e.Frequency * length).DefaultIfEmpty(Rational.Zero).Max();
        if (steep > 4)
        {
            if (steep > 200)
            {
                throw new NotSupportedException("A boundary mode is too steep for the eigenfunction to be computed reliably.");
            }

            int extra = (int)Rational.Ceiling(steep).Numerator;
            working += extra;
            context = EvaluationContext.Empty.WithDigits(working);
            spectrum = SturmLiouville(x, length, left, right, terms, tolerance: Rational.Pow(10, -(digits + 6 + extra)), context: context);
        }

        var bound = Rational.Pow(10, -digits);
        if (spectrum.Eigenpairs.Any(e => e.ErrorBound > bound))
        {
            throw new NotSupportedException("An eigenvalue could not be enclosed to the requested digits; ask for fewer digits or fewer terms.");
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
            var c = Project(initial);
            Expression time = c.IsZero ? C(Rational.Zero) : C(c) * (pair.Eigenvalue.IsZero ? C(Rational.One) : Expression.Exp((kappa * t).Tidy()));
            foreach (var (space, forcingTerms) in parts)
            {
                var coefficient = Project(space);
                if (coefficient.IsZero)
                {
                    continue;
                }

                foreach (var term in forcingTerms)
                {
                    bool resonant = false;
                    if (PolynomialSystems.IsZero(term.B))
                    {
                        if (pair.ErrorBound.IsZero)
                        {
                            resonant = PolynomialSystems.IsZero(PolynomialSystems.Normal(term.A - kappa));
                        }
                        else if (Rational.Abs(term.A.Evaluate(context) + squareValue * pair.Eigenvalue)
                            <= 2 * Rational.Abs(squareValue) * pair.ErrorBound + Rational.Pow(10, -(digits + 2)))
                        {
                            throw new NotSupportedException($"The forcing rate {term.A} cannot be separated from an eigenvalue rate.");
                        }
                    }

                    time += C(coefficient) * Part(term, Duhamel(term, t, kappa, C(Rational.Zero), resonant));
                }
            }

            sum += time.Tidy() * pair.Eigenfunction;
        }

        Steps.AddFormula("Lifting of the end values", $"w = {w.ToLatex()}", "Robin ends");
        Steps.AddFormula("Modes of u - w", "T_n' = -a^2\\lambda_n T_n + F_n(t),\\quad T_n(0) = c_n", "Duhamel's principle");
        return new RobinHeatSolution(spectrum, new SeparatedSolution(null, sum.Tidy(), spectrum.Eigenpairs.Count, w));
    }
}
