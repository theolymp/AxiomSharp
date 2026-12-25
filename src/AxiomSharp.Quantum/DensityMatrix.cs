using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Quantum;

/// <summary>
/// Density operator $\rho$ of $n$ qubits with exact entries: Hermitian, positive trace $1$ (checked exactly).
/// Positivity is not checked; use <see cref="FromPure"/>, <see cref="Mixture"/> or channels built from valid Kraus operators.
/// </summary>
public sealed partial class DensityMatrix
{
    private readonly CyclotomicNumber[,] _r;

    /// <summary>Creates a density matrix and verifies $\rho = \rho^\dagger$ and $\mathrm{Tr}\,\rho = 1$.</summary>
    public DensityMatrix(CyclotomicNumber[,] matrix)
    {
        var d = matrix.GetLength(0);
        if (d != matrix.GetLength(1) || !Amplitude.IsPowerOfTwo(d) || d < 2)
        {
            throw new ArgumentException("Density matrix must be square with dimension 2^n (n >= 1).");
        }

        _r = (CyclotomicNumber[,])matrix.Clone();
        NumQubits = System.Numerics.BitOperations.Log2((uint)d);
        for (var i = 0; i < d; i++)
        {
            for (var j = 0; j < d; j++)
            {
                if (_r[i, j] != _r[j, i].Conjugate())
                {
                    throw new ArgumentException("Density matrix must be Hermitian.");
                }
            }
        }

        if (Trace != CyclotomicNumber.One)
        {
            throw new ArgumentException("Density matrix must have trace 1.");
        }
    }

    /// <summary>Number of qubits.</summary>
    public int NumQubits { get; }

    /// <summary>Dimension $2^n$.</summary>
    public int Dimension => _r.GetLength(0);

    /// <summary>Entry $\rho_{ij}$.</summary>
    public CyclotomicNumber this[int i, int j] => _r[i, j];

    /// <summary>$\rho = |\psi\rangle\langle\psi|$, i.e. $\rho_{ij} = a_i \bar a_j$.</summary>
    public static DensityMatrix FromPure(QuantumState state)
    {
        var d = state.Dimension;
        var m = new CyclotomicNumber[d, d];
        for (var i = 0; i < d; i++)
        {
            for (var j = 0; j < d; j++)
            {
                m[i, j] = state[i] * state[j].Conjugate();
            }
        }

        return new DensityMatrix(m);
    }

    /// <summary>Mixture $\rho = \sum_k p_k |\psi_k\rangle\langle\psi_k|$ with rational weights summing to 1.</summary>
    public static DensityMatrix Mixture(params (Rational Probability, QuantumState State)[] ensemble)
    {
        if (ensemble.Length == 0)
        {
            throw new ArgumentException("Ensemble is empty.");
        }

        var d = ensemble[0].State.Dimension;
        var m = Amplitude.Filled(d, d);
        foreach (var (p, st) in ensemble)
        {
            if (p.Numerator.Sign < 0)
            {
                throw new ArgumentException("Probabilities must be non-negative.");
            }

            if (st.Dimension != d)
            {
                throw new ArgumentException("All states must have the same dimension.");
            }

            for (var i = 0; i < d; i++)
            {
                for (var j = 0; j < d; j++)
                {
                    m[i, j] += p * (st[i] * st[j].Conjugate());
                }
            }
        }
        return new DensityMatrix(m);
    }

    /// <summary>$I/2^n$.</summary>
    public static DensityMatrix MaximallyMixed(int numQubits)
    {
        var d = 1 << numQubits;
        var m = Amplitude.Filled(d, d);
        for (var i = 0; i < d; i++)
        {
            m[i, i] = CyclotomicNumber.Of(new Rational(1, d));
        }

        return new DensityMatrix(m);
    }

    /// <summary>$\mathrm{Tr}\,\rho$ (always 1 for a valid density matrix).</summary>
    public CyclotomicNumber Trace
    {
        get
        {
            var s = CyclotomicNumber.Zero;
            for (var i = 0; i < Dimension; i++)
            {
                s += _r[i, i];
            }

            return s;
        }
    }

    /// <summary>Purity $\mathrm{Tr}\,\rho^2 \in [2^{-n}, 1]$; equal to 1 exactly for pure states.</summary>
    /// <exception cref="InvalidOperationException">The purity is irrational.</exception>
    public Rational Purity
    {
        get
        {
            // Tr(rho^2) = sum_ij rho_ij rho_ji = sum_ij |rho_ij|^2 for Hermitian rho
            var s = CyclotomicNumber.Zero;
            for (var i = 0; i < Dimension; i++)
            {
                for (var j = 0; j < Dimension; j++)
                {
                    s += _r[i, j] * _r[j, i];
                }
            }

            return Amplitude.ToRational(s);
        }
    }

    /// <summary>Purity $\mathrm{Tr}\,\rho^2$ as an exact real field element (also when it is irrational).</summary>
    public CyclotomicNumber ExactPurity
    {
        get
        {
            var s = CyclotomicNumber.Zero;
            for (var i = 0; i < Dimension; i++)
            {
                for (var j = 0; j < Dimension; j++)
                {
                    s += _r[i, j] * _r[j, i];
                }
            }

            return s;
        }
    }

    /// <summary>True if $\mathrm{Tr}\,\rho^2 = 1$.</summary>
    public bool IsPure => ExactPurity == CyclotomicNumber.One;

    /// <summary>Probability $\rho_{ii}$ of the basis state $|i\rangle$.</summary>
    public CyclotomicNumber BasisProbability(int i) => _r[i, i];

    /// <summary>Expectation value $\mathrm{Tr}(\rho\,G)$ of a Hermitian gate $G$ acting on all qubits (e.g. <c>X</c>, <c>Z</c>).</summary>
    public CyclotomicNumber Expectation(QuantumGate observable)
    {
        if (observable.NumQubits != NumQubits)
        {
            throw new ArgumentException("Observable must act on all qubits.");
        }

        var s = CyclotomicNumber.Zero;
        for (var i = 0; i < Dimension; i++)
        {
            for (var j = 0; j < Dimension; j++)
            {
                s += _r[i, j] * observable[j, i];
            }
        }

        return s;
    }

    /// <summary>Fidelity with a pure state, $F = \langle\psi|\rho|\psi\rangle$.</summary>
    public CyclotomicNumber Fidelity(QuantumState psi)
    {
        if (psi.Dimension != Dimension)
        {
            throw new ArgumentException("Dimension mismatch.");
        }

        var s = CyclotomicNumber.Zero;
        for (var i = 0; i < Dimension; i++)
        {
            for (var j = 0; j < Dimension; j++)
            {
                s += psi[i].Conjugate() * _r[i, j] * psi[j];
            }
        }

        return s;
    }

    /// <summary>Unitary evolution $\rho \mapsto U\rho U^\dagger$ with <paramref name="gate"/> on the given qubits.</summary>
    public DensityMatrix ApplyUnitary(QuantumGate gate, params int[] qubits)
    {
        if (qubits.Length == 0 && gate.NumQubits == NumQubits)
        {
            qubits = Enumerable.Range(0, NumQubits).ToArray();
        }

        var d = Dimension;
        var tmp = new CyclotomicNumber[d, d];
        var col = new CyclotomicNumber[d];
        for (var c = 0; c < d; c++)                       // U * rho, column by column
        {
            for (var r = 0; r < d; r++)
            {
                col[r] = _r[r, c];
            }

            var o = QuantumState.ApplyGate(col, NumQubits, gate, qubits, false);
            for (var r = 0; r < d; r++)
            {
                tmp[r, c] = o[r];
            }
        }
        var res = new CyclotomicNumber[d, d];
        var row = new CyclotomicNumber[d];
        for (var r = 0; r < d; r++)                       // (.) * U^dagger, row by row: (M U†)_{rc} = sum_k M_{rk} conj(U_{ck})
        {
            for (var c = 0; c < d; c++)
            {
                row[c] = tmp[r, c];
            }

            var o = QuantumState.ApplyGate(row, NumQubits, gate, qubits, true);
            for (var c = 0; c < d; c++)
            {
                res[r, c] = o[c];
            }
        }
        return new DensityMatrix(res);
    }

    /// <summary>Quantum channel $\rho \mapsto \sum_k K_k \rho K_k^\dagger$; requires $\sum_k K_k^\dagger K_k = I$.</summary>
    public DensityMatrix ApplyChannel(IEnumerable<CyclotomicNumber[,]> kraus)
    {
        var ops = kraus.ToList();
        var d = Dimension;
        var completeness = Amplitude.Filled(d, d);
        var res = Amplitude.Filled(d, d);
        foreach (var k in ops)
        {
            if (k.GetLength(0) != d || k.GetLength(1) != d)
            {
                throw new ArgumentException("Kraus operators must be d x d.");
            }

            for (var i = 0; i < d; i++)
            {
                for (var j = 0; j < d; j++)
                {
                    for (var a = 0; a < d; a++)
                    {
                        completeness[i, j] += k[a, i].Conjugate() * k[a, j];
                        for (var b = 0; b < d; b++)
                        {
                            res[i, j] += k[i, a] * _r[a, b] * k[j, b].Conjugate();
                        }
                    }
                }
            }
        }
        for (var i = 0; i < d; i++)
        {
            for (var j = 0; j < d; j++)
            {
                if (completeness[i, j] != (i == j ? CyclotomicNumber.One : CyclotomicNumber.Zero))
                {
                    throw new ArgumentException("Kraus operators are not trace preserving (sum K†K != I).");
                }
            }
        }

        return new DensityMatrix(res);
    }

    /// <summary>
    /// Partial trace: keeps the qubits in <paramref name="keep"/> (in ascending order) and traces out the rest,
    /// $\rho_A = \sum_b (I \otimes \langle b|)\rho(I \otimes |b\rangle)$.
    /// </summary>
    public DensityMatrix PartialTrace(params int[] keep)
    {
        var kept = keep.Distinct().OrderBy(q => q).ToArray();
        if (kept.Length == 0 || kept.Any(q => q < 0 || q >= NumQubits))
        {
            throw new ArgumentException("Keep a non-empty set of valid qubit indices.");
        }

        var traced = Enumerable.Range(0, NumQubits).Where(q => !kept.Contains(q)).ToArray();
        var dk = 1 << kept.Length;
        var dt = 1 << traced.Length;
        var m = Amplitude.Filled(dk, dk);
        for (var i = 0; i < dk; i++)
        {
            for (var j = 0; j < dk; j++)
            {
                for (var t = 0; t < dt; t++)
                {
                    m[i, j] += _r[Combine(i, t, kept, traced), Combine(j, t, kept, traced)];
                }
            }
        }

        return new DensityMatrix(m);
    }

    private int Combine(int keptIndex, int tracedIndex, int[] kept, int[] traced)
    {
        var full = 0;
        for (var b = 0; b < kept.Length; b++)
        {
            if (((keptIndex >> (kept.Length - 1 - b)) & 1) == 1)
            {
                full |= 1 << (NumQubits - 1 - kept[b]);
            }
        }

        for (var b = 0; b < traced.Length; b++)
        {
            if (((tracedIndex >> (traced.Length - 1 - b)) & 1) == 1)
            {
                full |= 1 << (NumQubits - 1 - traced[b]);
            }
        }

        return full;
    }

    /// <summary>
    /// Von Neumann entropy $S(\rho) = -\mathrm{Tr}\,\rho\log_2\rho = -\sum_k \lambda_k\log_2\lambda_k$ in bits (floating point, since the
    /// logarithm is transcendental). Pure states give exactly $0$ and $I/2^n$ exactly $n$; otherwise the eigenvalues $\lambda_k$ of the
    /// Hermitian $\rho$ are computed numerically (<see cref="ApproximateEigenvalues"/>).
    /// </summary>
    public double VonNeumannEntropy()
    {
        var p = ExactPurity;
        if (p == CyclotomicNumber.One)
        {
            return 0.0;
        }

        if (p == CyclotomicNumber.Of(new Rational(1, Dimension)))
        {
            return NumQubits;
        }

        return ApproximateEigenvalues().Sum(l => l <= 1e-15 ? 0.0 : -l * Math.Log2(l));
    }

    /// <summary>
    /// Eigenvalues of $\rho$ (ascending, floating point). $\rho = A + iB$ with real symmetric $A$ and antisymmetric $B$ has the same
    /// eigenvalues as the real symmetric matrix $\begin{pmatrix}A &amp; -B\\ B &amp; A\end{pmatrix}$, each twice; that matrix is
    /// diagonalised by the cyclic Jacobi method (plane rotations that annihilate one off-diagonal entry at a time).
    /// </summary>
    public double[] ApproximateEigenvalues() => HermitianEigen(Approximate(_r)).Values;

    /// <summary>
    /// Trace distance $T(\rho, \sigma) = \tfrac12\mathrm{Tr}|\rho - \sigma| = \tfrac12\sum_k |\mu_k|$ with the eigenvalues $\mu_k$ of
    /// $\rho - \sigma$ (floating point). $0 \le T \le 1$; $T = 0$ iff $\rho = \sigma$ (decided exactly).
    /// </summary>
    public double TraceDistance(DensityMatrix other)
    {
        CheckSameSize(other);
        var d = Dimension;
        var diff = new CyclotomicNumber[d, d];
        var zero = true;
        for (var i = 0; i < d; i++)
        {
            for (var j = 0; j < d; j++)
            {
                diff[i, j] = _r[i, j] - other._r[i, j];
                zero &= diff[i, j].IsZero;
            }
        }

        if (zero)
        {
            return 0.0;
        }

        return 0.5 * HermitianEigen(Approximate(diff)).Values.Sum(Math.Abs);
    }

    /// <summary>
    /// Quantum relative entropy $S(\rho\,\|\,\sigma) = \mathrm{Tr}\,\rho(\log_2\rho - \log_2\sigma)$ in bits (floating point): with the
    /// spectral decompositions $\rho = \sum_k \lambda_k |u_k\rangle\langle u_k|$, $\sigma = \sum_l \mu_l |v_l\rangle\langle v_l|$ it is
    /// $\sum_k \lambda_k\log_2\lambda_k - \sum_l \langle v_l|\rho|v_l\rangle\log_2\mu_l$. It is $+\infty$ when the support of $\rho$ is not
    /// contained in that of $\sigma$, and $\ge 0$ with equality iff $\rho = \sigma$ (Klein's inequality).
    /// </summary>
    public double RelativeEntropy(DensityMatrix other)
    {
        CheckSameSize(other);
        var rho = Approximate(_r);
        var (_, mu, vectors) = HermitianEigen(Approximate(other._r));
        var d = Dimension;
        var self = HermitianEigen(rho).Values.Sum(l => l <= 1e-15 ? 0.0 : l * Math.Log2(l));
        var cross = 0.0;
        // each eigenvalue of sigma appears twice in the real embedding (vectors (x; y) and (-y; x) span one complex line)
        for (var k = 0; k < 2 * d; k++)
        {
            var v = new System.Numerics.Complex[d];
            for (var i = 0; i < d; i++)
            {
                v[i] = new System.Numerics.Complex(vectors[i, k], vectors[d + i, k]);
            }

            var weight = 0.0;
            for (var i = 0; i < d; i++)
            {
                for (var j = 0; j < d; j++)
                {
                    weight += (System.Numerics.Complex.Conjugate(v[i]) * rho[i, j] * v[j]).Real;
                }
            }

            weight /= 2;
            if (weight <= 1e-12)
            {
                continue;
            }

            if (mu[k] <= 1e-12)
            {
                return double.PositiveInfinity;
            }

            cross += weight * Math.Log2(mu[k]);
        }
        return Math.Max(0.0, self - cross);
    }

    private void CheckSameSize(DensityMatrix other)
    {
        if (other.Dimension != Dimension)
        {
            throw new ArgumentException("Density matrices must have the same dimension.");
        }
    }

    private static System.Numerics.Complex[,] Approximate(CyclotomicNumber[,] m)
    {
        var d = m.GetLength(0);
        var r = new System.Numerics.Complex[d, d];
        for (var i = 0; i < d; i++)
        {
            for (var j = 0; j < d; j++)
            {
                r[i, j] = m[i, j].ToComplex();
            }
        }

        return r;
    }

    /// <summary>Eigenvalues (ascending, each once) and the eigenvectors (columns, real embedding of size $2d$) of a Hermitian matrix.</summary>
    private static (double[] Values, double[] All, double[,] Vectors) HermitianEigen(System.Numerics.Complex[,] h)
    {
        var d = h.GetLength(0);
        var n = 2 * d;
        var a = new double[n, n];
        for (var i = 0; i < d; i++)
        {
            for (var j = 0; j < d; j++)
            {
                a[i, j] = a[d + i, d + j] = h[i, j].Real;
                a[d + i, j] = h[i, j].Imaginary;
                a[i, d + j] = -h[i, j].Imaginary;
            }
        }

        var v = new double[n, n];
        for (var i = 0; i < n; i++)
        {
            v[i, i] = 1.0;
        }

        for (var sweep = 0; sweep < 100; sweep++)
        {
            var off = 0.0;
            for (var p = 0; p < n; p++)
            {
                for (var q = p + 1; q < n; q++)
                {
                    off += a[p, q] * a[p, q];
                }
            }

            if (off < 1e-30)
            {
                break;
            }

            for (var p = 0; p < n; p++)
            {
                for (var q = p + 1; q < n; q++)
                {
                    if (Math.Abs(a[p, q]) < 1e-300)
                    {
                        continue;
                    }

                    var theta = (a[q, q] - a[p, p]) / (2 * a[p, q]);
                    var t = Math.Sign(theta == 0 ? 1 : theta) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1));
                    var c = 1 / Math.Sqrt(t * t + 1);
                    var s = t * c;
                    for (var k = 0; k < n; k++)
                    {
                        var akp = a[k, p];
                        var akq = a[k, q];
                        a[k, p] = c * akp - s * akq;
                        a[k, q] = s * akp + c * akq;
                    }
                    for (var k = 0; k < n; k++)
                    {
                        var apk = a[p, k];
                        var aqk = a[q, k];
                        a[p, k] = c * apk - s * aqk;
                        a[q, k] = s * apk + c * aqk;
                    }
                    for (var k = 0; k < n; k++)
                    {
                        var vkp = v[k, p];
                        var vkq = v[k, q];
                        v[k, p] = c * vkp - s * vkq;
                        v[k, q] = s * vkp + c * vkq;
                    }
                }
            }
        }
        var order = Enumerable.Range(0, n).OrderBy(k => a[k, k]).ToArray();
        var vectors = new double[n, n];
        for (var c = 0; c < n; c++)
        {
            for (var r = 0; r < n; r++)
            {
                vectors[r, c] = v[r, order[c]];
            }
        }

        var all = order.Select(k => a[k, k]).ToArray();
        // every eigenvalue appears twice: keep each pair once for the values, all columns for the vectors
        var values = new double[d];
        for (var k = 0; k < d; k++)
        {
            values[k] = 0.5 * (all[2 * k] + all[2 * k + 1]);
        }

        return (values, all, vectors);
    }

    /// <summary>The matrix as a 2-D array copy.</summary>
    public CyclotomicNumber[,] ToArray() => (CyclotomicNumber[,])_r.Clone();

    /// <inheritdoc />
    public override string ToString() => $"DensityMatrix({NumQubits} qubits, purity {ExactPurity})";
}
