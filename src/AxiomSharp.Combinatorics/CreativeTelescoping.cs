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
public sealed partial record SumRecurrence(IReadOnlyList<Poly> Coefficients, Expression Certificate, VariableExpression Bound,
    VariableExpression Index, int ValidFrom)
{
    /// <summary>The variables of the summand other than $n$ and $k$, in ordinal order of their names.</summary>
    public IReadOnlyList<string> Parameters { get; init; } = [];

    /// <summary>
    /// $c_0,\dots,c_J$ as polynomials with integer coefficients in $n$ (the first variable of their ring) and in the
    /// <see cref="Parameters"/>. Always set, with or without parameters.
    /// </summary>
    public IReadOnlyList<MultivariatePolynomial<Rational>> ParameterCoefficients { get; init; } = [];

    /// <summary>
    /// Parameters that stand for an expression: for a summand with $x^{ak}$ and a letter $a$, a parameter <c>w1</c> with the
    /// value $x^a$. <see cref="ParameterCoefficients"/> are polynomials in these parameters; <see cref="Coefficient"/> inserts
    /// the values. The <see cref="Certificate"/> has them inserted already. Empty otherwise.
    /// </summary>
    public IReadOnlyList<(string Parameter, Expression Value)> Substitutions { get; init; } = [];

    /// <summary>$c_j$ as an expression, with the <see cref="Substitutions"/> inserted.</summary>
    /// <param name="j">The index $0 \le j \le J$.</param>
    public Expression Coefficient(int j)
    {
        var coefficient = ParameterCoefficients[j].ToExpression();
        foreach (var (parameter, value) in Substitutions)
        {
            coefficient = coefficient.Substitute(parameter, value);
        }

        return coefficient;
    }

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
    /// $\binom ak\binom b{n-k}$. A power $x^{ak}$ or $x^{an}$ with a letter $a$ is read with a new parameter for $x^a$, see
    /// <see cref="SumRecurrence.Substitutions"/> (it assumes $x^{ak} = (x^a)^k$: an integer $a$ or a positive $x$). A constant part of an exponent, as in $x^{k-1}$, is split off as a factor free of $n$
    /// and $k$. The recurrence then holds identically in the parameters, for all values at which every
    /// $S(n+j)$ is defined when a quotient such as $a!/(a-k)!$ is read as the product $a(a-1)\cdots(a-k+1)$ (and
    /// $0^0 = 1$): a base or a linear factor in a denominator must not vanish. At particular values the leading
    /// coefficient may vanish, so that the recurrence does not determine $S(n+J)$ there. Factorials with parameters do
    /// not bound the support.</para>
    /// <para>The bounds must be natural: the factorials alone must make $F(n,k)$ vanish outside a finite range of $k$,
    /// in the sense of a limit of Gamma functions. For example $\binom nk/(k+1)$ written as a quotient does not qualify,
    /// since its limit at $k=-1$ is not zero.</para>
    /// <para>Where the Gamma limit does not vanish outside the range of the denominators, as for
    /// $\binom{n-k}{k} = \dfrac{(n-k)!}{k!\,(n-2k)!}$, the sum is taken over the range of $k$ where all denominator arguments
    /// are not negative, provided the range is finite, every numerator argument is not negative on it and the summand has
    /// no parameters in factorials. A recurrence is then only returned if $G$ is proven to vanish at both ends.</para>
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
        // the recurrence names its parameters by strings
        SymbolIsolation.RequireDistinctNames([f, k, n]);

        using (Steps.Section("Creative telescoping"))
        {
            Telescoping.Result? result;
            var exponents = new LetterExponents(k.Name, n.Name, f.GetVariables());
            using (Steps.Suppress())
            {
                f = exponents.Rewrite(f);
                result = Telescoping.For(f, k, n) is { } telescoping && telescoping.Read(f) is { } term
                    ? telescoping.Find(term, maxOrder, ranged: true) : null;
            }

            if (result is null)
            {
                return null;
            }

            var recurrence = result.Recurrence;
            if (exponents.Substitutions.Count > 0)
            {
                var certificate = recurrence.Certificate;
                foreach (var (parameter, value) in exponents.Substitutions)
                {
                    certificate = certificate.Substitute(parameter, value);
                }

                recurrence = recurrence with { Certificate = certificate, Substitutions = exponents.Substitutions };
            }

            if (Steps.IsRecording)
            {
                for (int j = 0; j <= recurrence.Order; j++)
                {
                    var coefficient = recurrence.Parameters.Count == 0 ? recurrence.Coefficients[j].ToExpression(n)
                        : recurrence.Coefficient(j);
                    Steps.Add($"Coefficient of S({n.Name}+{j}) in the recurrence", coefficient,
                        rule: "creative telescoping");
                }

                Steps.Add("Certificate R with G = R F", recurrence.Certificate, rule: "creative telescoping");
            }

            return recurrence;
        }
    }
}
