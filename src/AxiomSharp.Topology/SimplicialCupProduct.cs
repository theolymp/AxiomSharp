using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Topology;

/// <summary>
/// The cup product $H^k(K;F) \times H^l(K;F) \to H^{k+l}(K;F)$ over the field $F = \mathbb{Q}$ or $F = \mathbb{Z}/p$, with the
/// bases of representative cocycles it is expressed in.
/// </summary>
/// <param name="K">Degree $k$ of the first factor.</param>
/// <param name="L">Degree $l$ of the second factor.</param>
/// <param name="Modulus">The prime $p$, or <c>null</c> for $\mathbb{Q}$.</param>
/// <param name="BasisK">Representative cocycles of a basis of $H^k$ (values on the $k$-simplices in the order of <c>Simplices(k)</c>).</param>
/// <param name="BasisL">Representative cocycles of a basis of $H^l$.</param>
/// <param name="BasisKL">Representative cocycles of a basis of $H^{k+l}$.</param>
/// <param name="Coefficients"><c>Coefficients[i, j, m]</c> is the coefficient of the $m$-th basis class of $H^{k+l}$ in
/// $e_i \smile f_j$.</param>
public sealed partial record CupProductTable(
    int K, int L, int? Modulus,
    IReadOnlyList<Rational[]> BasisK, IReadOnlyList<Rational[]> BasisL, IReadOnlyList<Rational[]> BasisKL,
    Rational[,,] Coefficients)
{
    /// <summary>True if every product vanishes in cohomology.</summary>
    public bool IsTrivial
    {
        get
        {
            foreach (var c in Coefficients)
            {
                if (!c.IsZero)
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// Coordinates of $a \smile b$ in the basis of $H^{k+l}$ for classes given by their coordinates in the bases of $H^k$ and
    /// $H^l$ (bilinear extension of the table).
    /// </summary>
    public Rational[] Multiply(IReadOnlyList<Rational> a, IReadOnlyList<Rational> b)
    {
        if (a.Count != BasisK.Count || b.Count != BasisL.Count)
        {
            throw new ArgumentException("Coordinates must match the bases.");
        }

        var r = new Rational[BasisKL.Count];
        for (var m = 0; m < r.Length; m++)
        {
            var s = Rational.Zero;
            for (var i = 0; i < a.Count; i++)
            {
                for (var j = 0; j < b.Count; j++)
                {
                    s += a[i] * b[j] * Coefficients[i, j, m];
                }
            }

            r[m] = SimplicialCupProduct.Reduce(s, Modulus);
        }
        return r;
    }
}

/// <summary>Linear algebra over $\mathbb{Q}$ or $\mathbb{Z}/p$ for the cohomology ring.</summary>
internal static class SimplicialCupProduct
{
    public static Rational Reduce(Rational x, int? p)
    {
        if (p is not { } m)
        {
            return x;
        }

        var mod = new BigInteger(m);
        var n = ((x.Numerator % mod) + mod) % mod;
        var d = ((x.Denominator % mod) + mod) % mod;
        if (d.IsZero)
        {
            throw new ArithmeticException($"The denominator is divisible by {m}.");
        }

        return new Rational(n * BigInteger.ModPow(d, mod - 2, mod) % mod);
    }

    /// <summary>Reduced row echelon form in place; returns the pivot columns.</summary>
    public static List<int> RowReduce(Rational[,] a, int? p)
    {
        int rows = a.GetLength(0), cols = a.GetLength(1);
        var pivots = new List<int>();
        var r = 0;
        for (var c = 0; c < cols && r < rows; c++)
        {
            var piv = -1;
            for (var i = r; i < rows; i++)
            {
                if (!a[i, c].IsZero) { piv = i; break; }
            }

            if (piv < 0)
            {
                continue;
            }

            for (var j = 0; j < cols; j++)
            {
                (a[r, j], a[piv, j]) = (a[piv, j], a[r, j]);
            }

            var inv = Reduce(Rational.One / a[r, c], p);
            for (var j = 0; j < cols; j++)
            {
                a[r, j] = Reduce(a[r, j] * inv, p);
            }

            for (var i = 0; i < rows; i++)
            {
                if (i == r || a[i, c].IsZero)
                {
                    continue;
                }

                var f = a[i, c];
                for (var j = 0; j < cols; j++)
                {
                    a[i, j] = Reduce(a[i, j] - f * a[r, j], p);
                }
            }
            pivots.Add(c);
            r++;
        }
        return pivots;
    }

    /// <summary>A basis of the null space $\{x : Ax = 0\}$.</summary>
    public static List<Rational[]> NullSpace(Rational[,] matrix, int? p)
    {
        var a = (Rational[,])matrix.Clone();
        var cols = a.GetLength(1);
        var pivots = RowReduce(a, p);
        var basis = new List<Rational[]>();
        for (var free = 0; free < cols; free++)
        {
            if (pivots.Contains(free))
            {
                continue;
            }

            var v = Enumerable.Repeat(Rational.Zero, cols).ToArray();
            v[free] = Rational.One;
            for (var r = 0; r < pivots.Count; r++)
            {
                v[pivots[r]] = Reduce(-a[r, free], p);
            }

            basis.Add(v);
        }
        return basis;
    }

    /// <summary>Rank of the vectors (as columns).</summary>
    public static int Rank(IReadOnlyList<Rational[]> vectors, int length, int? p)
    {
        if (vectors.Count == 0)
        {
            return 0;
        }

        var a = new Rational[length, vectors.Count];
        for (var j = 0; j < vectors.Count; j++)
        {
            for (var i = 0; i < length; i++)
            {
                a[i, j] = vectors[j][i];
            }
        }

        return RowReduce(a, p).Count;
    }

    /// <summary>Solves $\sum_j x_j v_j = b$ for vectors $v_j$ known to span $b$.</summary>
    public static Rational[] Coordinates(IReadOnlyList<Rational[]> vectors, Rational[] b, int? p)
    {
        int n = b.Length, m = vectors.Count;
        var a = new Rational[n, m + 1];
        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < m; j++)
            {
                a[i, j] = vectors[j][i];
            }

            a[i, m] = Reduce(b[i], p);
        }
        var pivots = RowReduce(a, p);
        if (pivots.Contains(m))
        {
            throw new InvalidOperationException("The cochain is not in the span (not a cocycle).");
        }

        var x = Enumerable.Repeat(Rational.Zero, m).ToArray();
        for (var r = 0; r < pivots.Count; r++)
        {
            x[pivots[r]] = a[r, m];
        }

        return x;
    }
}

public sealed partial class SimplicialComplex
{
    /// <summary>
    /// The coboundary $\delta^k : C^k \to C^{k+1}$, $(\delta\varphi)(\sigma) = \varphi(\partial\sigma)$, as a matrix (rows: $(k+1)$-simplices,
    /// columns: $k$-simplices); it is the transpose of $\partial_{k+1}$.
    /// </summary>
    private Rational[,] Coboundary(int k)
    {
        var rows = Simplices(k + 1).Count;
        var cols = Simplices(k).Count;
        var d = new Rational[rows, cols];
        if (k + 1 >= 1 && k + 1 <= Dimension && k >= 0)
        {
            var b = BoundaryMatrix(k + 1);
            for (var i = 0; i < rows; i++)
            {
                for (var j = 0; j < cols; j++)
                {
                    d[i, j] = new Rational(b[j, i]);
                }
            }
        }
        else
        {
            for (var i = 0; i < rows; i++)
            {
                for (var j = 0; j < cols; j++)
                {
                    d[i, j] = Rational.Zero;
                }
            }
        }

        return d;
    }

    /// <summary>
    /// Representative cocycles $e_1, \dots, e_r$ of a basis of $H^k(K;F)$ (field $F = \mathbb{Q}$, or $\mathbb{Z}/p$ for a prime
    /// <paramref name="modulus"/>), together with a basis of the coboundaries $B^k = \operatorname{im}\delta^{k-1}$; the basis of
    /// $H^k$ extends that of $B^k$ to one of the cocycles $Z^k = \ker\delta^k$, so $r = \dim Z^k - \dim B^k$ is the Betti number.
    /// </summary>
    public IReadOnlyList<Rational[]> CohomologyBasis(int k, int? modulus = null) => CohomologyBases(k, modulus).Classes;

    private (List<Rational[]> Coboundaries, List<Rational[]> Classes) CohomologyBases(int k, int? modulus)
    {
        if (modulus is { } p && (p < 2 || Enumerable.Range(2, Math.Max(0, (int)Math.Sqrt(p) - 1)).Any(d => p % d == 0)))
        {
            throw new ArgumentException("The modulus must be prime.");
        }

        var length = Simplices(k).Count;
        var cocycles = SimplicialCupProduct.NullSpace(Coboundary(k), modulus);
        var coboundaries = new List<Rational[]>();
        if (k >= 1)
        {
            var d = Coboundary(k - 1);   // columns span B^k
            for (var j = 0; j < d.GetLength(1); j++)
            {
                var col = Enumerable.Range(0, length).Select(i => SimplicialCupProduct.Reduce(d[i, j], modulus)).ToArray();
                var trial = coboundaries.Append(col).ToList();
                if (SimplicialCupProduct.Rank(trial, length, modulus) > coboundaries.Count)
                {
                    coboundaries.Add(col);
                }
            }
        }
        var classes = new List<Rational[]>();
        foreach (var z in cocycles)
        {
            var trial = coboundaries.Concat(classes).Append(z).ToList();
            if (SimplicialCupProduct.Rank(trial, length, modulus) > coboundaries.Count + classes.Count)
            {
                classes.Add(z);
            }
        }
        return (coboundaries, classes);
    }

    /// <summary>
    /// The cup product of two cochains: with the vertices of a $(k+l)$-simplex sorted,
    /// $(\varphi \smile \psi)[v_0, \dots, v_{k+l}] = \varphi[v_0, \dots, v_k]\,\psi[v_k, \dots, v_{k+l}]$ (front face times back face).
    /// It satisfies $\delta(\varphi\smile\psi) = \delta\varphi\smile\psi + (-1)^k\varphi\smile\delta\psi$, so it maps cocycles to cocycles and
    /// is well defined on cohomology.
    /// </summary>
    public Rational[] CupProduct(int k, IReadOnlyList<Rational> phi, int l, IReadOnlyList<Rational> psi, int? modulus = null)
    {
        var sk = Simplices(k);
        var sl = Simplices(l);
        if (phi.Count != sk.Count || psi.Count != sl.Count)
        {
            throw new ArgumentException("The cochains must have one value per simplex.");
        }

        var ik = new Dictionary<string, int>();
        for (var i = 0; i < sk.Count; i++)
        {
            ik[Key(sk[i])] = i;
        }

        var il = new Dictionary<string, int>();
        for (var i = 0; i < sl.Count; i++)
        {
            il[Key(sl[i])] = i;
        }

        var top = Simplices(k + l);
        var result = new Rational[top.Count];
        for (var s = 0; s < top.Count; s++)
        {
            var v = top[s];
            var front = phi[ik[Key(v[..(k + 1)])]];
            var back = psi[il[Key(v[k..])]];
            result[s] = SimplicialCupProduct.Reduce(front * back, modulus);
        }
        return result;
    }

    /// <summary>
    /// The cup product $H^k \times H^l \to H^{k+l}$ over $\mathbb{Q}$ or $\mathbb{Z}/p$ as a table of structure constants in bases of
    /// representative cocycles (see <see cref="CohomologyBasis"/>): $e_i \smile f_j = \sum_m c_{ijm}\,g_m + \delta(\dots)$. The products
    /// are graded commutative, $a \smile b = (-1)^{kl}\,b \smile a$, and distinguish spaces with equal homology (the torus from
    /// $S^1 \vee S^1 \vee S^2$; over $\mathbb{Z}/2$, $\mathbb{RP}^2$ has $a \smile a \ne 0$).
    /// </summary>
    public CupProductTable CupProductTable(int k, int l, int? modulus = null)
    {
        if (k < 0 || l < 0)
        {
            throw new ArgumentOutOfRangeException(k < 0 ? nameof(k) : nameof(l));
        }

        var (_, bk) = CohomologyBases(k, modulus);
        var (_, bl) = CohomologyBases(l, modulus);
        var (bKLco, bKL) = CohomologyBases(k + l, modulus);
        var span = bKL.Concat(bKLco).ToList();
        var c = new Rational[bk.Count, bl.Count, bKL.Count];
        for (var i = 0; i < bk.Count; i++)
        {
            for (var j = 0; j < bl.Count; j++)
            {
                var product = CupProduct(k, bk[i], l, bl[j], modulus);
                var coords = SimplicialCupProduct.Coordinates(span, product, modulus);
                for (var m = 0; m < bKL.Count; m++)
                {
                    c[i, j, m] = coords[m];
                }

                Steps.Add($"e{i + 1} ∪ f{j + 1} = ({string.Join(", ", Enumerable.Range(0, bKL.Count).Select(m => c[i, j, m]))}) in H^{k + l}",
                    rule: "cup product (front face × back face)");
            }
        }

        return new CupProductTable(k, l, modulus, bk, bl, bKL, c);
    }
}
