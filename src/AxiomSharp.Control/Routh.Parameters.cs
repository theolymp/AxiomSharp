using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control;

/// <summary>
/// The exact Routh-Hurwitz stability conditions of a polynomial $a_n s^n + \dots + a_0$ whose coefficients depend on any number of parameters.
/// </summary>
/// <param name="Degree">The degree $n$ in $s$.</param>
/// <param name="LeadingCoefficient">The coefficient $a_n$.</param>
/// <param name="Minors">The leading principal minors $\Delta_1, \dots, \Delta_n$ of the Hurwitz matrix, as polynomials in the parameters.</param>
/// <param name="Inequalities">
/// The inequalities for $a_n &gt; 0$: $\Delta_1 &gt; 0, \dots, \Delta_{n-1} &gt; 0$ and $a_0 &gt; 0$, without those that are positive constants
/// (a negative constant $a_n$ gives those of $-p$ instead). The single entry <see cref="Condition.False"/> among them means that no parameters work.
/// </param>
/// <param name="Condition">
/// The condition that holds exactly when $a_n \ne 0$ and all roots lie in the open left half plane, for either sign of $a_n$.
/// </param>
public sealed record HurwitzConditions(
    int Degree,
    Expression LeadingCoefficient,
    ImmutableArray<Expression> Minors,
    ImmutableArray<Condition> Inequalities,
    Condition Condition);

public static partial class Routh
{
    private const int MaxHurwitzDegree = 12;

    /// <summary>
    /// The conditions on the parameters under which all roots of <paramref name="characteristic"/> lie in the open left half plane.
    /// Every variable other than <paramref name="s"/> is a parameter.
    /// </summary>
    /// <remarks>
    /// Hurwitz: for $a_n &gt; 0$ the polynomial is stable exactly when all leading principal minors $\Delta_i$ of the matrix with entries
    /// $H_{ij} = a_{n-2j+i}$ are positive; since $\Delta_n = a_0 \Delta_{n-1}$, the last one may be replaced by $a_0 &gt; 0$. For $a_n &lt; 0$ the
    /// minors of $-p$ are $(-1)^i \Delta_i$. Parameter values with $a_n = 0$ lower the degree and do not satisfy the condition.
    /// </remarks>
    /// <exception cref="ArgumentException">The expression is not a polynomial in $s$ and the parameters with rational coefficients, or it is zero.</exception>
    /// <exception cref="NotSupportedException">The degree in $s$ exceeds 12.</exception>
    public static HurwitzConditions StabilityConditions(Expression characteristic, VariableExpression s)
    {
        ArgumentNullException.ThrowIfNull(characteristic);
        ArgumentNullException.ThrowIfNull(s);
        string[] names = [s.Name, .. characteristic.GetVariables().Where(v => v != s.Name).Order(StringComparer.Ordinal)];
        var ring = new MultivariatePolynomialRing(names);
        var p = ring.TryFromExpression(characteristic)
            ?? throw new ArgumentException($"{characteristic} is not a polynomial in {string.Join(", ", names)} with rational coefficients.", nameof(characteristic));
        if (p.IsZero)
        {
            throw new ArgumentException("The zero polynomial has no stability conditions.", nameof(characteristic));
        }

        int n = p.Terms.Max(t => t.Monomial[0]);
        if (n > MaxHurwitzDegree)
        {
            throw new NotSupportedException($"Symbolic stability conditions are limited to degree {MaxHurwitzDegree}.");
        }

        // a[k] is the coefficient of s^(n - k)
        var a = Enumerable.Range(0, n + 1).Select(k => ring.Create(p.Terms
            .Where(t => t.Monomial[0] == n - k)
            .Select(t => (new Monomial([0, .. Enumerable.Range(1, names.Length - 1).Select(i => t.Monomial[i])]), t.Coefficient)))).ToArray();
        var minors = HurwitzMinors(a, ring);

        var leading = a[0].ToExpression();
        var tested = n == 0 ? [] : minors[..^1].Append(a[n]).ToArray();
        var positive = Branch(tested, alternate: false);
        var negative = Branch(tested, alternate: true);
        bool leadingConstant = a[0].IsConstant;
        var condition = leadingConstant
            ? (a[0].LeadingCoefficient.IsNegative ? Combine(negative) : Combine(positive))
            : (Sign(leading, positive: true) & Combine(positive)) | (Sign(leading, positive: false) & Combine(negative));

        var result = new HurwitzConditions(
            n,
            leading,
            [.. minors.Select(m => m.ToExpression())],
            [.. leadingConstant && a[0].LeadingCoefficient.IsNegative ? negative : positive],
            condition);
        if (Steps.IsRecording)
        {
            for (int i = 0; i < n; i++)
            {
                Steps.AddFormula($"Hurwitz minor {i + 1}", $"\\Delta_{{{i + 1}}} = {result.Minors[i].ToLatex()}");
            }

            Steps.AddFormula("Stability condition", condition.ToLatex());
        }

        return result;

        // the conditions of one sign of the leading coefficient; for a_n < 0 they are those of -p
        List<Condition> Branch(MultivariatePolynomial<Rational>[] values, bool alternate)
        {
            var list = new List<Condition>();
            for (int i = 0; i < values.Length; i++)
            {
                // the last entry is a_0, the others are the minors of order i + 1
                bool flip = alternate && (i == values.Length - 1 || i % 2 == 0);
                var v = flip ? -values[i] : values[i];
                if (v.IsConstant)
                {
                    if (!v.IsZero && !v.LeadingCoefficient.IsNegative)
                    {
                        continue;
                    }

                    list.Add(Condition.False);
                    continue;
                }

                Condition relation = Sign(v.ToExpression(), positive: true);
                if (!list.Contains(relation))
                {
                    list.Add(relation);
                }
            }

            return list;
        }

        static Condition Sign(Expression e, bool positive) =>
            new Condition.Relation(e, positive ? RelationKind.Greater : RelationKind.Less, Expression.Constant(Rational.Zero));

        static Condition Combine(List<Condition> parts) => parts.Aggregate(Condition.True, Condition.And);
    }

    // Laplace expansion along the last row over all column subsets: division-free, and every leading minor appears on the way
    private static MultivariatePolynomial<Rational>[] HurwitzMinors(MultivariatePolynomial<Rational>[] a, MultivariatePolynomialRing ring)
    {
        int n = a.Length - 1;
        var det = new MultivariatePolynomial<Rational>[1 << n];
        det[0] = ring.One;
        for (int mask = 1; mask < 1 << n; mask++)
        {
            int row = BitOperations.PopCount((uint)mask) - 1;
            var sum = ring.Zero;
            for (int j = 0; j < n; j++)
            {
                int k = 2 * j - row + 1;
                if ((mask & (1 << j)) == 0 || k < 0 || k > n || a[k].IsZero)
                {
                    continue;
                }

                var rest = det[mask & ~(1 << j)];
                if (rest.IsZero)
                {
                    continue;
                }

                var term = a[k] * rest;
                sum = BitOperations.PopCount((uint)(mask >> (j + 1))) % 2 == 0 ? sum + term : sum - term;
            }

            det[mask] = sum;
        }

        return [.. Enumerable.Range(1, n).Select(k => det[(1 << k) - 1])];
    }
}
