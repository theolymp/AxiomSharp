using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Statistics;

/// <summary>A principal component: an eigenvalue of the covariance matrix with its eigenspace.</summary>
/// <param name="Variance">The variance along the component: exact if <paramref name="IsExact"/>, otherwise an approximation.</param>
/// <param name="VarianceValue">The variance as a number, to the requested decimal places (for a total variance below 1 to that many places beyond its leading one).</param>
/// <param name="IsExact">True if <paramref name="Variance"/> is the exact eigenvalue.</param>
/// <param name="Multiplicity">The number of directions with this variance.</param>
/// <param name="Directions">A basis of the eigenspace, not normalised (rounded for an approximate eigenvalue).</param>
/// <param name="ExplainedRatio">The share of the total variance of all <paramref name="Multiplicity"/> directions, rounded to the requested digits.</param>
public sealed partial record PrincipalComponent(Expression Variance, Rational VarianceValue, bool IsExact, int Multiplicity,
    ImmutableArray<Vector> Directions, Rational ExplainedRatio);

/// <summary>Result of a principal component analysis.</summary>
/// <param name="Means">The column means.</param>
/// <param name="Covariance">The sample covariance matrix (divisor $n - 1$), exact.</param>
/// <param name="TotalVariance">Its trace, the sum of all variances, exact.</param>
/// <param name="Components">The components, largest variance first.</param>
public sealed partial record PrincipalComponentResult(ImmutableArray<Rational> Means, Matrix Covariance, Rational TotalVariance,
    ImmutableArray<PrincipalComponent> Components);

/// <summary>Principal component analysis of exact data: the eigen decomposition of the sample covariance matrix.</summary>
public static class PrincipalComponents
{
    /// <summary>The largest <c>digits</c>.</summary>
    public const int MaxDigits = 100;

    /// <summary>Analyses the data; each row is an observation, each column a variable.</summary>
    public static PrincipalComponentResult Of(Rational[,] data, int digits = 20)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, MaxDigits);
        int n = data.GetLength(0), p = data.GetLength(1);
        if (n < 2 || p < 1)
        {
            throw new ArgumentException("At least two observations and one variable are needed.", nameof(data));
        }

        var means = new Rational[p];
        for (int j = 0; j < p; j++)
        {
            for (int i = 0; i < n; i++)
            {
                means[j] += data[i, j];
            }

            means[j] /= n;
        }

        var covariance = new Expression[p, p];
        var total = Rational.Zero;
        for (int j = 0; j < p; j++)
        {
            for (int k = 0; k <= j; k++)
            {
                var sum = Rational.Zero;
                for (int i = 0; i < n; i++)
                {
                    sum += (data[i, j] - means[j]) * (data[i, k] - means[k]);
                }

                sum /= n - 1;
                covariance[j, k] = covariance[k, j] = Expression.Constant(sum);
                if (j == k)
                {
                    total += sum;
                }
            }
        }

        if (total.IsZero)
        {
            throw new ArgumentException("All observations are equal: there is no variance to explain.", nameof(data));
        }

        // the eigenvalues of the covariance divided by its trace are the explained shares: their error does not depend on the unit
        var shares = new Expression[p, p];
        for (int j = 0; j < p; j++)
        {
            for (int k = 0; k < p; k++)
            {
                shares[j, k] = Expression.Constant(((ConstantExpression)covariance[j, k]).Value / total);
            }
        }

        // places before the point of a large total, and behind it of a small one
        int above = total > 1 ? Rational.Ceiling(total).Numerator.ToString(System.Globalization.CultureInfo.InvariantCulture).Length : 0;
        int below = total < 1 ? (total.Denominator / total.Numerator).ToString(System.Globalization.CultureInfo.InvariantCulture).Length : 0;
        var system = Spectral.Eigen(new Matrix(shares), EvaluationContext.Empty.WithDigits(digits + 5 + above));
        var components = system.Eigenvalues
            .OrderByDescending(e => e.Approximation.Re)
            .Select(e =>
            {
                bool exact = e.IsExact || e.IsClosedForm;
                var share = e.Value is ConstantExpression constant && exact ? constant.Value : e.Approximation.Re;
                var value = RationalMath.Round(share * total, digits + below);
                var variance = exact ? (e.Value * Expression.Constant(total)).Simplify() : ConstantExpression.Approximately(value);
                return new PrincipalComponent(variance, value, exact, e.AlgebraicMultiplicity, e.Eigenvectors,
                    RationalMath.Round(e.AlgebraicMultiplicity * share, digits));
            })
            .ToImmutableArray();
        var matrix = new Matrix(covariance);
        return new PrincipalComponentResult([.. means], matrix, total, components);
    }
}
