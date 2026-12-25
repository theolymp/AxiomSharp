using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Poly = AxiomSharp.Core.Algebra.Polynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Combinatorics;

/// <summary>
/// A recurrence $\sum_{j=0}^{J} c_j(n)\,S(n+j) = 0$ for $S(n)=\sum_k F(n,k)$, with its certificate; see
/// <see cref="FiniteSums.Telescope"/>.
/// </summary>
/// <param name="Coefficients">
/// $c_0,\dots,c_J$, polynomials in $n$ with integer coefficients. Empty if the summand has parameters; use
/// <see cref="ParameterCoefficients"/> then.
/// </param>
/// <param name="Certificate">
/// The rational function $R(n,k)$ with $\sum_j c_j(n) F(n+j,k) = G(n,k+1) - G(n,k)$ for $G = R\,F$.
/// </param>
/// <param name="Bound">The variable $n$.</param>
/// <param name="Index">The variable $k$.</param>
/// <param name="ValidFrom">The recurrence holds for every integer $n \ge$ this number.</param>
public sealed record SumRecurrence(IReadOnlyList<Poly> Coefficients, Expression Certificate, VariableExpression Bound,
    VariableExpression Index, int ValidFrom)
{
    /// <summary>The variables of the summand other than $n$ and $k$, in ordinal order of their names.</summary>
    public IReadOnlyList<string> Parameters { get; init; } = [];

    /// <summary>
    /// $c_0,\dots,c_J$ as polynomials with integer coefficients in $n$ (the first variable of their ring) and in the
    /// <see cref="Parameters"/>. Always set, with or without parameters.
    /// </summary>
    public IReadOnlyList<MultivariatePolynomial<Rational>> ParameterCoefficients { get; init; } = [];

    /// <summary>The order $J$.</summary>
    public int Order => ParameterCoefficients.Count - 1;
}

public static partial class FiniteSums
{
    private const int MaxTelescopingOrder = 4;

    /// <summary>
    /// Creative telescoping: finds a linear recurrence of order at most <paramref name="maxOrder"/> with polynomial
    /// coefficients for the definite sum $S(n)=\sum_k F(n,k)$ over all integers $k$, where $1/m! = 0$ for negative $m$.
    /// </summary>
    /// <remarks>
    /// <para>$F$ is a product of a polynomial in $n, k$, of $x^k y^n$, and of factorials $(an+bk+c+p)!^{\pm1}$ with
    /// integers $a, b, c$; a denominator may also contain linear factors $an+bk+c+p$. Terms of a sum must agree in
    /// everything but the polynomial.</para>
    /// <para>At most four further variables are parameters: $p$ is a combination of them with integer coefficients, the
    /// bases $x, y$ are rational functions of them and the polynomial may contain them, as in $\binom nk x^k$ or
    /// $\binom ak\binom b{n-k}$. A constant part of an exponent, as in $x^{k-1}$, is split off as a factor free of $n$
    /// and $k$. The recurrence then holds identically in the parameters, for all values at which every
    /// $S(n+j)$ is defined when a quotient such as $a!/(a-k)!$ is read as the product $a(a-1)\cdots(a-k+1)$ (and
    /// $0^0 = 1$): a base or a linear factor in a denominator must not vanish. At particular values the leading
    /// coefficient may vanish, so that the recurrence does not determine $S(n+J)$ there. Factorials with parameters do
    /// not bound the support.</para>
    /// <para>The bounds must be natural: the factorials alone must make $F(n,k)$ vanish outside a finite range of $k$,
    /// in the sense of a limit of Gamma functions. For example $\binom nk/(k+1)$ written as a quotient does not qualify,
    /// since its limit at $k=-1$ is not zero.</para>
    /// <para>The result is checked as a polynomial identity before it is returned. <c>null</c> means that the summand is
    /// not of this form, the bounds are not natural, or no recurrence of the allowed order was found.</para>
    /// </remarks>
    /// <param name="f">The summand $F(n,k)$.</param>
    /// <param name="variable">The summation index $k$.</param>
    /// <param name="bound">The variable $n$ of the recurrence.</param>
    /// <param name="maxOrder">The largest order tried, from 1 to 4.</param>
    public static SumRecurrence? Telescope(Expression f, Expression variable, Expression bound, int maxOrder = MaxTelescopingOrder)
    {
        ArgumentNullException.ThrowIfNull(f);
        var k = variable as VariableExpression ?? throw new ArgumentException("The summation index must be a variable", nameof(variable));
        var n = bound as VariableExpression ?? throw new ArgumentException("The bound must be a variable", nameof(bound));
        if (k.Name == n.Name)
        {
            throw new ArgumentException("The bound must differ from the summation index", nameof(bound));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(maxOrder, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxOrder, MaxTelescopingOrder);

        using (Steps.Section("Creative telescoping"))
        {
            Telescoping.Result? result;
            using (Steps.Suppress())
            {
                result = Telescoping.For(f, k, n) is { } telescoping && telescoping.Read(f) is { } term
                    ? telescoping.Find(term, maxOrder) : null;
            }

            if (result is null)
            {
                return null;
            }

            var recurrence = result.Recurrence;
            if (Steps.IsRecording)
            {
                for (int j = 0; j <= recurrence.Order; j++)
                {
                    var coefficient = recurrence.Parameters.Count == 0 ? recurrence.Coefficients[j].ToExpression(n)
                        : recurrence.ParameterCoefficients[j].ToExpression();
                    Steps.Add($"Coefficient of S({n.Name}+{j}) in the recurrence", coefficient,
                        rule: "creative telescoping");
                }

                Steps.Add("Certificate R with G = R F", recurrence.Certificate, rule: "creative telescoping");
            }

            return recurrence;
        }
    }
}
