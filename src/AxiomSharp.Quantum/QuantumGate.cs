using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Quantum;

/// <summary>
/// A unitary gate on $n$ qubits with exact entries (<see cref="CyclotomicNumber"/>: sums of roots of unity times square roots of
/// rationals). The constructor verifies $U^\dagger U = I$ exactly.
/// </summary>
/// <remarks>
/// Basis states are ordered big-endian: for two qubits the index is $2 q_0 + q_1$, so qubit 0 is the most significant bit and
/// the first qubit of a gate such as CNOT is the control. Rotation angles are rational multiples of $\pi$, so every entry
/// ($\cos\frac\theta2$, $e^{i\theta}$, ...) is an exact element of a cyclotomic field; gates with different surds and roots of unity
/// (e.g. $\sqrt2$, $\sqrt3$, $\zeta_{16}$) combine freely.
/// </remarks>
public sealed class QuantumGate
{
    private readonly CyclotomicNumber[,] _m;

    /// <summary>Creates a gate from its matrix and checks unitarity exactly.</summary>
    public QuantumGate(string name, CyclotomicNumber[,] matrix) : this(name, matrix, verify: true) { }

    /// <summary>Creates a gate from a matrix over $\mathbb{Q}(\sqrt d, i)$ and checks unitarity exactly.</summary>
    public QuantumGate(string name, AlgebraicNumber[,] matrix) : this(name, Convert(matrix), verify: true) { }

    private static CyclotomicNumber[,] Convert(AlgebraicNumber[,] m)
    {
        var r = new CyclotomicNumber[m.GetLength(0), m.GetLength(1)];
        for (var i = 0; i < m.GetLength(0); i++)
        {
            for (var j = 0; j < m.GetLength(1); j++)
            {
                r[i, j] = m[i, j];
            }
        }

        return r;
    }

    private QuantumGate(string name, CyclotomicNumber[,] matrix, bool verify)
    {
        var dim = matrix.GetLength(0);
        if (dim != matrix.GetLength(1) || !Amplitude.IsPowerOfTwo(dim) || dim < 2)
        {
            throw new ArgumentException("Gate matrix must be square with dimension 2^n (n >= 1).");
        }

        Name = name;
        NumQubits = System.Numerics.BitOperations.Log2((uint)dim);
        _m = (CyclotomicNumber[,])matrix.Clone();
        if (!verify)
        {
            return;
        }

        for (var i = 0; i < dim; i++)
        {
            for (var j = 0; j < dim; j++)
            {
                var s = CyclotomicNumber.Zero;
                for (var k = 0; k < dim; k++)
                {
                    s += _m[k, i].Conjugate() * _m[k, j];
                }

                if (s != (i == j ? CyclotomicNumber.One : CyclotomicNumber.Zero))
                {
                    throw new ArgumentException($"Matrix of gate '{name}' is not unitary.");
                }
            }
        }
    }

    /// <summary>Name of the gate.</summary>
    public string Name { get; }

    /// <summary>Number of qubits the gate acts on.</summary>
    public int NumQubits { get; }

    /// <summary>Matrix dimension $2^n$.</summary>
    public int Dimension => 1 << NumQubits;

    /// <summary>Matrix element $U_{ij}$.</summary>
    public CyclotomicNumber this[int row, int column] => _m[row, column];

    internal bool SameAs(QuantumGate other) => NumQubits == other.NumQubits && _m.Cast<CyclotomicNumber>().SequenceEqual(other._m.Cast<CyclotomicNumber>());

    private static CyclotomicNumber[,] M(CyclotomicNumber[][] rows)
    {
        var n = rows.Length;
        var a = new CyclotomicNumber[n, n];
        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < n; j++)
            {
                a[i, j] = rows[i][j];
            }
        }

        return a;
    }

    private static QuantumGate Permutation(string name, int[] image)
    {
        var n = image.Length;
        var a = Amplitude.Filled(n, n);
        for (var c = 0; c < n; c++)
        {
            a[image[c], c] = CyclotomicNumber.One;
        }

        return new QuantumGate(name, a);
    }

    private static CyclotomicNumber Z0 => CyclotomicNumber.Zero;
    private static CyclotomicNumber O => CyclotomicNumber.One;

    /// <summary>Identity on one qubit.</summary>
    public static QuantumGate Identity { get; } = new("I", M([[O, Z0], [Z0, O]]));

    /// <summary>Pauli-X (NOT): $|0\rangle \leftrightarrow |1\rangle$.</summary>
    public static QuantumGate X { get; } = new("X", M([[Z0, O], [O, Z0]]));

    /// <summary>Pauli-Y $= \begin{pmatrix}0&amp;-i\\ i&amp;0\end{pmatrix}$.</summary>
    public static QuantumGate Y { get; } = new("Y", M([[Z0, -CyclotomicNumber.I], [CyclotomicNumber.I, Z0]]));

    /// <summary>Pauli-Z $= \mathrm{diag}(1,-1)$.</summary>
    public static QuantumGate Z { get; } = new("Z", M([[O, Z0], [Z0, -O]]));

    /// <summary>Hadamard $H = \tfrac{1}{\sqrt2}\begin{pmatrix}1&amp;1\\1&amp;-1\end{pmatrix}$.</summary>
    public static QuantumGate H { get; } = new("H", M([
        [Amplitude.InvSqrt2, Amplitude.InvSqrt2],
        [Amplitude.InvSqrt2, -Amplitude.InvSqrt2]]));

    /// <summary>Phase gate $S = \mathrm{diag}(1, i)$.</summary>
    public static QuantumGate S { get; } = new("S", M([[O, Z0], [Z0, CyclotomicNumber.I]]));

    /// <summary>$S^\dagger = \mathrm{diag}(1, -i)$.</summary>
    public static QuantumGate Sdg { get; } = S.Adjoint();

    /// <summary>$T = \mathrm{diag}(1, e^{i\pi/4})$ with $e^{i\pi/4} = (1+i)/\sqrt2$.</summary>
    public static QuantumGate T { get; } = new("T", M([[O, Z0], [Z0, Amplitude.InvSqrt2 * (O + CyclotomicNumber.I)]]));

    /// <summary>$T^\dagger$.</summary>
    public static QuantumGate Tdg { get; } = T.Adjoint();

    /// <summary>Controlled-NOT; qubit 0 is the control.</summary>
    public static QuantumGate CNOT { get; } = Permutation("CNOT", [0, 1, 3, 2]);

    /// <summary>Controlled-Z.</summary>
    public static QuantumGate CZ { get; } = new("CZ", M([[O, Z0, Z0, Z0], [Z0, O, Z0, Z0], [Z0, Z0, O, Z0], [Z0, Z0, Z0, -O]]));

    /// <summary>SWAP of two qubits.</summary>
    public static QuantumGate SWAP { get; } = Permutation("SWAP", [0, 2, 1, 3]);

    /// <summary>Toffoli (CCNOT): flips qubit 2 if qubits 0 and 1 are both 1.</summary>
    public static QuantumGate Toffoli { get; } = Permutation("CCNOT", [0, 1, 2, 3, 4, 5, 7, 6]);

    /// <summary>Fredkin (controlled SWAP): swaps qubits 1 and 2 if qubit 0 is 1.</summary>
    public static QuantumGate Fredkin { get; } = Permutation("CSWAP", [0, 1, 2, 3, 4, 6, 5, 7]);

    /// <summary>Adds one control qubit (placed first): $|0\rangle\langle0|\otimes I + |1\rangle\langle1|\otimes U$.</summary>
    public QuantumGate Controlled()
    {
        var d = Dimension;
        var a = Amplitude.Filled(2 * d, 2 * d);
        for (var i = 0; i < d; i++)
        {
            a[i, i] = CyclotomicNumber.One;
        }

        for (var i = 0; i < d; i++)
        {
            for (var j = 0; j < d; j++)
            {
                a[d + i, d + j] = _m[i, j];
            }
        }

        return new QuantumGate("C" + Name, a);
    }

    /// <summary>Conjugate transpose $U^\dagger = U^{-1}$.</summary>
    public QuantumGate Adjoint()
    {
        var d = Dimension;
        var a = new CyclotomicNumber[d, d];
        for (var i = 0; i < d; i++)
        {
            for (var j = 0; j < d; j++)
            {
                a[i, j] = _m[j, i].Conjugate();
            }
        }

        return new QuantumGate(Name.EndsWith('†') ? Name[..^1] : Name + "†", a);
    }

    /// <summary>Matrix product: the gate that applies <paramref name="first"/> and then <paramref name="second"/> ($= U_2 U_1$).</summary>
    public static QuantumGate Compose(QuantumGate first, QuantumGate second)
    {
        if (first.NumQubits != second.NumQubits)
        {
            throw new ArgumentException("Gates must act on the same number of qubits.");
        }

        var d = first.Dimension;
        var a = Amplitude.Filled(d, d);
        for (var i = 0; i < d; i++)
        {
            for (var j = 0; j < d; j++)
            {
                var s = CyclotomicNumber.Zero;
                for (var k = 0; k < d; k++)
                {
                    s += second._m[i, k] * first._m[k, j];
                }

                a[i, j] = s;
            }
        }

        return new QuantumGate($"{second.Name}·{first.Name}", a);
    }

    /// <summary>
    /// Matrix product $U_2 U_1$: <c>b * a</c> applies <c>a</c> first, then <c>b</c> (same order as on paper, <see cref="Compose"/> is the
    /// time-ordered form).
    /// </summary>
    public static QuantumGate operator *(QuantumGate b, QuantumGate a) => Compose(a, b);

    /// <summary>Applies a gate to a whole register: <c>QuantumGate.H * ket</c> (the gate must act on all qubits of the state).</summary>
    public static QuantumState operator *(QuantumGate gate, QuantumState state) => state.Apply(gate);

    /// <summary>Adjoint $U^\dagger$ (<c>~gate</c>, see <see cref="Adjoint"/>).</summary>
    public static QuantumGate operator ~(QuantumGate gate) => gate.Adjoint();

    /// <summary>Kronecker product $A \otimes B$ (<c>a ^ b</c>, see <see cref="TensorProduct(QuantumGate, QuantumGate)"/>).</summary>
    public static QuantumGate operator ^(QuantumGate a, QuantumGate b) => TensorProduct(a, b);

    /// <summary>Kronecker product $A \otimes B$ (acts on the qubits of $A$ first, then those of $B$).</summary>
    public static QuantumGate TensorProduct(QuantumGate a, QuantumGate b)
    {
        int da = a.Dimension, db = b.Dimension;
        var r = Amplitude.Filled(da * db, da * db);
        for (var i = 0; i < da; i++)
        {
            for (var j = 0; j < da; j++)
            {
                for (var k = 0; k < db; k++)
                {
                    for (var l = 0; l < db; l++)
                    {
                        r[i * db + k, j * db + l] = a._m[i, j] * b._m[k, l];
                    }
                }
            }
        }

        return new QuantumGate($"{a.Name}⊗{b.Name}", r);
    }

    /// <summary>
    /// Quantum Fourier transform $F_{jk} = \omega^{jk}/\sqrt N$, $N = 2^n$, $\omega = \zeta_N = e^{2\pi i/N}$ (exact for every $n$; the
    /// matrix is unitary by the orthogonality of the characters, $\sum_k \omega^{(j-l)k} = N\delta_{jl}$, so the check is skipped).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="numQubits"/> is not between 1 and 10.</exception>
    public static QuantumGate Qft(int numQubits)
    {
        if (numQubits is < 1 or > 10)
        {
            throw new ArgumentOutOfRangeException(nameof(numQubits), "The exact QFT is available for 1 to 10 qubits.");
        }

        var n = 1 << numQubits;
        var norm = Amplitude.InverseSqrt(new Rational(n));
        var powers = new CyclotomicNumber[n];
        for (var k = 0; k < n; k++)
        {
            powers[k] = norm * CyclotomicNumber.RootOfUnity(k, n);
        }

        var a = new CyclotomicNumber[n, n];
        for (var j = 0; j < n; j++)
        {
            for (var k = 0; k < n; k++)
            {
                a[j, k] = powers[j * k % n];
            }
        }

        return new QuantumGate($"QFT{numQubits}", a, verify: false);
    }

    /// <summary>
    /// Rotation about the $x$ axis, $R_x(\theta) = e^{-i\theta X/2} = \begin{pmatrix}\cos\frac\theta2 &amp; -i\sin\frac\theta2\\ -i\sin\frac\theta2 &amp; \cos\frac\theta2\end{pmatrix}$,
    /// for $\theta = r\pi$ with rational $r$ (<paramref name="piMultiple"/>).
    /// </summary>
    public static QuantumGate Rx(Rational piMultiple)
    {
        var half = piMultiple / 2;
        var c = CyclotomicNumber.CosPi(half);
        var s = -CyclotomicNumber.I * CyclotomicNumber.SinPi(half);
        return new QuantumGate($"Rx({piMultiple}π)", M([[c, s], [s, c]]));
    }

    /// <summary>Rotation about the $y$ axis, $R_y(\theta) = \begin{pmatrix}\cos\frac\theta2 &amp; -\sin\frac\theta2\\ \sin\frac\theta2 &amp; \cos\frac\theta2\end{pmatrix}$, $\theta = r\pi$.</summary>
    public static QuantumGate Ry(Rational piMultiple)
    {
        var half = piMultiple / 2;
        var c = CyclotomicNumber.CosPi(half);
        var s = CyclotomicNumber.SinPi(half);
        return new QuantumGate($"Ry({piMultiple}π)", M([[c, -s], [s, c]]));
    }

    /// <summary>Rotation about the $z$ axis, $R_z(\theta) = \mathrm{diag}(e^{-i\theta/2}, e^{i\theta/2})$, $\theta = r\pi$.</summary>
    public static QuantumGate Rz(Rational piMultiple)
    {
        var e = CyclotomicNumber.ExpIPi(piMultiple / 2);
        return new QuantumGate($"Rz({piMultiple}π)", M([[e.Conjugate(), Z0], [Z0, e]]));
    }

    /// <summary>Phase gate $P(\theta) = \mathrm{diag}(1, e^{i\theta})$, $\theta = r\pi$ ($P(\pi/2) = S$, $P(\pi/4) = T$).</summary>
    public static QuantumGate Phase(Rational piMultiple)
        => new($"P({piMultiple}π)", M([[O, Z0], [Z0, CyclotomicNumber.ExpIPi(piMultiple)]]));

    /// <summary>
    /// Rotation by an angle given as an expression that is a rational multiple of $\pi$ (for example <c>Expression.Pi / 3</c>);
    /// <paramref name="axis"/> is <c>'x'</c>, <c>'y'</c>, <c>'z'</c> or <c>'p'</c> (phase gate).
    /// </summary>
    /// <exception cref="ArgumentException">The angle is not a rational multiple of $\pi$.</exception>
    public static QuantumGate Rotation(char axis, Expression angle)
    {
        var r = PiMultiple(angle);
        return axis switch
        {
            'x' or 'X' => Rx(r),
            'y' or 'Y' => Ry(r),
            'z' or 'Z' => Rz(r),
            'p' or 'P' => Phase(r),
            _ => throw new ArgumentOutOfRangeException(nameof(axis), "The axis is x, y, z or p."),
        };
    }

    /// <summary>
    /// $r$ with $\theta = r\pi$: the angle is evaluated with $\pi$ replaced by $0$, $1$ and $2$; a rational multiple of $\pi$ gives
    /// $0$, $r$ and $2r$.
    /// </summary>
    private static Rational PiMultiple(Expression angle)
    {
        Rational At(int v)
        {
            try { return angle.Evaluate(EvaluationContext.Empty.WithFunction("pi", _ => new Rational(v))); }
            catch (Exception ex) when (ex is not ArgumentException)
            {
                throw new ArgumentException("The angle must be a constant rational multiple of pi.", nameof(angle), ex);
            }
        }
        var at1 = At(1);
        if (!At(0).IsZero || At(2) != 2 * at1)
        {
            throw new ArgumentException("The angle must be a rational multiple of pi.", nameof(angle));
        }

        return at1;
    }

    /// <summary>The matrix as a symbolic <see cref="Matrix"/> (entries as expressions).</summary>
    public Matrix ToMatrix()
    {
        var d = Dimension;
        var e = new Expression[d, d];
        for (var i = 0; i < d; i++)
        {
            for (var j = 0; j < d; j++)
            {
                e[i, j] = _m[i, j].ToExpression();
            }
        }

        return new Matrix(e);
    }

    /// <inheritdoc />
    public override string ToString() => $"{Name} ({NumQubits}-qubit gate)";
}
