using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Geometry;

/// <summary>
/// Tensor analysis and differential geometry
/// Based on modern differential geometry and general relativity
/// </summary>
public class Tensor
{
    private readonly Rational[] _data; // row-major, index (i_1, ..., i_r) -> sum i_k n^(r-k)

    /// <summary>
    /// The components as a four-dimensional array (unused trailing dimensions have length 1), a copy; available for total
    /// rank $\le 4$. Use the indexer for any rank and <see cref="Scalar"/> for rank 0.
    /// </summary>
    /// <exception cref="InvalidOperationException">The rank exceeds 4.</exception>
    public Rational[,,,] Components
    {
        get
        {
            if (Rank > 4)
            {
                throw new InvalidOperationException("Components as a 4-dimensional array need rank <= 4; use the indexer.");
            }

            int d(int k) => Rank > k ? Dimension : 1;
            var c = new Rational[d(0), d(1), d(2), d(3)];
            for (int i = 0; i < d(0); i++)
            {
                for (int j = 0; j < d(1); j++)
                {
                    for (int k = 0; k < d(2); k++)
                    {
                        for (int l = 0; l < d(3); l++)
                        {
                            c[i, j, k, l] = _data[((i * d(1) + j) * d(2) + k) * d(3) + l];
                        }
                    }
                }
            }

            return c;
        }
    }

    /// <summary>The value of a rank-0 tensor (a scalar, e.g. a full contraction).</summary>
    public Rational Scalar => Rank == 0 ? _data[0] : throw new InvalidOperationException("Only a rank-0 tensor is a scalar.");

    /// <summary>
    /// Contravariant indices count
    /// </summary>
    public int ContravariantRank { get; }

    /// <summary>
    /// Covariant indices count
    /// </summary>
    public int CovariantRank { get; }

    /// <summary>
    /// Total rank of tensor
    /// </summary>
    public int Rank => ContravariantRank + CovariantRank;

    /// <summary>
    /// Dimension of the space
    /// </summary>
    public int Dimension { get; }

    /// <summary>
    /// Creates the zero tensor of type $(p, q)$ with $p$ upper and $q$ lower indices in $n$ dimensions (any total rank; the
    /// $n^{p+q}$ components are stored in one flat array).
    /// </summary>
    /// <exception cref="ArgumentException">A rank is negative, the dimension is not positive, or $n^{p+q}$ exceeds $2^{24}$ components.</exception>
    public Tensor(int contravariantRank, int covariantRank, int dimension)
    {
        if (contravariantRank < 0 || covariantRank < 0)
        {
            throw new ArgumentException("Ranks must be non-negative.");
        }

        if (dimension < 1)
        {
            throw new ArgumentException("The dimension must be positive.");
        }

        ContravariantRank = contravariantRank;
        CovariantRank = covariantRank;
        Dimension = dimension;
        double size = Math.Pow(dimension, contravariantRank + covariantRank);
        if (size > 1 << 24)
        {
            throw new ArgumentException($"A tensor with {size} components is too large.");
        }

        _data = new Rational[(int)size];
        Array.Fill(_data, Rational.Zero);
    }

    /// <summary>
    /// Gets or sets tensor component
    /// </summary>
    public Rational this[params int[] indices]
    {
        get => _data[Offset(indices)];
        set => _data[Offset(indices)] = value;
    }

    private int Offset(int[] indices)
    {
        if (indices.Length != Rank)
        {
            throw new ArgumentException($"Expected {Rank} indices, got {indices.Length}");
        }

        int offset = 0;
        foreach (var index in indices)
        {
            if (index < 0 || index >= Dimension)
            {
                throw new ArgumentOutOfRangeException($"Index {index} out of range [0, {Dimension})");
            }

            offset = offset * Dimension + index;
        }
        return offset;
    }

    /// <summary>
    /// Tensor addition
    /// </summary>
    public static Tensor operator +(Tensor left, Tensor right)
    {
        if (left.ContravariantRank != right.ContravariantRank ||
            left.CovariantRank != right.CovariantRank ||
            left.Dimension != right.Dimension)
        {
            throw new ArgumentException("Tensors must have same type and dimension");
        }

        var result = new Tensor(left.ContravariantRank, left.CovariantRank, left.Dimension);

        IterateOverAllIndices(result, (indices) =>
        {
            result[indices] = left[indices] + right[indices];
        });

        return result;
    }

    /// <summary>
    /// Scalar multiplication
    /// </summary>
    public static Tensor operator *(Rational scalar, Tensor tensor)
    {
        var result = new Tensor(tensor.ContravariantRank, tensor.CovariantRank, tensor.Dimension);

        IterateOverAllIndices(result, (indices) =>
        {
            result[indices] = scalar * tensor[indices];
        });

        return result;
    }

    /// <summary>
    /// Contraction $T^{\dots a\dots}{}_{\dots a\dots}$: sums the contravariant index number <paramref name="upperIndex"/> with the
    /// covariant index number <paramref name="lowerIndex"/> (both 0-based within their group). The remaining indices keep their order.
    /// </summary>
    public Tensor Contract(int upperIndex, int lowerIndex)
    {
        if (upperIndex < 0 || upperIndex >= ContravariantRank || lowerIndex < 0 || lowerIndex >= CovariantRank)
        {
            throw new ArgumentException("Invalid contraction indices");
        }

        var result = new Tensor(ContravariantRank - 1, CovariantRank - 1, Dimension);
        int upperPos = upperIndex;
        int lowerPos = ContravariantRank + lowerIndex;
        var source = new int[Rank];

        IterateOverAllIndices(result, resultIndices =>
        {
            var sum = Rational.Zero;
            for (int k = 0; k < Dimension; k++)
            {
                int r = 0;
                for (int pos = 0; pos < Rank; pos++)
                {
                    source[pos] = pos == upperPos || pos == lowerPos ? k : resultIndices[r++];
                }

                sum += this[source];
            }
            result[resultIndices] = sum;
        });
        return result;
    }

    /// <summary>
    /// Tensor (outer) product: $(S \otimes T)^{a b}{}_{c d} = S^{a}{}_{c}\, T^{b}{}_{d}$. The contravariant indices of both
    /// factors come first (left before right), then the covariant ones.
    /// </summary>
    public static Tensor TensorProduct(Tensor left, Tensor right)
    {
        if (left.Dimension != right.Dimension)
        {
            throw new ArgumentException("Tensors must have same dimension");
        }

        var result = new Tensor(left.ContravariantRank + right.ContravariantRank, left.CovariantRank + right.CovariantRank, left.Dimension);
        var li = new int[left.Rank];
        var ri = new int[right.Rank];

        Tensor.IterateOverAllIndices(result, idx =>
        {
            int pos = 0;
            for (int i = 0; i < left.ContravariantRank; i++)
            {
                li[i] = idx[pos++];
            }

            for (int i = 0; i < right.ContravariantRank; i++)
            {
                ri[i] = idx[pos++];
            }

            for (int i = 0; i < left.CovariantRank; i++)
            {
                li[left.ContravariantRank + i] = idx[pos++];
            }

            for (int i = 0; i < right.CovariantRank; i++)
            {
                ri[right.ContravariantRank + i] = idx[pos++];
            }

            result[idx] = left[li] * right[ri];
        });
        return result;
    }

    internal static void IterateOverAllIndices(Tensor tensor, Action<int[]> action)
    {
        var indices = new int[tensor.Rank];
        IterateRecursive(tensor, indices, 0, action);
    }

    private static void IterateRecursive(Tensor tensor, int[] indices, int depth, Action<int[]> action)
    {
        if (depth == tensor.Rank)
        {
            action(indices);
            return;
        }

        for (int i = 0; i < tensor.Dimension; i++)
        {
            indices[depth] = i;
            IterateRecursive(tensor, indices, depth + 1, action);
        }
    }
}

/// <summary>
/// Metric tensor for Riemannian geometry
/// </summary>
public class MetricTensor : Tensor
{
    /// <summary>
    /// Creates the zero metric $g_{\mu\nu}$ in $n$ dimensions; fill it with <see cref="SetEuclidean"/>, <see cref="SetMinkowski"/> or by indexing.
    /// </summary>
    public MetricTensor(int dimension) : base(0, 2, dimension)
    {
        // Metric tensor is symmetric and positive definite
    }

    /// <summary>
    /// Sets the metric to Euclidean (identity matrix)
    /// </summary>
    public void SetEuclidean()
    {
        for (int i = 0; i < Dimension; i++)
        {
            for (int j = 0; j < Dimension; j++)
            {
                this[i, j] = i == j ? Rational.One : Rational.Zero;
            }
        }
    }

    /// <summary>
    /// Sets the metric to Minkowski (for special relativity)
    /// </summary>
    public void SetMinkowski()
    {
        if (Dimension != 4)
        {
            throw new InvalidOperationException("Minkowski metric requires 4 dimensions");
        }

        for (int i = 0; i < 4; i++)
        {
            for (int j = 0; j < 4; j++)
            {
                if (i == j)
                {
                    this[i, j] = i == 0 ? Rational.NegativeOne : Rational.One;
                }
                else
                {
                    this[i, j] = Rational.Zero;
                }
            }
        }
    }

    /// <summary>
    /// Computes the determinant of the metric
    /// </summary>
    public Rational Determinant()
    {
        var m = ToArray();
        return GaussJordan(m, null);
    }

    /// <summary>
    /// Computes the inverse metric (contravariant components)
    /// </summary>
    public MetricTensor Inverse()
    {
        var m = ToArray();
        var inv = new Rational[Dimension, Dimension];
        for (int i = 0; i < Dimension; i++)
        {
            for (int j = 0; j < Dimension; j++)
            {
                inv[i, j] = i == j ? Rational.One : Rational.Zero;
            }
        }

        if (GaussJordan(m, inv).IsZero)
        {
            throw new InvalidOperationException("Metric tensor is singular and has no inverse");
        }

        var result = new MetricTensor(Dimension);
        for (int i = 0; i < Dimension; i++)
        {
            for (int j = 0; j < Dimension; j++)
            {
                result[i, j] = inv[i, j];
            }
        }

        return result;
    }

    private Rational[,] ToArray()
    {
        var m = new Rational[Dimension, Dimension];
        for (int i = 0; i < Dimension; i++)
        {
            for (int j = 0; j < Dimension; j++)
            {
                m[i, j] = this[i, j];
            }
        }

        return m;
    }

    /// <summary>
    /// Exact Gauss-Jordan elimination with row pivoting. Reduces <paramref name="m"/> to the identity,
    /// applying the same row operations to <paramref name="companion"/> (if given, which then holds the inverse),
    /// and returns the determinant (zero if singular).
    /// </summary>
    private Rational GaussJordan(Rational[,] m, Rational[,]? companion)
    {
        var n = Dimension;
        var det = Rational.One;

        for (int col = 0; col < n; col++)
        {
            int pivot = -1;
            for (int r = col; r < n; r++)
            {
                if (!m[r, col].IsZero) { pivot = r; break; }
            }
            if (pivot < 0)
            {
                return Rational.Zero;
            }

            if (pivot != col)
            {
                for (int k = 0; k < n; k++)
                {
                    (m[col, k], m[pivot, k]) = (m[pivot, k], m[col, k]);
                    if (companion != null)
                    {
                        (companion[col, k], companion[pivot, k]) = (companion[pivot, k], companion[col, k]);
                    }
                }
                det = -det;
            }

            var p = m[col, col];
            det *= p;
            for (int k = 0; k < n; k++)
            {
                m[col, k] /= p;
                if (companion != null)
                {
                    companion[col, k] /= p;
                }
            }

            for (int r = 0; r < n; r++)
            {
                if (r == col || m[r, col].IsZero)
                {
                    continue;
                }

                var f = m[r, col];
                for (int k = 0; k < n; k++)
                {
                    m[r, k] -= f * m[col, k];
                    if (companion != null)
                    {
                        companion[r, k] -= f * companion[col, k];
                    }
                }
            }
        }

        return det;
    }
}

/// <summary>
/// Riemann curvature tensor
/// </summary>
public class RiemannTensor : Tensor
{
    /// <summary>
    /// Creates the zero curvature tensor $R^{\rho}{}_{\sigma\mu\nu}$ in $n$ dimensions.
    /// </summary>
    public RiemannTensor(int dimension) : base(1, 3, dimension)
    {
        // Riemann tensor has one contravariant and three covariant indices
    }

    /// <summary>
    /// Riemann tensor of a connection with constant coefficients (all derivatives $\partial\Gamma$ vanish), e.g. a flat
    /// space in affine coordinates: $R^{\rho}{}_{\sigma\mu\nu} = \Gamma^{\rho}_{\mu\lambda}\Gamma^{\lambda}_{\nu\sigma} - \Gamma^{\rho}_{\nu\lambda}\Gamma^{\lambda}_{\mu\sigma}$.
    /// Use the overload with a derivative function when the coefficients depend on the coordinates.
    /// </summary>
    public void ComputeFromChristoffel(ChristoffelSymbols christoffel)
        => ComputeFromChristoffel(christoffel, (_, _, _, _) => Rational.Zero);

    /// <summary>
    /// Riemann tensor from the connection and its coordinate derivatives:
    /// $R^{\rho}{}_{\sigma\mu\nu} = \partial_\mu\Gamma^{\rho}_{\nu\sigma} - \partial_\nu\Gamma^{\rho}_{\mu\sigma}
    /// + \Gamma^{\rho}_{\mu\lambda}\Gamma^{\lambda}_{\nu\sigma} - \Gamma^{\rho}_{\nu\lambda}\Gamma^{\lambda}_{\mu\sigma}$.
    /// </summary>
    /// <param name="christoffel">The connection coefficients $\Gamma^{i}_{jk}$ at the point.</param>
    /// <param name="derivative"><c>derivative(mu, rho, nu, sigma)</c> = $\partial_\mu\Gamma^{\rho}_{\nu\sigma}$ at the point.</param>
    public void ComputeFromChristoffel(ChristoffelSymbols christoffel, Func<int, int, int, int, Rational> derivative)
    {
        if (christoffel.Dimension != Dimension)
        {
            throw new ArgumentException("Dimension mismatch");
        }

        for (int rho = 0; rho < Dimension; rho++)
        {
            for (int sigma = 0; sigma < Dimension; sigma++)
            {
                for (int mu = 0; mu < Dimension; mu++)
                {
                    for (int nu = 0; nu < Dimension; nu++)
                    {
                        var component = derivative(mu, rho, nu, sigma) - derivative(nu, rho, mu, sigma);
                        for (int lambda = 0; lambda < Dimension; lambda++)
                        {
                            component += christoffel[rho, mu, lambda] * christoffel[lambda, nu, sigma];
                            component -= christoffel[rho, nu, lambda] * christoffel[lambda, mu, sigma];
                        }
                        this[rho, sigma, mu, nu] = component;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Ricci tensor (contraction of Riemann tensor)
    /// Ricci tensor $R_{\mu\nu} = R^{\rho}{}_{\mu\rho\nu}$.
    /// </summary>
    public Tensor RicciTensor()
    {
        var ricci = new Tensor(0, 2, Dimension);

        for (int mu = 0; mu < Dimension; mu++)
        {
            for (int nu = 0; nu < Dimension; nu++)
            {
                var component = Rational.Zero;

                for (int rho = 0; rho < Dimension; rho++)
                {
                    component += this[rho, mu, rho, nu];
                }

                ricci[mu, nu] = component;
            }
        }

        return ricci;
    }

    /// <summary>
    /// Ricci scalar (trace of Ricci tensor)
    /// Ricci scalar $R = g^{\mu\nu} R_{\mu\nu}$.
    /// </summary>
    public Rational RicciScalar(MetricTensor metric)
    {
        var ricci = RicciTensor();
        var inverseMetric = metric.Inverse();
        var scalar = Rational.Zero;

        for (int mu = 0; mu < Dimension; mu++)
        {
            for (int nu = 0; nu < Dimension; nu++)
            {
                scalar += inverseMetric[mu, nu] * ricci[mu, nu];
            }
        }

        return scalar;
    }
}

/// <summary>
/// Christoffel symbols (connection coefficients)
/// </summary>
public class ChristoffelSymbols
{
    private readonly Rational[,,] _symbols;

    /// <summary>
    /// Dimension $n$ of the space.
    /// </summary>
    public int Dimension { get; }

    /// <summary>
    /// Creates the zero connection $\Gamma^i_{jk}$ in $n$ dimensions.
    /// </summary>
    public ChristoffelSymbols(int dimension)
    {
        Dimension = dimension;
        _symbols = new Rational[dimension, dimension, dimension];

        // Initialize to zero
        for (int i = 0; i < dimension; i++)
        {
            for (int j = 0; j < dimension; j++)
            {
                for (int k = 0; k < dimension; k++)
                {
                    _symbols[i, j, k] = Rational.Zero;
                }
            }
        }
    }

    /// <summary>
    /// Christoffel symbol $\Gamma^{i}_{jk}$.
    /// </summary>
    public Rational this[int i, int j, int k]
    {
        get => _symbols[i, j, k];
        set => _symbols[i, j, k] = value;
    }

    /// <summary>
    /// Computes Christoffel symbols from metric tensor
    /// $\Gamma^{i}_{jk} = \tfrac12\, g^{il}\,(\partial_j g_{lk} + \partial_k g_{jl} - \partial_l g_{jk})$, with the partial derivatives supplied by <c>metricDerivative(derivative, a, b)</c> $= \partial_{\text{derivative}} g_{ab}$.
    /// </summary>
    public void ComputeFromMetric(MetricTensor metric, Func<int, int, int, Rational> metricDerivative)
    {
        var inverseMetric = metric.Inverse();

        for (int i = 0; i < Dimension; i++)
        {
            for (int j = 0; j < Dimension; j++)
            {
                for (int k = 0; k < Dimension; k++)
                {
                    var symbol = Rational.Zero;

                    for (int l = 0; l < Dimension; l++)
                    {
                        var term1 = metricDerivative(j, l, k); // ∂_j g_lk
                        var term2 = metricDerivative(k, j, l); // ∂_k g_jl
                        var term3 = metricDerivative(l, j, k); // ∂_l g_jk

                        symbol += inverseMetric[i, l] * (term1 + term2 - term3) / new Rational(2);
                    }

                    this[i, j, k] = symbol;
                }
            }
        }
    }
}

/// <summary>
/// Covariant derivative operator
/// </summary>
public class CovariantDerivative
{
    private readonly ChristoffelSymbols _connection;

    /// <summary>
    /// Creates the covariant derivative $\nabla$ for the given connection.
    /// </summary>
    public CovariantDerivative(ChristoffelSymbols connection)
    {
        _connection = connection;
    }

    /// <summary>
    /// Covariant derivative of a vector field
    /// ∇_μ V^ν = ∂_μ V^ν + Γ^ν_μλ V^λ
    /// </summary>
    public Tensor DerivativeOfVector(Tensor vector, int derivativeIndex,
        Func<int, int, Rational> partialDerivative)
    {
        if (vector.ContravariantRank != 1 || vector.CovariantRank != 0)
        {
            throw new ArgumentException("Expected contravariant vector");
        }

        var result = new Tensor(1, 1, _connection.Dimension);

        for (int nu = 0; nu < _connection.Dimension; nu++)
        {
            var component = partialDerivative(derivativeIndex, nu); // ∂_μ V^ν

            for (int lambda = 0; lambda < _connection.Dimension; lambda++)
            {
                component += _connection[nu, derivativeIndex, lambda] * vector[lambda];
            }

            result[nu, derivativeIndex] = component;
        }

        return result;
    }

    /// <summary>
    /// Covariant derivative of a one-form
    /// ∇_μ ω_ν = ∂_μ ω_ν - Γ^λ_μν ω_λ
    /// </summary>
    public Tensor DerivativeOfOneForm(Tensor oneForm, int derivativeIndex,
        Func<int, int, Rational> partialDerivative)
    {
        if (oneForm.ContravariantRank != 0 || oneForm.CovariantRank != 1)
        {
            throw new ArgumentException("Expected covariant vector (one-form)");
        }

        var result = new Tensor(0, 2, _connection.Dimension);

        for (int nu = 0; nu < _connection.Dimension; nu++)
        {
            var component = partialDerivative(derivativeIndex, nu); // ∂_μ ω_ν

            for (int lambda = 0; lambda < _connection.Dimension; lambda++)
            {
                component -= _connection[lambda, derivativeIndex, nu] * oneForm[lambda];
            }

            result[derivativeIndex, nu] = component;
        }

        return result;
    }
}

/// <summary>
/// Einstein field equations solver (simplified)
/// </summary>
public static class EinsteinEquations
{
    /// <summary>
    /// Computes Einstein tensor G_μν = R_μν - (1/2) R g_μν
    /// </summary>
    public static Tensor ComputeEinsteinTensor(RiemannTensor riemann, MetricTensor metric)
    {
        var ricci = riemann.RicciTensor();
        var ricciScalar = riemann.RicciScalar(metric);
        var einstein = new Tensor(0, 2, metric.Dimension);

        for (int mu = 0; mu < metric.Dimension; mu++)
        {
            for (int nu = 0; nu < metric.Dimension; nu++)
            {
                einstein[mu, nu] = ricci[mu, nu] -
                    new Rational(1, 2) * ricciScalar * metric[mu, nu];
            }
        }

        return einstein;
    }

    /// <summary>
    /// Stress-energy tensor for perfect fluid
    /// T_μν = (ρ + p) u_μ u_ν + p g_μν
    /// </summary>
    public static Tensor PerfectFluidStressEnergy(MetricTensor metric, Tensor fourVelocity,
        Rational density, Rational pressure)
    {
        var stressEnergy = new Tensor(0, 2, metric.Dimension);

        for (int mu = 0; mu < metric.Dimension; mu++)
        {
            for (int nu = 0; nu < metric.Dimension; nu++)
            {
                stressEnergy[mu, nu] = (density + pressure) * fourVelocity[mu] * fourVelocity[nu] +
                                     pressure * metric[mu, nu];
            }
        }

        return stressEnergy;
    }
}

/// <summary>
/// Tensor calculus utilities
/// </summary>
public static class TensorCalculus
{
    /// <summary>
    /// Raises the covariant index number <paramref name="indexToRaise"/> (0-based among the covariant indices) with the inverse
    /// metric: $T^{\dots\mu\dots} = g^{\mu\nu} T_{\dots\nu\dots}$. The new contravariant index is placed after the existing
    /// contravariant ones; the remaining covariant indices keep their order.
    /// </summary>
    public static Tensor RaiseIndex(Tensor covariantTensor, MetricTensor metric, int indexToRaise)
    {
        if (covariantTensor.CovariantRank == 0)
        {
            throw new ArgumentException("No covariant indices to raise");
        }

        if (indexToRaise < 0 || indexToRaise >= covariantTensor.CovariantRank)
        {
            throw new ArgumentOutOfRangeException(nameof(indexToRaise));
        }

        int n = metric.Dimension;
        int up = covariantTensor.ContravariantRank;
        var result = new Tensor(up + 1, covariantTensor.CovariantRank - 1, n);
        var inverse = metric.Inverse();
        var source = new int[covariantTensor.Rank];
        int srcPos = up + indexToRaise;

        Tensor.IterateOverAllIndices(result, idx =>
        {
            var sum = Rational.Zero;
            for (int nu = 0; nu < n; nu++)
            {
                int k = 0;
                for (int pos = 0; pos < up; pos++)
                {
                    source[pos] = idx[k++];
                }

                int mu = idx[k++];
                for (int pos = up; pos < source.Length; pos++)
                {
                    source[pos] = pos == srcPos ? nu : idx[k++];
                }

                sum += inverse[mu, nu] * covariantTensor[source];
            }
            result[idx] = sum;
        });
        return result;
    }

    /// <summary>
    /// Lowers the contravariant index number <paramref name="indexToLower"/> (0-based among the contravariant indices) with the
    /// metric: $T_{\mu} = g_{\mu\nu} T^{\nu}$. The new covariant index is placed first among the covariant ones.
    /// </summary>
    public static Tensor LowerIndex(Tensor contravariantTensor, MetricTensor metric, int indexToLower)
    {
        if (contravariantTensor.ContravariantRank == 0)
        {
            throw new ArgumentException("No contravariant indices to lower");
        }

        if (indexToLower < 0 || indexToLower >= contravariantTensor.ContravariantRank)
        {
            throw new ArgumentOutOfRangeException(nameof(indexToLower));
        }

        int n = metric.Dimension;
        int up = contravariantTensor.ContravariantRank - 1;
        var result = new Tensor(up, contravariantTensor.CovariantRank + 1, n);
        var source = new int[contravariantTensor.Rank];

        Tensor.IterateOverAllIndices(result, idx =>
        {
            // idx layout: [remaining upper..., mu, old lower...]
            var sum = Rational.Zero;
            int mu = idx[up];
            for (int nu = 0; nu < n; nu++)
            {
                int k = 0;
                for (int pos = 0; pos < contravariantTensor.ContravariantRank; pos++)
                {
                    source[pos] = pos == indexToLower ? nu : idx[k++];
                }

                k = up + 1;
                for (int pos = contravariantTensor.ContravariantRank; pos < source.Length; pos++)
                {
                    source[pos] = idx[k++];
                }

                sum += metric[mu, nu] * contravariantTensor[source];
            }
            result[idx] = sum;
        });
        return result;
    }

    /// <summary>
    /// Computes the norm of a vector using the metric
    /// ||V|| = √(g_μν V^μ V^ν)
    /// </summary>
    public static Rational VectorNorm(Tensor vector, MetricTensor metric)
    {
        if (vector.ContravariantRank != 1 || vector.CovariantRank != 0)
        {
            throw new ArgumentException("Expected contravariant vector");
        }

        var normSquared = Rational.Zero;

        for (int mu = 0; mu < metric.Dimension; mu++)
        {
            for (int nu = 0; nu < metric.Dimension; nu++)
            {
                normSquared += metric[mu, nu] * vector[mu] * vector[nu];
            }
        }

        return RationalMath.Sqrt(Rational.Abs(normSquared));
    }

}
