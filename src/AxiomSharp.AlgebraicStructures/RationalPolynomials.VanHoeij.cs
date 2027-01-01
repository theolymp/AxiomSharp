using AxiomSharp.Core.Solving;
using System.Numerics;

namespace AxiomSharp.AlgebraicStructures;

/// <summary>Factor recombination by lattice reduction of power-sum (trace) vectors (van Hoeij's knapsack method).</summary>
public static partial class RationalPolynomials
{
    /// <summary>Below this number of modular factors the subset search is cheaper than lattice reduction.</summary>
    private const int LatticeRecombinationThreshold = 8;

    /// <summary>
    /// Upper bound $\log_2 B$ for the absolute value of every complex root of the monic $F$ (Fujiwara's bound
    /// $|\alpha| \le 2\max_{1 \le i \le n} |a_{n-i}|^{1/i}$).
    /// </summary>
    private static double RootBoundLog2(BigInteger[] f)
    {
        int n = f.Length - 1;
        double max = double.NegativeInfinity;
        for (int i = 1; i <= n; i++)
        {
            var a = BigInteger.Abs(f[n - i]);
            if (a.IsZero)
            {
                continue;
            }

            max = Math.Max(max, BigInteger.Log(a, 2) / i);
        }
        return 1 + (double.IsNegativeInfinity(max) ? 0 : max) + 1e-9;
    }

    /// <summary>Lattice margin $\log_2 p^{c}$ of the kept trace digits for $r$ modular factors.</summary>
    private static int LatticeMarginBits(int r) => 2 * r + 2 * (int)Math.Ceiling(Math.Log2(r + 1)) + 40;

    /// <summary>
    /// Number of $p$-adic digits needed so that the lattice recombination can use the power sums $1, \dots, N$:
    /// $p^{a} \ge n B^{N} \cdot 2^{\text{margin}}$.
    /// </summary>
    private static int LatticeDigits(BigInteger[] f, int p, int r, int traces)
    {
        int n = f.Length - 1;
        double bits = Math.Log2(n) + traces * RootBoundLog2(f) + LatticeMarginBits(r) + 2;
        return (int)Math.Ceiling(bits / Math.Log2(p)) + 1;
    }

    /// <summary>
    /// Recombines the lifted modular factors $f_1, \dots, f_r$ of the monic $F$ (modulo $p^a$) with the knapsack lattice
    /// of their power sums. Returns the irreducible factors over $\mathbb{Z}$, or <c>null</c> if the lattice did not
    /// converge to a verified partition within the available traces (the caller then falls back to the subset search).
    /// </summary>
    /// <remarks>
    /// For a factor $g = \prod_{i \in S} f_i$ of $F$ over $\mathbb{Z}$ the $j$-th power sum of its roots is the integer
    /// $\operatorname{Tr}_j(g) = \sum_{i \in S}\operatorname{Tr}_j(f_i)$, $|\operatorname{Tr}_j(g)| \le n B^j$. Cutting the
    /// lowest $b$ digits ($p^b \ge nB^j$) of the residues $t_{ij} = \operatorname{Tr}_j(f_i) \bmod p^a$ gives small integers
    /// $c_{ij} = \lfloor t_{ij}/p^b \rfloor$ for which $\sum_{i \in S} c_{ij} \equiv e \pmod{p^{a-b}}$ with $|e| \le r$.
    /// The 0/1 vector $e_S$ extended by these $e$ is therefore a short vector of the lattice spanned by
    /// $(e_i, c_{i1}, \dots)$ and $p^{a-b} e_{r+j}$. After LLL reduction every lattice vector of norm $\le \beta$ lies in the
    /// span of the first basis vectors whose Gram–Schmidt norms are $\le \beta$, so the others are dropped. When the
    /// reduced echelon form of the kept vectors is a 0/1 partition of $\{1, \dots, r\}$ and every part's product divides
    /// $F$, the parts are exactly the irreducible factors.
    /// </remarks>
    private static List<BigInteger[]>? LatticeRecombination(BigInteger[] f, List<BigInteger[]> lifted, int p, int a)
    {
        int n = f.Length - 1;
        int r = lifted.Count;
        var modulus = BigInteger.Pow(p, a);
        double rootBits = RootBoundLog2(f);
        double logP = Math.Log2(p);
        int marginBits = LatticeMarginBits(r);
        int keep = (int)Math.Ceiling(marginBits / logP);             // c = a - b kept digits
        var pc = BigInteger.Pow(p, keep);

        // power sums Tr_j(f_i) mod p^a for j = 1..n by Newton's identities (f_i monic: no division needed)
        var traces = lifted.Select(u => PowerSums(u, n, modulus)).ToArray();

        // basis rows: r identity coordinates followed by one coordinate per trace used so far
        var basis = new List<BigInteger[]>();
        for (int i = 0; i < r; i++)
        {
            var row = new BigInteger[r];
            row[i] = BigInteger.One;
            basis.Add(row);
        }
        if (Steps.IsRecording)
        {
            Steps.AddFormula($"Knapsack lattice of the {r} lifted factors (power sums cut to {keep} p-adic digits)",
                $@"L = \left\{{ (v, e) : e_j \equiv \sum_i v_i \left\lfloor \frac{{\operatorname{{Tr}}_j(f_i) \bmod p^{{{a}}}}}{{p^{{b_j}}}} \right\rfloor \pmod{{{p}^{{{keep}}}}} \right\}}",
                "van Hoeij recombination");
        }

        for (int t = 1; t <= n; t++)
        {
            int b = a - keep;
            if (b * logP < Math.Log2(n) + t * rootBits + 1)
            {
                return null;   // precision exhausted
            }

            var pb = BigInteger.Pow(p, b);
            var c = new BigInteger[r];
            for (int i = 0; i < r; i++)
            {
                c[i] = traces[i][t - 1] / pb;     // residues in [0, p^a): floor division
            }

            var extended = new List<BigInteger[]>(basis.Count + 1);
            foreach (var row in basis)
            {
                var e = BigInteger.Zero;
                for (int i = 0; i < r; i++)
                {
                    if (!row[i].IsZero)
                    {
                        e += row[i] * c[i];
                    }
                }

                e = ModP(e, pc);
                if (e > pc / 2)
                {
                    e -= pc;
                }

                var next = new BigInteger[row.Length + 1];
                Array.Copy(row, next, row.Length);
                next[^1] = e;
                extended.Add(next);
            }
            var modRow = new BigInteger[basis[0].Length + 1];
            modRow[^1] = pc;
            extended.Add(modRow);

            var gs = IntegerLattice.ReduceInPlace(extended);
            // every true factor vector has norm^2 <= r + t r^2; drop trailing vectors with larger Gram-Schmidt norm
            var bound = new BigInteger(r) + new BigInteger(t) * r * r;
            int m = extended.Count;
            while (m > 1 && gs[m] > bound * gs[m - 1])
            {
                m--;
            }

            basis = extended.Take(m).ToList();
            if (Steps.IsRecording)
            {
                Steps.Add($"Power sum {t}: LLL reduction keeps {m} of {extended.Count} vectors (Gram–Schmidt norm² ≤ {bound})",
                    rule: "LLL reduction");
            }

            var parts = PartitionFromEchelonForm(basis, r);
            if (parts is null)
            {
                continue;
            }

            var current = f;
            var found = new List<BigInteger[]>();
            bool verified = true;
            foreach (var part in parts)
            {
                var g = new BigInteger[] { BigInteger.One };
                foreach (var i in part)
                {
                    g = MulMod(g, lifted[i], modulus);
                }

                g = Symmetric(g, modulus);
                var quotient = DivideExactMonic(current, g);
                if (quotient is null) { verified = false; break; }
                found.Add(g);
                current = quotient;
            }
            if (!verified || current.Length != 1)
            {
                continue;
            }

            if (Steps.IsRecording)
            {
                Steps.AddFormula($"The kept vectors form a partition into {parts.Count} part(s); every part's product divides F",
                    string.Join("", found.Select(u => $@"\left({Format(u)}\right)")), "van Hoeij recombination");
            }

            return found;
        }
        return null;
    }

    /// <summary>The power sums $\operatorname{Tr}_1, \dots, \operatorname{Tr}_N$ of the roots of the monic $u$, modulo $m$ in $[0, m)$.</summary>
    private static BigInteger[] PowerSums(BigInteger[] u, int count, BigInteger m)
    {
        int d = u.Length - 1;
        // u = x^d + e_1 x^{d-1} + ... + e_d with e_k = u[d-k]; P_k = -k e_k - sum_{i=1}^{k-1} e_i P_{k-i}
        var power = new BigInteger[count];
        for (int k = 1; k <= count; k++)
        {
            var s = k <= d ? k * u[d - k] : BigInteger.Zero;
            for (int i = 1; i < k && i <= d; i++)
            {
                s += u[d - i] * power[k - i - 1];
            }

            power[k - 1] = ModP(-s, m);
        }
        return power;
    }

    /// <summary>
    /// The parts of $\{0, \dots, r-1\}$ if the reduced row echelon form of the first $r$ coordinates of <paramref name="rows"/>
    /// consists of 0/1 rows with exactly one 1 in every column, otherwise <c>null</c>.
    /// </summary>
    private static List<List<int>>? PartitionFromEchelonForm(List<BigInteger[]> rows, int r)
    {
        int m = rows.Count;
        var a = new Rational[m, r];
        for (int i = 0; i < m; i++)
        {
            for (int j = 0; j < r; j++)
            {
                a[i, j] = new Rational(rows[i][j]);
            }
        }

        int rank = 0;
        for (int col = 0; col < r && rank < m; col++)
        {
            int pivot = -1;
            for (int i = rank; i < m; i++)
            {
                if (!a[i, col].IsZero) { pivot = i; break; }
            }

            if (pivot < 0)
            {
                continue;
            }

            for (int j = 0; j < r; j++)
            {
                (a[rank, j], a[pivot, j]) = (a[pivot, j], a[rank, j]);
            }

            var inv = 1 / a[rank, col];
            for (int j = 0; j < r; j++)
            {
                a[rank, j] *= inv;
            }

            for (int i = 0; i < m; i++)
            {
                if (i == rank || a[i, col].IsZero)
                {
                    continue;
                }

                var factor = a[i, col];
                for (int j = 0; j < r; j++)
                {
                    a[i, j] -= factor * a[rank, j];
                }
            }
            rank++;
        }
        if (rank != m)
        {
            return null;
        }

        var parts = new List<List<int>>();
        for (int i = 0; i < m; i++)
        {
            parts.Add([]);
        }

        for (int j = 0; j < r; j++)
        {
            int owner = -1;
            for (int i = 0; i < m; i++)
            {
                if (a[i, j].IsZero)
                {
                    continue;
                }

                if (a[i, j] != Rational.One || owner >= 0)
                {
                    return null;
                }

                owner = i;
            }
            if (owner < 0)
            {
                return null;
            }

            parts[owner].Add(j);
        }
        return parts;
    }
}

/// <summary>
/// Lattice basis reduction (Lenstra–Lenstra–Lovász) over $\mathbb{Z}$ with exact integer arithmetic.
/// </summary>
/// <remarks>
/// A basis $b_1, \dots, b_m$ with Gram–Schmidt vectors $b_i^*$ and coefficients $\mu_{ij} = \langle b_i, b_j^*\rangle / \lVert b_j^*\rVert^2$
/// is LLL-reduced (with $\delta = 3/4$) if $|\mu_{ij}| \le 1/2$ for $j \lt i$ and
/// $\lVert b_i^*\rVert^2 \ge (\delta - \mu_{i,i-1}^2)\lVert b_{i-1}^*\rVert^2$. Then $\lVert b_1\rVert \le 2^{(m-1)/2}\lVert v\rVert$
/// for every non-zero lattice vector $v$.
/// </remarks>
public static class IntegerLattice
{
    /// <summary>
    /// The LLL-reduced basis ($\delta = 3/4$) of the lattice spanned by the linearly independent integer
    /// vectors <paramref name="basis"/> (the input is not modified).
    /// </summary>
    /// <exception cref="ArgumentException">The vectors are linearly dependent or have different lengths.</exception>
    public static BigInteger[][] Lll(IReadOnlyList<BigInteger[]> basis)
    {
        ArgumentNullException.ThrowIfNull(basis);
        if (basis.Count > 0 && basis.Any(v => v.Length != basis[0].Length))
        {
            throw new ArgumentException("All vectors must have the same length.", nameof(basis));
        }

        var rows = basis.Select(v => (BigInteger[])v.Clone()).ToList();
        var d = ReduceInPlace(rows);
        if (Steps.IsRecording)
        {
            Steps.Add($"LLL reduction of {rows.Count} vectors; squared Gram–Schmidt norms " +
                string.Join(", ", Enumerable.Range(1, rows.Count).Select(i => LatexFormatter.Format(new Rational(d[i], d[i - 1])))),
                rule: "LLL reduction");
        }

        return [.. rows];
    }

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
