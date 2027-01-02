using System.Numerics;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Core.Algebra;

// LLL reduction (delta = 3/4) with exact integer arithmetic; used by the factor recombination and by
// AxiomSharp.AlgebraicStructures.IntegerLattice.
internal static class LatticeReducer
{
    /// <summary>
    /// LLL reduction ($\delta = 3/4$) of linearly independent integer row vectors, in place, with exact integer arithmetic
    /// (Gram–Schmidt data kept as the integers $d_i = \prod_{k \le i}\lVert b_k^*\rVert^2$ and
    /// $\lambda_{ij} = d_j \mu_{ij}$). Returns $d_0 = 1, d_1, \dots, d_m$, so that $\lVert b_i^*\rVert^2 = d_i / d_{i-1}$.
    /// </summary>
    internal static BigInteger[] ReduceInPlace(List<BigInteger[]> b)
    {
        int m = b.Count;
        var d = new BigInteger[m + 1];
        var lambda = new BigInteger[m, m];
        d[0] = BigInteger.One;
        if (m == 0)
        {
            return d;
        }

        d[1] = Dot(b[0], b[0]);
        int k = 1, kmax = 0;    // 0-based: vector k, Gram-Schmidt known for 0..kmax
        while (k < m)
        {
            if (k > kmax)
            {
                kmax = k;
                for (int j = 0; j <= k; j++)
                {
                    var u = Dot(b[k], b[j]);
                    for (int i = 0; i < j; i++)
                    {
                        u = (d[i + 1] * u - lambda[k, i] * lambda[j, i]) / d[i];
                    }

                    if (j < k)
                    {
                        lambda[k, j] = u;
                    }
                    else
                    {
                        if (u.IsZero)
                        {
                            throw new ArgumentException("The vectors are linearly dependent.");
                        }

                        d[k + 1] = u;
                    }
                }
            }
            Reduce(k, k - 1);
            if (4 * d[k + 1] * d[k - 1] < 3 * d[k] * d[k] - 4 * lambda[k, k - 1] * lambda[k, k - 1])
            {
                Swap(k);
                k = Math.Max(1, k - 1);
            }
            else
            {
                for (int l = k - 2; l >= 0; l--)
                {
                    Reduce(k, l);
                }

                k++;
            }
        }
        return d;

        void Reduce(int kk, int l)
        {
            WorkBudget.Current?.Charge(SearchStage.Factorisation, 1);
            if (BigInteger.Abs(2 * lambda[kk, l]) <= d[l + 1])
            {
                return;
            }

            var q = FloorDiv(2 * lambda[kk, l] + d[l + 1], 2 * d[l + 1]);
            var bk = b[kk];
            var bl = b[l];
            for (int i = 0; i < bk.Length; i++)
            {
                bk[i] -= q * bl[i];
            }

            lambda[kk, l] -= q * d[l + 1];
            for (int i = 0; i < l; i++)
            {
                lambda[kk, i] -= q * lambda[l, i];
            }
        }

        void Swap(int kk)
        {
            (b[kk], b[kk - 1]) = (b[kk - 1], b[kk]);
            for (int j = 0; j < kk - 1; j++)
            {
                (lambda[kk, j], lambda[kk - 1, j]) = (lambda[kk - 1, j], lambda[kk, j]);
            }

            var lam = lambda[kk, kk - 1];
            var bNew = (d[kk - 1] * d[kk + 1] + lam * lam) / d[kk];
            for (int i = kk + 1; i <= kmax; i++)
            {
                var t = lambda[i, kk];
                lambda[i, kk] = (d[kk + 1] * lambda[i, kk - 1] - lam * t) / d[kk];
                lambda[i, kk - 1] = (bNew * t + lam * lambda[i, kk]) / d[kk + 1];
            }
            d[kk] = bNew;
        }
    }

    private static BigInteger Dot(BigInteger[] x, BigInteger[] y)
    {
        var s = BigInteger.Zero;
        for (int i = 0; i < x.Length; i++)
        {
            if (!x[i].IsZero && !y[i].IsZero)
            {
                s += x[i] * y[i];
            }
        }

        return s;
    }

    private static BigInteger FloorDiv(BigInteger a, BigInteger b)
    {
        var q = BigInteger.DivRem(a, b, out var rem);
        return !rem.IsZero && (rem.Sign < 0) != (b.Sign < 0) ? q - 1 : q;
    }
}
