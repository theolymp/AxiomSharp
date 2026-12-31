using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

public static partial class ComplexAnalysis
{
    public static partial class ResidueCalculus
    {
        /// <summary>
        /// Exact residue of a meromorphic quotient at a real point $z_0$, for example of $e^z/z^3$ at $0$, $1/\sin z$ at $\pi$ or
        /// $z/(e^z-1)$ at $0$, or at the essential singularity of $z^2 e^{1/z}$ at $0$, through exact Laurent expansion (<see cref="ComplexAnalysis.LaurentCoefficients(Expression, VariableExpression, Expression, int, int)"/>).
        /// </summary>
        /// <returns>The coefficient of $(z-z_0)^{-1}$, or <c>null</c> if the expansion is not supported.</returns>
        public static Expression? ResidueAt(Expression f, VariableExpression z, Expression point)
            => LaurentCoefficients(f, z, point, -1, -1)?[0];
    }

    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static IReadOnlyList<Expression>? LaurentCoefficients(Expression f, VariableExpression z, Expression center, int minPower, int maxPower)
        => SymbolIsolation.Distinct([f, center], [z], (e, v) => LaurentCoefficients(e[0], v[0].Name, e[1], minPower, maxPower),
            static (r, back) => r is null ? null : (IReadOnlyList<Expression>)[.. r.Select(c => back(c))]);

    /// <summary>
    /// The exact coefficients $c_{m}, \dots, c_{M}$ of the Laurent series of $f$ in a punctured neighbourhood of $z_0$,
    /// $f(z) = \sum_n c_n (z - z_0)^n$.
    /// </summary>
    /// <remarks>
    /// <para>$f$ is built from $z$, rational numbers, $\pi$, the four operations, integer powers, $\exp$, $\sin$, $\cos$, $\tan$,
    /// $\cot$, $\sec$, $\csc$ and the hyperbolic functions. With $w = z - z_0$ every part is expanded as a series whose
    /// coefficients are rational functions of $\pi$ (so the test for a vanishing coefficient is exact), and quotients are
    /// divided after the first non-zero coefficient of the denominator.</para>
    /// <para>Trigonometric functions need an argument with value $k\pi/2$ at $z_0$, hyperbolic functions an argument with value
    /// $0$; $\exp$ keeps its constant $e^{u(z_0)}$ as a common factor, and terms with different constants cannot be added.</para>
    /// <para>At the essential singularity $z_0 = 0$ the finite sums $P(z) + \sum_j Q_j(z)\,g_j(c_j z^{-k_j})$ are covered, with
    /// Laurent polynomials $P, Q_j$, rational $c_j \ne 0$, $k_j \ge 1$ and $g_j \in \{\exp, \sin, \cos\}$: every coefficient is a
    /// finite sum. The argument may also be $a + c z^{-k}$, and $\exp(c/z^k)$ may be divided by one linear factor $1 - z/p$ with
    /// rational $p \ne 0$; the expansion then holds for $0 \lt |z| \lt |p|$.</para>
    /// </remarks>
    /// <param name="f">The function.</param>
    /// <param name="z">Variable.</param>
    /// <param name="center">$z_0$, built from rationals and $\pi$.</param>
    /// <param name="minPower">$m$.</param>
    /// <param name="maxPower">$M$.</param>
    /// <returns>The coefficients for the powers $m, \dots, M$ (zeros included), or <c>null</c> if $f$ or $z_0$ is outside the
    /// supported class, $z_0$ is an essential singularity of another form, or a denominator has no non-zero coefficient among the first
    /// computed ones.</returns>
    public static IReadOnlyList<Expression>? LaurentCoefficients(Expression f, string z, Expression center, int minPower, int maxPower)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(center);
        if (minPower > maxPower)
        {
            throw new ArgumentException("minPower must not exceed maxPower.");
        }

        if (maxPower > MeromorphicSeries.MaxPower || minPower < -MeromorphicSeries.MaxPower)
        {
            throw new ArgumentOutOfRangeException(nameof(maxPower), "The powers must lie between -40 and 40.");
        }

        if (MeromorphicSeries.Constant(center) is not { } z0 || MeromorphicSeries.Expand(f, z, z0) is not { } series)
        {
            if (LetterSeries.Coefficients(f, z, center, minPower, maxPower) is { } lettered)
            {
                return lettered;
            }

            if (!center.DependsOn(z))
            {
                // essential singularities are recognised at 0, so the point is shifted there
                var shifted = center is ConstantExpression { Value.IsZero: true } ? f : f.Substitute(z, Expression.Variable(z) + center).Simplify();
                if (EssentialSeries.Coefficients(shifted, z, minPower, maxPower) is { } essential)
                {
                    return essential;
                }
            }

            Steps.Add("No exact Laurent expansion for this function and point. At an essential singularity only proved closed forms "
                + "are given: a coefficient that is an infinite series, such as that of e^(1/z^2 + z), is refused.");
            return null;
        }

        var result = new Expression[maxPower - minPower + 1];
        for (int n = minPower; n <= maxPower; n++)
        {
            result[n - minPower] = series.Value(n);
            if (Steps.IsRecording && !result[n - minPower].IsZeroConstant())
            {
                Steps.AddFormula($"Coefficient of (z - z_0)^{{{n}}}", $"c_{{{n}}} = {result[n - minPower].ToLatex()}", "Laurent expansion");
            }
        }

        return result;
    }

    private static bool IsZeroConstant(this Expression e) => e is ConstantExpression { Value.IsZero: true };
}
