using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.FunctionalAnalysis;

// Functional analysis on finite-dimensional real spaces: norms, Banach and Hilbert spaces, linear functionals.

/// <summary>
/// Abstract norm for vector spaces
/// Norm axioms $\|x\| \ge 0$, $\|x\| = 0 \iff x = 0$, $\|\lambda x\| = |\lambda|\,\|x\|$ and the triangle inequality
/// </summary>
public abstract class Norm<T>
{
    /// <summary>
    /// Computes the norm ||x|| of element x
    /// Must satisfy: ||x|| ≥ 0, ||x|| = 0 ⟺ x = 0, ||λx|| = |λ|||x||, ||x + y|| ≤ ||x|| + ||y||
    /// </summary>
    public abstract Rational Compute(T element);

    /// <summary>
    /// Checks the norm axioms for the given elements: $\|x\| \ge 0$, $\|0\| = 0$, $\|\lambda x\| = |\lambda|\,\|x\|$ and
    /// $\|x + y\| \le \|x\| + \|y\|$. With exact norms (the default <paramref name="tolerance"/> is zero) the comparison is exact;
    /// pass a tolerance such as $10^{-25}$ for norms that involve an irrational root.
    /// </summary>
    public virtual bool VerifyNormAxioms(T x, T y, Rational lambda, Func<T, T, T> add, Func<Rational, T, T> scale, T zero, Rational? tolerance = null)
    {
        var tol = tolerance ?? Rational.Zero;
        var normX = Compute(x);
        var normY = Compute(y);
        var normZero = Compute(zero);

        // Axiom 1: ||x|| ≥ 0
        if (normX < Rational.Zero || normY < Rational.Zero)
        {
            return false;
        }

        // Axiom 2: ||0|| = 0
        if (normZero != Rational.Zero)
        {
            return false;
        }

        // Axiom 3: ||λx|| = |λ|||x||
        var scaledX = scale(lambda, x);
        var normScaledX = Compute(scaledX);
        var expectedNorm = Rational.Abs(lambda) * normX;
        if (Rational.Abs(normScaledX - expectedNorm) > tol)
        {
            return false;
        }

        // Axiom 4: Triangle inequality ||x + y|| ≤ ||x|| + ||y||
        var sum = add(x, y);
        var normSum = Compute(sum);
        if (normSum > normX + normY + tol)
        {
            return false;
        }

        return true;
    }
}

/// <summary>
/// Euclidean norm for real vectors
/// ||x|| = √(Σ xi²)
/// </summary>
public class EuclideanNorm : Norm<ImmutableArray<Rational>>
{
    /// <summary>
    /// Euclidean norm $\|x\|_2 = \sqrt{\sum_i x_i^2}$.
    /// Uses a symbolic square root that Core cannot evaluate, so this throws <see cref="NotSupportedException"/> (see Limitations).
    /// </summary>
    public override Rational Compute(ImmutableArray<Rational> vector)
    {
        var sumOfSquares = Rational.Zero;
        foreach (var component in vector)
        {
            sumOfSquares += component * component;
        }

        // exact when the sum is a rational square, otherwise accurate to RationalMath.DefaultDigits
        return RationalMath.Sqrt(sumOfSquares);
    }
}

/// <summary>
/// p-norm for real vectors: ||x||_p = (Σ |xi|^p)^(1/p)
/// Special vector norms
/// </summary>
public class PNorm : Norm<ImmutableArray<Rational>>
{
    /// <summary>
    /// Exponent $p \gt 0$ of the norm.
    /// </summary>
    public Rational P { get; }

    /// <summary>
    /// Creates the norm $\|x\|_p = \bigl(\sum_i |x_i|^p\bigr)^{1/p}$.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="p"/> is not positive.</exception>
    public PNorm(Rational p)
    {
        if (p <= Rational.Zero)
        {
            throw new ArgumentException("p must be positive");
        }

        P = p;
    }

    /// <summary>
    /// $p$-norm; exact for $p = 1$ (sum of absolute values), via the Euclidean norm for $p = 2$, and otherwise through Core's power evaluation, which only supports integer exponents (so non-integer $1/p$ throws).
    /// </summary>
    public override Rational Compute(ImmutableArray<Rational> vector)
    {
        if (P == Rational.One)
        {
            // L1 norm: ||x||_1 = Σ |xi|
            var sum = Rational.Zero;
            foreach (var component in vector)
            {
                sum += Rational.Abs(component);
            }
            return sum;
        }

        if (P == new Rational(2))
        {
            // L2 norm (Euclidean)
            return new EuclideanNorm().Compute(vector);
        }

        // General p-norm (exact when all powers are rational)
        var sumOfPowers = Rational.Zero;
        foreach (var component in vector)
        {
            sumOfPowers += RationalMath.Pow(Rational.Abs(component), P);
        }

        return RationalMath.Pow(sumOfPowers, Rational.One / P);
    }
}

/// <summary>
/// Maximum norm (infinity norm): ||x||_∞ = max |xi|
/// Special vector norms
/// </summary>
public class MaximumNorm : Norm<ImmutableArray<Rational>>
{
    /// <summary>
    /// Maximum norm $\|x\|_\infty = \max_i |x_i|$; exact.
    /// </summary>
    public override Rational Compute(ImmutableArray<Rational> vector)
    {
        if (vector.IsEmpty)
        {
            return Rational.Zero;
        }

        var max = Rational.Zero;
        foreach (var component in vector)
        {
            var abs = Rational.Abs(component);
            if (abs > max)
            {
                max = abs;
            }
        }
        return max;
    }
}

/// <summary>
/// Abstract Banach space: complete normed vector space
/// Complete normed vector space (the finite-dimensional case is always complete)
/// </summary>
public abstract class BanachSpace<T>
{
    /// <summary>
    /// The norm $\|\cdot\|$ of the space.
    /// </summary>
    public abstract Norm<T> Norm { get; }
    /// <summary>
    /// The zero vector $0$.
    /// </summary>
    public abstract T Zero { get; }

    /// <summary>
    /// Vector addition
    /// </summary>
    public abstract T Add(T x, T y);

    /// <summary>
    /// Scalar multiplication
    /// </summary>
    public abstract T Scale(Rational scalar, T vector);

    /// <summary>
    /// Computes distance between two elements: d(x,y) = ||x - y||
    /// </summary>
    public virtual Rational Distance(T x, T y)
    {
        var difference = Add(x, Scale(Rational.NegativeOne, y));
        return Norm.Compute(difference);
    }

    /// <summary>
    /// Checks if a sequence is Cauchy
    /// Cauchy sequence: $\forall \varepsilon\ \exists N: \|x_m - x_n\| \lt \varepsilon$. Here only a finite list is tested, pairwise against <c>epsilon</c>
    /// </summary>
    public virtual bool IsCauchySequence(IEnumerable<T> sequence, Rational epsilon) =>
        CauchyIndex(sequence.ToList(), epsilon) == 0;

    /// <summary>
    /// Smallest index $N$ such that all pairs $m, n \ge N$ of the finite list satisfy $\|x_m - x_n\| \lt \varepsilon$
    /// (the last index always qualifies, so the result is at most <c>Count - 1</c>; $0$ for an empty list).
    /// For a sequence whose tail is known to stay together this is the index from which the Cauchy condition holds.
    /// </summary>
    public int CauchyIndex(IReadOnlyList<T> sequence, Rational epsilon)
    {
        // scan from the end: N is the first index after the last pair (i, j) that is too far apart
        int n = sequence.Count;
        for (int i = n - 2; i >= 0; i--)
        {
            for (int j = i + 1; j < n; j++)
            {
                if (!IsCloserThan(sequence[i], sequence[j], epsilon))
                {
                    Steps.Add($"Terms {i} and {j} are at distance >= epsilon, so the Cauchy index is {i + 1}");
                    return i + 1;
                }
            }
        }

        return 0;
    }

    /// <summary>Decides $\|x - y\| \lt \varepsilon$; Hilbert spaces compare squares and so avoid the root.</summary>
    protected virtual bool IsCloserThan(T x, T y, Rational epsilon) => Distance(x, y) < epsilon;
}

/// <summary>
/// Finite-dimensional real Banach space (ℝⁿ with p-norm)
/// $\mathbb{R}^n$ with a chosen norm
/// </summary>
public class FiniteRealBanachSpace : BanachSpace<ImmutableArray<Rational>>
{
    /// <summary>
    /// The norm supplied at construction.
    /// </summary>
    public override Norm<ImmutableArray<Rational>> Norm { get; }
    /// <summary>
    /// Zero vector; note that it is created with <c>default</c> entries (see Limitations).
    /// </summary>
    public override ImmutableArray<Rational> Zero { get; }
    /// <summary>
    /// Dimension $n$ of $\mathbb{R}^n$.
    /// </summary>
    public int Dimension { get; }

    /// <summary>
    /// Creates $(\mathbb{R}^n, \|\cdot\|)$ with the given norm.
    /// </summary>
    public FiniteRealBanachSpace(int dimension, Norm<ImmutableArray<Rational>> norm)
    {
        Dimension = dimension;
        Norm = norm;
        Zero = ImmutableArray.CreateRange(Enumerable.Repeat(Rational.Zero, dimension));
    }

    /// <summary>
    /// Component-wise sum $x + y$.
    /// </summary>
    /// <exception cref="ArgumentException">A vector does not have <see cref="Dimension"/> entries.</exception>
    public override ImmutableArray<Rational> Add(ImmutableArray<Rational> x, ImmutableArray<Rational> y)
    {
        if (x.Length != y.Length || x.Length != Dimension)
        {
            throw new ArgumentException("Vector dimensions must match");
        }

        var result = new Rational[Dimension];
        for (int i = 0; i < Dimension; i++)
        {
            result[i] = x[i] + y[i];
        }
        return result.ToImmutableArray();
    }

    /// <summary>
    /// Scalar multiple $\lambda x$.
    /// </summary>
    /// <exception cref="ArgumentException">The vector does not have <see cref="Dimension"/> entries.</exception>
    public override ImmutableArray<Rational> Scale(Rational scalar, ImmutableArray<Rational> vector)
    {
        if (vector.Length != Dimension)
        {
            throw new ArgumentException("Vector dimension must match space dimension");
        }

        var result = new Rational[Dimension];
        for (int i = 0; i < Dimension; i++)
        {
            result[i] = scalar * vector[i];
        }
        return result.ToImmutableArray();
    }

    /// <summary>
    /// Creates a standard basis vector ei (1 in position i, 0 elsewhere)
    /// </summary>
    public ImmutableArray<Rational> StandardBasisVector(int index)
    {
        if (index < 0 || index >= Dimension)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        var result = new Rational[Dimension];
        Array.Fill(result, Rational.Zero);
        result[index] = Rational.One;
        return result.ToImmutableArray();
    }
}

/// <summary>
/// Inner product for Hilbert spaces
/// Inner product axioms: positive definite, linear in the first argument and symmetric
/// </summary>
public abstract class InnerProduct<T>
{
    /// <summary>
    /// Computes inner product ⟨x, y⟩
    /// Must satisfy: ⟨x, x⟩ ≥ 0, ⟨x, x⟩ = 0 ⟺ x = 0, ⟨λx, y⟩ = λ⟨x, y⟩, ⟨x, y⟩ = ⟨y, x⟩*
    /// </summary>
    public abstract Rational Compute(T x, T y);

    /// <summary>
    /// Induced norm: ||x|| = √⟨x, x⟩
    /// </summary>
    public virtual Rational InducedNorm(T x)
    {
        var innerProduct = Compute(x, x);
        if (innerProduct < Rational.Zero)
        {
            throw new InvalidOperationException("Inner product must be non-negative");
        }

        return RationalMath.Sqrt(innerProduct);
    }
}

/// <summary>
/// Standard Euclidean inner product for real vectors
/// ⟨x, y⟩ = Σ xi * yi
/// </summary>
public class EuclideanInnerProduct : InnerProduct<ImmutableArray<Rational>>
{
    /// <summary>
    /// Euclidean inner product $\langle x, y\rangle = \sum_i x_i y_i$; exact.
    /// </summary>
    /// <exception cref="ArgumentException">The vectors have different lengths.</exception>
    public override Rational Compute(ImmutableArray<Rational> x, ImmutableArray<Rational> y)
    {
        if (x.Length != y.Length)
        {
            throw new ArgumentException("Vectors must have same dimension");
        }

        var sum = Rational.Zero;
        for (int i = 0; i < x.Length; i++)
        {
            sum += x[i] * y[i];
        }
        return sum;
    }
}

/// <summary>
/// Hilbert space: complete inner product space
/// Complete inner product space
/// </summary>
public abstract class HilbertSpace<T> : BanachSpace<T>
{
    /// <summary>
    /// The inner product $\langle\cdot,\cdot\rangle$ of the space.
    /// </summary>
    public abstract InnerProduct<T> InnerProduct { get; }

    /// <summary>
    /// Norm induced by inner product
    /// </summary>
    public override Norm<T> Norm => new InducedNorm<T>(InnerProduct);

    /// <summary>
    /// Inner product used for ratios (projections, Gram-Schmidt, Gram matrices). It may differ from
    /// <see cref="InnerProduct"/> by a fixed positive factor (for example $\pi$ for a weight whose moments are rational
    /// multiples of $\pi$), which cancels in every ratio and keeps those computations exact.
    /// </summary>
    protected virtual Rational RatioInner(T x, T y) => InnerProduct.Compute(x, y);

    /// <summary>
    /// Parallelogram law $\|x + y\|^2 + \|x - y\|^2 = 2\|x\|^2 + 2\|y\|^2$, checked exactly with inner products
    /// (no square roots). It characterises the norms that come from an inner product.
    /// </summary>
    public virtual bool VerifyParallelogramLaw(T x, T y)
    {
        var sum = Add(x, y);
        var diff = Add(x, Scale(Rational.NegativeOne, y));
        var left = RatioInner(sum, sum) + RatioInner(diff, diff);
        var right = 2 * (RatioInner(x, x) + RatioInner(y, y));
        return left == right;
    }

    /// <summary>
    /// Cauchy-Schwarz inequality $|\langle x, y\rangle| \le \|x\|\,\|y\|$, checked exactly in the squared form
    /// $\langle x, y\rangle^2 \le \langle x, x\rangle\langle y, y\rangle$.
    /// </summary>
    public virtual bool VerifyCauchySchwarz(T x, T y)
    {
        var xy = RatioInner(x, y);
        return xy * xy <= RatioInner(x, x) * RatioInner(y, y);
    }

    /// <inheritdoc/>
    protected override bool IsCloserThan(T x, T y, Rational epsilon)
    {
        var d = Add(x, Scale(Rational.NegativeOne, y));
        return InnerProduct.Compute(d, d) < epsilon * epsilon;
    }

    /// <summary>
    /// Orthogonal projection of $u$ onto the line through $v$: $\operatorname{proj}_v(u) = \frac{\langle u, v\rangle}{\langle v, v\rangle}\,v$; exact.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="v"/> is the zero vector.</exception>
    public T Project(T u, T v)
    {
        var denominator = RatioInner(v, v);
        if (denominator.IsZero)
        {
            throw new ArgumentException("Cannot project onto zero vector");
        }

        return Scale(RatioInner(u, v) / denominator, v);
    }

    /// <summary>
    /// Gram-Schmidt orthogonalisation without normalisation: $u_j = v_j - \sum_{k&lt;j} \frac{\langle v_j, u_k\rangle}{\langle u_k, u_k\rangle} u_k$.
    /// Every entry is exact. Linearly dependent vectors are skipped.
    /// </summary>
    public ImmutableArray<T> GramSchmidtOrthogonal(IEnumerable<T> vectors)
    {
        var orthogonal = new List<T>();
        foreach (var vector in vectors)
        {
            var u = vector;
            foreach (var basis in orthogonal)
            {
                u = Add(u, Scale(Rational.NegativeOne, Project(vector, basis)));
            }

            if (RatioInner(u, u) > Rational.Zero)
            {
                orthogonal.Add(u);
                Steps.Add($"Gram-Schmidt: u{orthogonal.Count} = {u}", rule: "Gram-Schmidt");
            }
            else
            {
                Steps.Add($"Gram-Schmidt: {vector} depends linearly on the previous vectors and is skipped");
            }
        }
        return [.. orthogonal];
    }

    /// <summary>
    /// Gram-Schmidt orthonormalisation: the orthogonal vectors of <see cref="GramSchmidtOrthogonal"/> divided by their norms
    /// (exact when the squared norms are rational squares, otherwise accurate to <see cref="RationalMath.DefaultDigits"/> digits).
    /// </summary>
    public ImmutableArray<T> GramSchmidt(IEnumerable<T> vectors)
    {
        var result = ImmutableArray.CreateBuilder<T>();
        foreach (var u in GramSchmidtOrthogonal(vectors))
        {
            result.Add(Scale(Rational.One / Norm.Compute(u), u));
        }

        return result.ToImmutable();
    }

    /// <summary>
    /// Gram matrix $G_{ij} = \langle v_i, v_j\rangle$ of the vectors (symmetric; positive definite exactly when the vectors
    /// are linearly independent), computed with <see cref="RatioInner"/>; exact.
    /// </summary>
    public ImmutableArray<ImmutableArray<Rational>> GramMatrix(IReadOnlyList<T> vectors)
    {
        var rows = ImmutableArray.CreateBuilder<ImmutableArray<Rational>>(vectors.Count);
        for (int i = 0; i < vectors.Count; i++)
        {
            rows.Add([.. Enumerable.Range(0, vectors.Count).Select(j => RatioInner(vectors[i], vectors[j]))]);
        }

        return rows.MoveToImmutable();
    }

    /// <summary>
    /// Orthogonal projection of $u$ onto the span of linearly independent vectors $v_1, \dots, v_m$ (best approximation):
    /// the coefficients solve the normal equations $\sum_j \langle v_j, v_i\rangle c_j = \langle u, v_i\rangle$, so the residual
    /// $u - \sum_j c_j v_j$ is orthogonal to every $v_i$ and has the smallest norm. Exact (Gauss elimination over $\mathbb{Q}$).
    /// </summary>
    /// <exception cref="ArgumentException">The vectors are linearly dependent (singular Gram matrix).</exception>
    public ProjectionResult<T> ProjectOntoSpan(T u, IReadOnlyList<T> basis)
    {
        int m = basis.Count;
        var g = new Rational[m, m];
        var b = new Rational[m];
        for (int i = 0; i < m; i++)
        {
            b[i] = RatioInner(u, basis[i]);
            for (int j = 0; j < m; j++)
            {
                g[i, j] = RatioInner(basis[j], basis[i]);
            }
        }
        Steps.AddFormula($"Normal equations with the Gram matrix (m = {m})",
            @"\sum_j \langle v_j, v_i\rangle\,c_j = \langle u, v_i\rangle", "normal equations");
        var c = ExactLinearSolver.Solve(g, b)
            ?? throw new ArgumentException("The vectors are linearly dependent (singular Gram matrix).", nameof(basis));
        var p = Zero;
        for (int j = 0; j < m; j++)
        {
            p = Add(p, Scale(c[j], basis[j]));
        }

        var residual = Add(u, Scale(Rational.NegativeOne, p));
        var residualSquared = InnerProduct.Compute(residual, residual);
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Coefficients", string.Join(@",\; ", c.Select((x, j) => $"c_{{{j + 1}}} = {LatexFormatter.Format(x)}")));
            Steps.AddValue("Squared distance to the subspace", @"\|u - Pu\|^2", residualSquared);
        }
        return new ProjectionResult<T>([.. c], p, residual, residualSquared);
    }

    /// <summary>
    /// Fourier coefficients $c_k = \langle u, e_k\rangle / \langle e_k, e_k\rangle$ of $u$ with respect to an orthogonal
    /// system $e_1, e_2, \dots$ (the coordinates of the projection onto its span); exact.
    /// </summary>
    /// <exception cref="ArgumentException">The system contains the zero vector.</exception>
    public ImmutableArray<Rational> FourierCoefficients(T u, IReadOnlyList<T> orthogonalSystem)
    {
        var result = ImmutableArray.CreateBuilder<Rational>(orthogonalSystem.Count);
        for (int k = 0; k < orthogonalSystem.Count; k++)
        {
            var ee = RatioInner(orthogonalSystem[k], orthogonalSystem[k]);
            if (ee.IsZero)
            {
                throw new ArgumentException("An orthogonal system cannot contain the zero vector.", nameof(orthogonalSystem));
            }

            var c = RatioInner(u, orthogonalSystem[k]) / ee;
            Steps.AddValue($"Fourier coefficient {k + 1}", $"c_{{{k + 1}}}", c);
            result.Add(c);
        }
        return result.MoveToImmutable();
    }

    /// <summary>
    /// Gap in Bessel's inequality $\sum_k c_k^2 \langle e_k, e_k\rangle \le \langle u, u\rangle$ for the Fourier coefficients
    /// of an orthogonal system: returns $\langle u, u\rangle - \sum_k c_k^2\langle e_k, e_k\rangle \ge 0$, which is zero
    /// exactly when $u$ lies in the span (Parseval's identity). Measured with <see cref="RatioInner"/>.
    /// </summary>
    public Rational BesselGap(T u, IReadOnlyList<T> orthogonalSystem)
    {
        var c = FourierCoefficients(u, orthogonalSystem);
        var sum = Rational.Zero;
        for (int k = 0; k < c.Length; k++)
        {
            sum += c[k] * c[k] * RatioInner(orthogonalSystem[k], orthogonalSystem[k]);
        }

        return RatioInner(u, u) - sum;
    }
}

/// <summary>
/// Result of <see cref="HilbertSpace{T}.ProjectOntoSpan"/>: coefficients $c_j$ of the best approximation
/// $Pu = \sum_j c_j v_j$, the projection itself, the residual $u - Pu$ (orthogonal to the subspace) and $\|u - Pu\|^2$.
/// </summary>
/// <param name="Coefficients">The coefficients $c_j$.</param>
/// <param name="Projection">$Pu$.</param>
/// <param name="Residual">$u - Pu$.</param>
/// <param name="ResidualNormSquared">$\|u - Pu\|^2$ with the inner product of the space.</param>
public sealed partial record ProjectionResult<T>(ImmutableArray<Rational> Coefficients, T Projection, T Residual, Rational ResidualNormSquared);

/// <summary>Exact Gauss-Jordan elimination over $\mathbb{Q}$.</summary>
internal static class ExactLinearSolver
{
    /// <summary>Solves $Ax = b$; <c>null</c> when $A$ is singular.</summary>
    public static Rational[]? Solve(Rational[,] a, Rational[] b)
    {
        int n = b.Length;
        var m = (Rational[,])a.Clone();
        var r = (Rational[])b.Clone();
        for (int col = 0; col < n; col++)
        {
            int pivot = -1;
            for (int i = col; i < n; i++)
            {
                if (!m[i, col].IsZero) { pivot = i; break; }
            }

            if (pivot < 0)
            {
                return null;
            }

            if (pivot != col)
            {
                for (int j = 0; j < n; j++)
                {
                    (m[col, j], m[pivot, j]) = (m[pivot, j], m[col, j]);
                }

                (r[col], r[pivot]) = (r[pivot], r[col]);
            }
            for (int i = 0; i < n; i++)
            {
                if (i == col || m[i, col].IsZero)
                {
                    continue;
                }

                var f = m[i, col] / m[col, col];
                for (int j = col; j < n; j++)
                {
                    m[i, j] -= f * m[col, j];
                }

                r[i] -= f * r[col];
            }
        }
        var x = new Rational[n];
        for (int i = 0; i < n; i++)
        {
            x[i] = r[i] / m[i, i];
        }

        return x;
    }
}

/// <summary>
/// Norm induced by an inner product
/// </summary>
internal class InducedNorm<T> : Norm<T>
{
    private readonly InnerProduct<T> _innerProduct;

    /// <summary>
    /// Creates the norm $\|x\| = \sqrt{\langle x, x\rangle}$ of <paramref name="innerProduct"/>.
    /// </summary>
    public InducedNorm(InnerProduct<T> innerProduct)
    {
        _innerProduct = innerProduct;
    }

    /// <summary>
    /// The induced norm of <paramref name="element"/>; needs a square root (see Limitations).
    /// </summary>
    public override Rational Compute(T element)
    {
        return _innerProduct.InducedNorm(element);
    }
}

/// <summary>
/// Finite-dimensional real Hilbert space (ℝⁿ with Euclidean inner product)
/// $\mathbb{R}^n$ with the Euclidean inner product
/// </summary>
public class FiniteRealHilbertSpace : HilbertSpace<ImmutableArray<Rational>>
{
    /// <summary>
    /// The Euclidean inner product.
    /// </summary>
    public override InnerProduct<ImmutableArray<Rational>> InnerProduct { get; }
    /// <summary>
    /// Zero vector; note that it is created with <c>default</c> entries (see Limitations).
    /// </summary>
    public override ImmutableArray<Rational> Zero { get; }
    /// <summary>
    /// Dimension $n$ of $\mathbb{R}^n$.
    /// </summary>
    public int Dimension { get; }

    /// <summary>
    /// Creates $\mathbb{R}^n$ with the Euclidean inner product.
    /// </summary>
    public FiniteRealHilbertSpace(int dimension)
    {
        Dimension = dimension;
        InnerProduct = new EuclideanInnerProduct();
        Zero = ImmutableArray.CreateRange(Enumerable.Repeat(Rational.Zero, dimension));
    }

    /// <summary>
    /// Component-wise sum $x + y$.
    /// </summary>
    /// <exception cref="ArgumentException">A vector does not have <see cref="Dimension"/> entries.</exception>
    public override ImmutableArray<Rational> Add(ImmutableArray<Rational> x, ImmutableArray<Rational> y)
    {
        if (x.Length != y.Length || x.Length != Dimension)
        {
            throw new ArgumentException("Vector dimensions must match");
        }

        var result = new Rational[Dimension];
        for (int i = 0; i < Dimension; i++)
        {
            result[i] = x[i] + y[i];
        }
        return result.ToImmutableArray();
    }

    /// <summary>
    /// Scalar multiple $\lambda x$.
    /// </summary>
    /// <exception cref="ArgumentException">The vector does not have <see cref="Dimension"/> entries.</exception>
    public override ImmutableArray<Rational> Scale(Rational scalar, ImmutableArray<Rational> vector)
    {
        if (vector.Length != Dimension)
        {
            throw new ArgumentException("Vector dimension must match space dimension");
        }

        var result = new Rational[Dimension];
        for (int i = 0; i < Dimension; i++)
        {
            result[i] = scalar * vector[i];
        }
        return result.ToImmutableArray();
    }
}

/// <summary>
/// Linear functional: continuous linear map from Banach space to ℝ
/// Bounded linear functional $f: X \to \mathbb{R}$
/// </summary>
public abstract class LinearFunctional<T>
{
    /// <summary>
    /// Applies the functional to an element
    /// </summary>
    public abstract Rational Apply(T element);

    /// <summary>
    /// Norm of the functional: ||f|| = sup{|f(x)| : ||x|| ≤ 1}
    /// Operator norm
    /// </summary>
    public abstract Rational OperatorNorm { get; }

    /// <summary>
    /// Checks linearity $f(\alpha x + \beta y) = \alpha f(x) + \beta f(y)$ exactly for the given elements.
    /// </summary>
    public virtual bool VerifyLinearity(T x, T y, Rational alpha, Rational beta,
        Func<T, T, T> add, Func<Rational, T, T> scale)
    {
        var leftSide = Apply(add(scale(alpha, x), scale(beta, y)));
        var rightSide = alpha * Apply(x) + beta * Apply(y);

        return leftSide == rightSide;
    }
}

/// <summary>
/// Coordinate functional: extracts i-th coordinate from vector
/// Example of bounded linear functional
/// </summary>
public class CoordinateFunctional : LinearFunctional<ImmutableArray<Rational>>
{
    /// <summary>
    /// Zero-based coordinate index $i$.
    /// </summary>
    public int Index { get; }

    /// <summary>
    /// Creates the functional $e_i^*(x) = x_i$.
    /// </summary>
    public CoordinateFunctional(int index)
    {
        Index = index;
    }

    /// <summary>
    /// Returns the coordinate $x_i$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The index is outside the vector.</exception>
    public override Rational Apply(ImmutableArray<Rational> element)
    {
        if (Index < 0 || Index >= element.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(Index));
        }

        return element[Index];
    }

    /// <summary>
    /// Operator norm $\|e_i^*\| = 1$.
    /// </summary>
    public override Rational OperatorNorm => Rational.One; // ||ei*|| = 1 for coordinate functionals
}

/// <summary>
/// Riesz representation theorem implementation
/// Riesz representation theorem: every bounded linear functional on a Hilbert space
/// can be represented as inner product with fixed element
/// </summary>
public class RieszFunctional : LinearFunctional<ImmutableArray<Rational>>
{
    /// <summary>
    /// The element $a$ with $f(x) = \langle x, a\rangle$ (Riesz representation).
    /// </summary>
    public ImmutableArray<Rational> RepresentingElement { get; }
    private readonly InnerProduct<ImmutableArray<Rational>> _innerProduct;
    private readonly Norm<ImmutableArray<Rational>> _norm;

    /// <summary>
    /// Creates $f(x) = \langle x, a\rangle$ for the representing element $a$; <paramref name="norm"/> is used for <see cref="OperatorNorm"/> and should be the norm induced by <paramref name="innerProduct"/>.
    /// </summary>
    public RieszFunctional(ImmutableArray<Rational> representingElement,
        InnerProduct<ImmutableArray<Rational>> innerProduct,
        Norm<ImmutableArray<Rational>> norm)
    {
        RepresentingElement = representingElement;
        _innerProduct = innerProduct;
        _norm = norm;
    }

    /// <summary>
    /// Returns $\langle x, a\rangle$.
    /// </summary>
    public override Rational Apply(ImmutableArray<Rational> element)
    {
        return _innerProduct.Compute(element, RepresentingElement);
    }

    /// <summary>
    /// Operator norm $\|f\| = \|a\|$, computed with the supplied norm.
    /// </summary>
    public override Rational OperatorNorm => _norm.Compute(RepresentingElement);
}
