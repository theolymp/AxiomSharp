using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.FunctionalAnalysis;

/// <summary>One eigenvalue $\lambda \in \mathbb{C}$ of a normal matrix with its eigenspace.</summary>
/// <param name="Value">$\lambda$ in closed form where one exists, otherwise the rational approximation.</param>
/// <param name="Exact">$\lambda$ as an element of $\mathbb{Q}(\sqrt d, i)$, or <c>null</c>.</param>
/// <param name="Approximation">Gaussian rational approximation of $\lambda$ (exact if <paramref name="Exact"/> is Gaussian rational).</param>
/// <param name="ErrorBound">$|\lambda - \text{Approximation}| \le$ bound.</param>
/// <param name="Multiplicity">Algebraic $=$ geometric multiplicity $= \operatorname{tr}P_\lambda$ (a normal matrix is diagonalisable).</param>
/// <param name="MinimalPolynomial">The irreducible factor $f \in \mathbb{Q}[x]$ of $\chi_A\overline{\chi_A}$ with $f(\lambda) = 0$.</param>
/// <param name="Field">$K = \mathbb{Q}[x]/(f) = \mathbb{Q}(\theta)$; $\lambda$ is the image of $\theta$.</param>
/// <param name="FieldProjection">$P_\theta = q(A)/M'(\theta)$ with entries $a + ib$, $a, b \in K$ (exact; rows).</param>
/// <param name="Eigenvectors">An orthogonal basis of the eigenspace: exact over $\mathbb{Q}(\sqrt d, i)$ if <paramref name="Exact"/> is set,
/// otherwise rounded to <c>context.Digits</c> decimals.</param>
/// <param name="Projection">The orthogonal projection $P_\lambda$ onto the eigenspace (exact or rounded like <paramref name="Eigenvectors"/>).</param>
public sealed partial record NormalEigenvalue(
    Expression Value, AlgebraicNumber? Exact, ComplexOf<Rational> Approximation, Rational ErrorBound, int Multiplicity,
    ImmutableArray<Rational> MinimalPolynomial, NumberField Field,
    ImmutableArray<ImmutableArray<ComplexFieldElement>> FieldProjection,
    ImmutableArray<ImmutableArray<AlgebraicNumber>> Eigenvectors,
    ImmutableArray<ImmutableArray<AlgebraicNumber>> Projection)
{
    /// <summary><c>true</c> if $\lambda$, its eigenvectors and $P_\lambda$ are exact elements of $\mathbb{Q}(\sqrt d, i)$.</summary>
    public bool IsExact => Exact is not null;
}

/// <summary>
/// Unitary diagonalisation $A = \sum_\lambda \lambda P_\lambda = U D U^*$ of a normal matrix: complex eigenvalues, mutually orthogonal
/// eigenspaces and orthogonal projections $P_\lambda = P_\lambda^* = P_\lambda^2$ with $\sum_\lambda P_\lambda = I$.
/// </summary>
/// <param name="CharacteristicPolynomial">$\chi_A(\lambda) = \det(\lambda I - A)$ over $\mathbb{Q}(i)$, ascending.</param>
/// <param name="AnnihilatingPolynomial">$M \in \mathbb{Q}[x]$, the product of the distinct irreducible factors of $\chi_A\overline{\chi_A}$; $M(A) = 0$.</param>
/// <param name="Eigenvalues">The distinct eigenvalues, sorted by real and then imaginary part.</param>
public sealed partial record NormalSpectralDecomposition(
    ImmutableArray<ComplexOf<Rational>> CharacteristicPolynomial, ImmutableArray<Rational> AnnihilatingPolynomial, ImmutableArray<NormalEigenvalue> Eigenvalues)
{
    /// <summary><c>true</c> if all eigenvalues are exact.</summary>
    public bool IsExact => Eigenvalues.All(e => e.IsExact);

    /// <summary>
    /// $\sum_\lambda \lambda^k P_\lambda$, exact over $\mathbb{Q}(i)$: all roots $\rho$ of one factor $f$ together contribute the entrywise field trace
    /// $\operatorname{Tr}_{K/\mathbb{Q}}(\theta^k a) + i\operatorname{Tr}_{K/\mathbb{Q}}(\theta^k b)$ of $\theta^k P_\theta = \theta^k(a + ib)$ (roots of $f$ that are no
    /// eigenvalue have $P_\rho = 0$). $k = 0$ gives $I$, $k = 1$ gives $A$, and $k$ gives $A^k$.
    /// </summary>
    public ImmutableArray<ImmutableArray<ComplexOf<Rational>>> Reconstruct(int power = 1)
    {
        if (power < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(power));
        }

        int n = Eigenvalues.Length == 0 ? 0 : Eigenvalues[0].FieldProjection.Length;
        var sum = new ComplexOf<Rational>[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                sum[i, j] = ComplexOf<Rational>.Zero;
            }
        }

        foreach (var group in Eigenvalues.GroupBy(e => e.Field))
        {
            var e = group.First();
            var t = e.Field.Generator.Pow(power);
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    var p = e.FieldProjection[i][j];
                    sum[i, j] += new ComplexOf<Rational>(HermitianSpectralDecomposition.Trace(t * p.Real), HermitianSpectralDecomposition.Trace(t * p.Imaginary));
                }
            }
        }
        return [.. Enumerable.Range(0, n).Select(i => Enumerable.Range(0, n).Select(j => sum[i, j]).ToImmutableArray())];
    }
}

public sealed partial class ComplexMatrixOperator
{
    /// <summary>
    /// Spectral theorem for a <em>normal</em> matrix ($AA^* = A^*A$): $A$ is unitarily diagonalisable with complex eigenvalues.
    /// </summary>
    /// <remarks>
    /// <para>$\chi_A$ has coefficients in $\mathbb{Q}(i)$; $N = \chi_A\overline{\chi_A}$ equals its own conjugate and so lies in $\mathbb{Q}[x]$. It is factored
    /// over $\mathbb{Q}$, and $M = \prod f$ over its distinct irreducible factors is square-free with $M(\lambda) = 0$ for every eigenvalue; as
    /// $A$ is diagonalisable, $M(A) = 0$. For a factor $f$ with root $\theta$ in $K = \mathbb{Q}[x]/(f)$ put $q(x) = M(x)/(x - \theta)$ and
    /// $$ P_\theta = \frac{q(A)}{M'(\theta)} , $$
    /// with entries $a + ib$, $a, b \in K$ ($i$ is kept as a separate symbol, so only $M'(\theta) \in K$ is inverted). For a concrete root
    /// $\rho$ of $f$ the image $P_\rho$ under $\theta \mapsto \rho$ is the orthogonal projection onto $\ker(A - \rho I)$, and $P_\rho = 0$ if
    /// $\rho$ is a root of $\overline{\chi_A}$ only. So the eigenvalues are the roots with $\operatorname{tr}P_\rho &gt; 0$, the trace being the
    /// multiplicity. Gram–Schmidt on the columns of $P_\rho$ gives an orthogonal eigenbasis; normalised, it forms the unitary $U$.</para>
    /// <para>Exact when $\rho \in \mathbb{Q}(\sqrt d, i)$; otherwise $P_\rho$ and the eigenvectors are evaluated at a certified approximation of
    /// $\rho$ and rounded to <c>context.Digits</c> decimals, while <see cref="NormalSpectralDecomposition.Reconstruct"/> stays exact.</para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">The matrix is not normal.</exception>
    /// <exception cref="NotSupportedException">A factor could not be proven irreducible (only for very large coefficients).</exception>
    public NormalSpectralDecomposition NormalSpectralDecomposition(EvaluationContext? context = null)
    {
        if (!IsNormal)
        {
            throw new InvalidOperationException("The spectral theorem needs a normal matrix (A A* = A* A).");
        }

        var ctx = context ?? EvaluationContext.Empty;
        int n = Rows;
        var chi = CharacteristicPolynomial();
        // N = chi * conj(chi): real, hence rational
        var norm = new Rational[2 * n + 1];
        Array.Fill(norm, Rational.Zero);
        for (int a = 0; a <= n; a++)
        {
            for (int b = 0; b <= n; b++)
            {
                norm[a + b] += (chi[a] * chi[b].Conjugate()).Re;
            }
        }

        Steps.Add("N = chi * conj(chi) has rational coefficients; factor it over Q", rule: "characteristic polynomial");
        var factorization = PolynomialRoots.Factor(norm);
        if (factorization.Factors.Any(f => !f.IsIrreducible))
        {
            throw new NotSupportedException("A factor of chi * conj(chi) could not be proven irreducible.");
        }

        var minimal = new[] { Rational.One };
        foreach (var f in factorization.Factors)
        {
            minimal = PolyMul(minimal, [.. f.Factor.Coefficients]);
        }

        Steps.Add($"Annihilating polynomial M: product of the {factorization.Factors.Count} distinct irreducible factors (A is diagonalisable)", rule: "spectral theorem");

        int dm = minimal.Length - 1;
        var powers = new List<ComplexOf<Rational>[,]> { Identity(n) };
        for (int k = 1; k < dm; k++)
        {
            powers.Add(Mul(powers[^1], _a));
        }

        var list = new List<NormalEigenvalue>();
        foreach (var factor in factorization.Factors)
        {
            var k = new NumberField(factor.Factor.Coefficients);
            var p = FieldProjection(k, minimal, powers, n);
            Steps.Add($"Projection P = q(A)/M'(θ) for a degree-{factor.Degree} factor (exact over Q(θ) with i)", rule: "spectral projection");
            var fieldProjection = p.Select(r => r.ToImmutableArray()).ToImmutableArray();
            var traceField = p.Select((r, i) => r[i]).Aggregate((x, y) => x + y);
            foreach (var root in PolynomialRoots.RootsOfFactor(factor, ctx))
            {
                ImmutableArray<ImmutableArray<AlgebraicNumber>> vectors, projection;
                int multiplicity;
                if (root.Exact is { } z)
                {
                    var tr = traceField.Evaluate(z);
                    multiplicity = tr.IsRational ? (int)tr.A.Numerator / (int)tr.A.Denominator : 0;
                    if (multiplicity == 0)
                    {
                        continue;
                    }

                    var pz = p.Select(r => r.Select(x => x.Evaluate(z)).ToArray()).ToArray();
                    projection = [.. pz.Select(r => r.ToImmutableArray())];
                    vectors = ExactOrthogonalBasis(pz, multiplicity);
                }
                else
                {
                    var rho = root.Approximation;
                    var tr = EvaluateAt(traceField, rho);
                    multiplicity = (int)Rational.Round(tr.Re).Numerator;
                    if (multiplicity == 0)
                    {
                        continue;
                    }

                    var pz = p.Select(r => r.Select(x => RoundGaussian(EvaluateAt(x, rho), ctx.Digits)).ToArray()).ToArray();
                    projection = [.. pz.Select(r => r.Select(AlgebraicNumber.Of).ToImmutableArray())];
                    vectors = RoundedOrthogonalBasis(pz, multiplicity, ctx.Digits);
                }
                Steps.Add($"Eigenvalue {root.Value} with multiplicity {multiplicity} = tr P", rule: "spectral theorem");
                list.Add(new NormalEigenvalue(root.Value, root.Exact, root.Approximation, root.ErrorBound, multiplicity,
                    factor.Factor.Coefficients, k, fieldProjection, vectors, projection));
            }
        }
        list.Sort((x, y) =>
        {
            var c = x.Approximation.Re.CompareTo(y.Approximation.Re);
            return c != 0 ? c : x.Approximation.Im.CompareTo(y.Approximation.Im);
        });
        if (list.Sum(e => e.Multiplicity) != n)
        {
            throw new InvalidOperationException("The eigenvalue multiplicities do not add up to the dimension (increase context.Digits).");
        }

        return new NormalSpectralDecomposition(chi, [.. minimal], [.. list]);
    }

    private static ComplexFieldElement[][] FieldProjection(NumberField k, Rational[] minimal, List<ComplexOf<Rational>[,]> powers, int n)
    {
        int dm = minimal.Length - 1;
        var theta = k.Generator;
        var q = new NumberFieldElement[dm];
        q[dm - 1] = k.FromRational(minimal[dm]);
        for (int j = dm - 1; j >= 1; j--)
        {
            q[j - 1] = k.FromRational(minimal[j]) + theta * q[j];
        }

        var derivative = k.Zero;
        for (int j = dm; j >= 1; j--)
        {
            derivative = derivative * theta + k.FromRational(j * minimal[j]);
        }

        var scale = derivative.Reciprocal();
        var p = new ComplexFieldElement[n][];
        for (int i = 0; i < n; i++)
        {
            p[i] = new ComplexFieldElement[n];
            for (int j = 0; j < n; j++)
            {
                var re = k.Zero;
                var im = k.Zero;
                for (int t = 0; t < dm; t++)
                {
                    var z = powers[t][i, j];
                    if (!z.Re.IsZero)
                    {
                        re += z.Re * q[t];
                    }

                    if (!z.Im.IsZero)
                    {
                        im += z.Im * q[t];
                    }
                }
                p[i][j] = new ComplexFieldElement(re * scale, im * scale);
            }
        }
        return p;
    }

    /// <summary>$a(\rho) + i\,b(\rho)$ for a complex approximation $\rho$ (here $\theta \mapsto \rho$ and $i$ stays $i$).</summary>
    private static ComplexOf<Rational> EvaluateAt(ComplexFieldElement x, ComplexOf<Rational> rho) => x.Real.Evaluate(rho) + ComplexOf<Rational>.I * x.Imaginary.Evaluate(rho);

    private static ComplexOf<Rational> RoundGaussian(ComplexOf<Rational> z, int digits) => new(RationalMath.Round(z.Re, digits), RationalMath.Round(z.Im, digits));

    private static ImmutableArray<ImmutableArray<AlgebraicNumber>> ExactOrthogonalBasis(AlgebraicNumber[][] p, int count)
    {
        int n = p.Length;
        var basis = new List<AlgebraicNumber[]>();
        for (int j = 0; j < n && basis.Count < count; j++)
        {
            var w = Enumerable.Range(0, n).Select(i => p[i][j]).ToArray();
            foreach (var u in basis)
            {
                var c = Inner(w, u) / Inner(u, u);
                for (int i = 0; i < n; i++)
                {
                    w[i] -= c * u[i];
                }
            }
            if (w.Any(z => !z.IsZero))
            {
                basis.Add(w);
            }
        }
        return [.. basis.Select(v => v.ToImmutableArray())];
    }

    private static AlgebraicNumber Inner(AlgebraicNumber[] x, AlgebraicNumber[] y)
    {
        var s = AlgebraicNumber.Zero;
        for (int i = 0; i < x.Length; i++)
        {
            s += x[i] * y[i].Conjugate();
        }

        return s;
    }

    private static ImmutableArray<ImmutableArray<AlgebraicNumber>> RoundedOrthogonalBasis(ComplexOf<Rational>[][] p, int count, int digits)
    {
        int n = p.Length;
        var tolerance = new Rational(1, System.Numerics.BigInteger.Pow(10, Math.Max(2, digits / 2)));
        // columns by decreasing norm, Gram-Schmidt, residuals below the tolerance are dependent
        var columns = Enumerable.Range(0, n).Select(j => Enumerable.Range(0, n).Select(i => p[i][j]).ToArray())
            .OrderByDescending(c => c.Aggregate(Rational.Zero, (s, z) => s + (z * z.Conjugate()).Re)).ToList();
        var basis = new List<ComplexOf<Rational>[]>();
        foreach (var col in columns)
        {
            if (basis.Count == count)
            {
                break;
            }

            var w = (ComplexOf<Rational>[])col.Clone();
            foreach (var u in basis)
            {
                var c = InnerC(w, u) / InnerC(u, u);
                for (int i = 0; i < n; i++)
                {
                    w[i] = RoundGaussian(w[i] - c * u[i], digits);
                }
            }
            if (InnerC(w, w).Re > tolerance * tolerance)
            {
                basis.Add(w);
            }
        }
        return [.. basis.Select(v => v.Select(AlgebraicNumber.Of).ToImmutableArray())];
    }

    private static ComplexOf<Rational> InnerC(ComplexOf<Rational>[] x, ComplexOf<Rational>[] y)
    {
        var s = ComplexOf<Rational>.Zero;
        for (int i = 0; i < x.Length; i++)
        {
            s += x[i] * y[i].Conjugate();
        }

        return s;
    }
}
