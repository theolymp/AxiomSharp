using System.Text;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Quantum;

/// <summary>
/// A pure state $|\psi\rangle = \sum_i a_i |i\rangle$ of $n$ qubits with exact amplitudes (sums of roots of unity times square roots of rationals, <see cref="CyclotomicNumber"/>).
/// Immutable; the constructor requires $\sum_i |a_i|^2 = 1$ exactly (use <see cref="FromUnnormalized"/> otherwise).
/// </summary>
/// <remarks>Basis index $i = \sum_k q_k 2^{n-1-k}$: qubit 0 is the most significant bit.</remarks>
public sealed class QuantumState
{
    private readonly CyclotomicNumber[] _a;

    /// <summary>Creates a state from normalised amplitudes.</summary>
    /// <exception cref="ArgumentException">Length is not a power of two, or the squared norm is not exactly 1.</exception>
    public QuantumState(IEnumerable<CyclotomicNumber> amplitudes)
    {
        _a = amplitudes.ToArray();
        if (!Amplitude.IsPowerOfTwo(_a.Length) || _a.Length < 2)
        {
            throw new ArgumentException("Number of amplitudes must be a power of two (at least 2).");
        }

        if (NormSquared(_a) != CyclotomicNumber.One)
        {
            throw new ArgumentException("Amplitudes are not normalised: the squared norm must be exactly 1.");
        }

        NumQubits = System.Numerics.BitOperations.Log2((uint)_a.Length);
    }

    /// <summary>Normalises <paramref name="amplitudes"/>; requires the squared norm to be rational.</summary>
    public static QuantumState FromUnnormalized(params CyclotomicNumber[] amplitudes)
    {
        var n = NormSquared(amplitudes);
        if (!n.IsRational || n.ToRational().Numerator.Sign <= 0)
        {
            throw new NotSupportedException("Exact normalisation needs a positive rational squared norm.");
        }

        var f = Amplitude.InverseSqrt(n.ToRational());
        return new QuantumState(amplitudes.Select(x => x * f));
    }

    private static CyclotomicNumber NormSquared(IEnumerable<CyclotomicNumber> a)
        => a.Aggregate(CyclotomicNumber.Zero, (s, x) => s + x.AbsSquared);

    /// <summary>Number of qubits.</summary>
    public int NumQubits { get; }

    /// <summary>Dimension $2^n$ of the Hilbert space.</summary>
    public int Dimension => _a.Length;

    /// <summary>Amplitude $a_i = \langle i|\psi\rangle$.</summary>
    public CyclotomicNumber this[int i] => _a[i];

    /// <summary>All amplitudes.</summary>
    public IReadOnlyList<CyclotomicNumber> Amplitudes => _a;

    /// <summary>Computational basis state $|i\rangle$ of <paramref name="numQubits"/> qubits.</summary>
    public static QuantumState Basis(int numQubits, int index)
    {
        var a = Amplitude.Filled(1 << numQubits);
        a[index] = CyclotomicNumber.One;
        return new QuantumState(a);
    }

    /// <summary>$|0\ldots0\rangle$.</summary>
    public static QuantumState Zero(int numQubits) => Basis(numQubits, 0);

    /// <summary>$|1\rangle$ of one qubit.</summary>
    public static QuantumState One() => Basis(1, 1);

    /// <summary>$|+\rangle = (|0\rangle + |1\rangle)/\sqrt2$.</summary>
    public static QuantumState Plus() => new([Amplitude.InvSqrt2, Amplitude.InvSqrt2]);

    /// <summary>$|-\rangle = (|0\rangle - |1\rangle)/\sqrt2$.</summary>
    public static QuantumState Minus() => new([Amplitude.InvSqrt2, -Amplitude.InvSqrt2]);

    /// <summary>
    /// Bell state $0..3$: $|\Phi^\pm\rangle = (|00\rangle \pm |11\rangle)/\sqrt2$ (0, 1), $|\Psi^\pm\rangle = (|01\rangle \pm |10\rangle)/\sqrt2$ (2, 3).
    /// </summary>
    public static QuantumState Bell(int which = 0)
    {
        var a = Amplitude.Filled(4);
        var s = Amplitude.InvSqrt2;
        switch (which)
        {
            case 0: a[0] = s; a[3] = s; break;
            case 1: a[0] = s; a[3] = -s; break;
            case 2: a[1] = s; a[2] = s; break;
            case 3: a[1] = s; a[2] = -s; break;
            default: throw new ArgumentOutOfRangeException(nameof(which));
        }
        return new QuantumState(a);
    }

    /// <summary>$(|0\ldots0\rangle + |1\ldots1\rangle)/\sqrt2$.</summary>
    public static QuantumState Ghz(int numQubits)
    {
        var a = Amplitude.Filled(1 << numQubits);
        a[0] = Amplitude.InvSqrt2;
        a[^1] = Amplitude.InvSqrt2;
        return new QuantumState(a);
    }

    /// <summary>$(|10\ldots0\rangle + \ldots + |0\ldots01\rangle)/\sqrt n$ (amplitudes $\tfrac1n\sqrt n$).</summary>
    public static QuantumState W(int numQubits)
    {
        var a = Amplitude.Filled(1 << numQubits);
        var f = Amplitude.InverseSqrt(new Rational(numQubits));
        for (var q = 0; q < numQubits; q++)
        {
            a[1 << (numQubits - 1 - q)] = f;
        }

        return new QuantumState(a);
    }

    /// <summary>
    /// The computational basis state written as a bit string, first character = qubit 0: <c>Ket("101")</c> is $|101\rangle$ (index 5 of 3 qubits).
    /// </summary>
    public static QuantumState Ket(string bits)
    {
        if (bits.Length == 0 || bits.Any(c => c is not ('0' or '1')))
        {
            throw new ArgumentException("A ket needs a non-empty string of 0 and 1.", nameof(bits));
        }

        return Basis(bits.Length, Convert.ToInt32(bits, 2));
    }

    /// <summary>Tensor product (<c>a ^ b</c>, see <see cref="TensorProduct"/>).</summary>
    public static QuantumState operator ^(QuantumState a, QuantumState b) => a.TensorProduct(b);

    /// <summary>Tensor product $|\psi\rangle \otimes |\varphi\rangle$ (this state's qubits come first).</summary>
    public QuantumState TensorProduct(QuantumState other)
    {
        var r = new CyclotomicNumber[Dimension * other.Dimension];
        for (var i = 0; i < Dimension; i++)
        {
            for (var j = 0; j < other.Dimension; j++)
            {
                r[i * other.Dimension + j] = _a[i] * other._a[j];
            }
        }

        return new QuantumState(r);
    }

    /// <summary>Inner product $\langle\psi|\varphi\rangle$ ($\psi$ = this).</summary>
    public CyclotomicNumber InnerProduct(QuantumState other)
    {
        if (Dimension != other.Dimension)
        {
            throw new ArgumentException("States must have the same dimension.");
        }

        var s = CyclotomicNumber.Zero;
        for (var i = 0; i < Dimension; i++)
        {
            s += _a[i].Conjugate() * other._a[i];
        }

        return s;
    }

    /// <summary>Exact probability $|a_i|^2$ of measuring basis state $i$ as a rational number.</summary>
    /// <exception cref="InvalidOperationException">The probability is irrational (use <see cref="ExactProbability"/>).</exception>
    public Rational Probability(int index) => Amplitude.ToRational(_a[index].AbsSquared);

    /// <summary>Exact probability $|a_i|^2 = a_i\bar a_i$ as a real field element (also when it is irrational, e.g. $\cos^2\frac\pi8$).</summary>
    public CyclotomicNumber ExactProbability(int index) => _a[index].AbsSquared;

    /// <summary>Probability $|a_i|^2$ rounded to <paramref name="digits"/> decimals.</summary>
    public Rational ApproximateProbability(int index, int digits = 30) => _a[index].AbsSquared.Approximate(digits).Re;

    /// <summary>All basis-state probabilities (exact).</summary>
    public Rational[] Probabilities() => Enumerable.Range(0, Dimension).Select(Probability).ToArray();

    /// <summary>Probability that measuring <paramref name="qubit"/> gives <paramref name="outcome"/> (0 or 1).</summary>
    public Rational ProbabilityOfQubit(int qubit, int outcome)
    {
        CheckQubit(qubit);
        var shift = NumQubits - 1 - qubit;
        var s = CyclotomicNumber.Zero;
        for (var i = 0; i < Dimension; i++)
        {
            if (((i >> shift) & 1) == outcome)
            {
                s += _a[i].AbsSquared;
            }
        }

        return Amplitude.ToRational(s);
    }

    /// <summary>Exact probability (field element) that measuring <paramref name="qubit"/> gives <paramref name="outcome"/>.</summary>
    public CyclotomicNumber ExactProbabilityOfQubit(int qubit, int outcome)
    {
        CheckQubit(qubit);
        var shift = NumQubits - 1 - qubit;
        var s = CyclotomicNumber.Zero;
        for (var i = 0; i < Dimension; i++)
        {
            if (((i >> shift) & 1) == outcome)
            {
                s += _a[i].AbsSquared;
            }
        }

        return s;
    }

    /// <summary>Post-measurement state after observing <paramref name="outcome"/> on <paramref name="qubit"/> (projection and renormalisation).</summary>
    public QuantumState Collapse(int qubit, int outcome)
    {
        CheckQubit(qubit);
        var shift = NumQubits - 1 - qubit;
        var r = new CyclotomicNumber[Dimension];
        for (var i = 0; i < Dimension; i++)
        {
            r[i] = ((i >> shift) & 1) == outcome ? _a[i] : CyclotomicNumber.Zero;
        }

        return FromUnnormalized(r);
    }

    /// <summary>
    /// Samples a basis state with the exact distribution (the random draw itself is floating point).
    /// </summary>
    public int Sample(Random? random = null)
    {
        random ??= Random.Shared;
        var u = random.NextDouble();
        var cum = 0.0;
        for (var i = 0; i < Dimension; i++)
        {
            cum += ApproximateProbability(i, 17).ToDouble();
            if (u < cum)
            {
                return i;
            }
        }
        return Dimension - 1;
    }

    /// <summary>Applies <paramref name="gate"/> to the listed <paramref name="qubits"/> (gate qubit $k$ acts on <c>qubits[k]</c>).</summary>
    public QuantumState Apply(QuantumGate gate, params int[] qubits)
    {
        if (qubits.Length == 0 && gate.NumQubits == NumQubits)
        {
            qubits = Enumerable.Range(0, NumQubits).ToArray();
        }

        return new QuantumState(ApplyGate(_a, NumQubits, gate, qubits, false));
    }

    internal static CyclotomicNumber[] ApplyGate(CyclotomicNumber[] vec, int numQubits, QuantumGate gate, int[] qubits, bool conjugate)
    {
        if (qubits.Length != gate.NumQubits)
        {
            throw new ArgumentException($"Gate '{gate.Name}' needs {gate.NumQubits} qubit indices.");
        }

        foreach (var q in qubits)
        {
            if (q < 0 || q >= numQubits)
            {
                throw new ArgumentOutOfRangeException(nameof(qubits), $"Qubit index {q} out of range 0..{numQubits - 1}.");
            }
        }

        if (qubits.Distinct().Count() != qubits.Length)
        {
            throw new ArgumentException("Qubit indices must be distinct.");
        }

        var k = qubits.Length;
        var shifts = qubits.Select(q => numQubits - 1 - q).ToArray();
        var mask = shifts.Aggregate(0, (m, s) => m | (1 << s));
        var result = Amplitude.Filled(vec.Length);
        var sub = new int[1 << k];
        for (var bas = 0; bas < vec.Length; bas++)
        {
            if ((bas & mask) != 0)
            {
                continue;
            }

            for (var c = 0; c < sub.Length; c++)
            {
                var idx = bas;
                for (var b = 0; b < k; b++)
                {
                    if (((c >> (k - 1 - b)) & 1) == 1)
                    {
                        idx |= 1 << shifts[b];
                    }
                }

                sub[c] = idx;
            }
            for (var r = 0; r < sub.Length; r++)
            {
                var s = CyclotomicNumber.Zero;
                for (var c = 0; c < sub.Length; c++)
                {
                    s += (conjugate ? gate[r, c].Conjugate() : gate[r, c]) * vec[sub[c]];
                }

                result[sub[r]] = s;
            }
        }
        return result;
    }

    /// <summary>The projector $|\psi\rangle\langle\psi|$.</summary>
    public DensityMatrix ToDensityMatrix() => DensityMatrix.FromPure(this);

    /// <summary>Reduced density matrix of the qubits in <paramref name="keep"/> (all others are traced out).</summary>
    public DensityMatrix ReducedDensityMatrix(params int[] keep) => ToDensityMatrix().PartialTrace(keep);

    /// <summary>
    /// Schmidt rank for the bipartition (<paramref name="subsystemA"/> | rest): the exact rank of the coefficient matrix $C_{ab}$
    /// with $|\psi\rangle = \sum C_{ab}|a\rangle|b\rangle$. Rank 1 means a product state.
    /// </summary>
    public int SchmidtRank(params int[] subsystemA)
    {
        foreach (var q in subsystemA)
        {
            CheckQubit(q);
        }

        var a = subsystemA.Distinct().OrderBy(q => q).ToArray();
        var b = Enumerable.Range(0, NumQubits).Where(q => !a.Contains(q)).ToArray();
        if (a.Length == 0 || b.Length == 0)
        {
            return 1;
        }

        var c = Amplitude.Filled(1 << a.Length, 1 << b.Length);
        for (var i = 0; i < Dimension; i++)
        {
            int ia = 0, ib = 0;
            foreach (var q in a)
            {
                ia = (ia << 1) | ((i >> (NumQubits - 1 - q)) & 1);
            }

            foreach (var q in b)
            {
                ib = (ib << 1) | ((i >> (NumQubits - 1 - q)) & 1);
            }

            c[ia, ib] = _a[i];
        }
        return ExactRank(c);
    }

    /// <summary>True if the state is a product over every single qubit versus the rest (full separability test via Schmidt ranks).</summary>
    public bool IsEntangled()
    {
        for (var q = 0; q < NumQubits; q++)
        {
            if (SchmidtRank(q) > 1)
            {
                return true;
            }
        }

        return false;
    }

    private static int ExactRank(CyclotomicNumber[,] m)
    {
        int rows = m.GetLength(0), cols = m.GetLength(1), rank = 0;
        for (var col = 0; col < cols && rank < rows; col++)
        {
            var p = -1;
            for (var r = rank; r < rows; r++)
            {
                if (!m[r, col].IsZero) { p = r; break; }
            }

            if (p < 0)
            {
                continue;
            }

            for (var j = 0; j < cols; j++)
            {
                (m[rank, j], m[p, j]) = (m[p, j], m[rank, j]);
            }

            for (var r = rank + 1; r < rows; r++)
            {
                if (m[r, col].IsZero)
                {
                    continue;
                }

                var f = m[r, col] / m[rank, col];
                for (var j = col; j < cols; j++)
                {
                    m[r, j] -= f * m[rank, j];
                }
            }
            rank++;
        }
        return rank;
    }

    private void CheckQubit(int q)
    {
        if (q < 0 || q >= NumQubits)
        {
            throw new ArgumentOutOfRangeException(nameof(q), $"Qubit index {q} out of range 0..{NumQubits - 1}.");
        }
    }

    /// <summary>Exact equality of amplitudes.</summary>
    public bool Equals(QuantumState? other) => other is not null && _a.AsSpan().SequenceEqual(other._a);

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is QuantumState s && Equals(s);

    /// <inheritdoc />
    public override int GetHashCode() => _a.Aggregate(NumQubits, (h, x) => HashCode.Combine(h, x));

    /// <summary>Dirac notation, e.g. <c>(1/2 sqrt 2)|00⟩ + ...</c> (amplitudes in LaTeX).</summary>
    public override string ToString()
    {
        var sb = new StringBuilder();
        for (var i = 0; i < Dimension; i++)
        {
            if (_a[i].IsZero)
            {
                continue;
            }

            if (sb.Length > 0)
            {
                sb.Append(" + ");
            }

            sb.Append('(').Append(_a[i]).Append(")|").Append(Convert.ToString(i, 2).PadLeft(NumQubits, '0')).Append('⟩');
        }
        return sb.ToString();
    }
}
