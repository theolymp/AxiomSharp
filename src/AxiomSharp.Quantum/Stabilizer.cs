using System.Numerics;
using System.Text;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Quantum;

/// <summary>
/// A Pauli string $\pm P_0\otimes\dots\otimes P_{n-1}$ with $P_q\in\{I,X,Y,Z\}$; character $q$ of the text acts on qubit $q$.
/// </summary>
public sealed class PauliString : IEquatable<PauliString>
{
    internal readonly ulong[] Xs;
    internal readonly ulong[] Zs;

    internal PauliString(int numQubits, ulong[] x, ulong[] z, bool negative)
    {
        NumQubits = numQubits;
        Xs = x;
        Zs = z;
        IsNegative = negative;
    }

    /// <summary>
    /// Parses a text such as <c>"XZZXI"</c> or <c>"-ZZI"</c>: at most one sign <c>+</c> or <c>-</c>, then one letter per qubit.
    /// There is no prefix <c>i</c>; every Pauli string here is Hermitian.
    /// </summary>
    public static PauliString Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var negative = text.StartsWith('-');
        var body = text.Length > 0 && text[0] is '+' or '-' ? text[1..] : text;
        ArgumentOutOfRangeException.ThrowIfZero(body.Length, nameof(text));
        var p = Identity(body.Length);
        for (var q = 0; q < body.Length; q++)
        {
            var (x, z) = body[q] switch
            {
                'I' => (false, false),
                'X' => (true, false),
                'Y' => (true, true),
                'Z' => (false, true),
                _ => throw new ArgumentException($"'{body[q]}' is not a Pauli matrix.", nameof(text)),
            };
            p.Set(q, x, z);
        }

        return new PauliString(body.Length, p.Xs, p.Zs, negative);
    }

    /// <summary>The identity on <paramref name="numQubits"/> qubits.</summary>
    public static PauliString Identity(int numQubits)
        => new(numQubits, new ulong[(numQubits + 63) / 64], new ulong[(numQubits + 63) / 64], false);

    /// <summary>A single Pauli matrix <c>'X'</c>, <c>'Y'</c> or <c>'Z'</c> on one qubit.</summary>
    public static PauliString On(int numQubits, int qubit, char pauli)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(qubit);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(qubit, numQubits);
        var p = Identity(numQubits);
        p.Set(qubit, pauli is 'X' or 'Y', pauli is 'Y' or 'Z');
        return pauli is 'X' or 'Y' or 'Z' ? p : throw new ArgumentException("Expected X, Y or Z.", nameof(pauli));
    }

    /// <summary>Number of qubits.</summary>
    public int NumQubits { get; }

    /// <summary>Whether the sign is $-1$.</summary>
    public bool IsNegative { get; }

    /// <summary>The letter on a qubit.</summary>
    public char this[int qubit] => (Bit(Xs, qubit), Bit(Zs, qubit)) switch
    {
        (false, false) => 'I',
        (true, false) => 'X',
        (true, true) => 'Y',
        _ => 'Z',
    };

    /// <summary>Whether the two operators commute.</summary>
    public bool CommutesWith(PauliString other)
    {
        Check(other.NumQubits, NumQubits);
        var parity = 0;
        for (var w = 0; w < Xs.Length; w++)
        {
            parity ^= BitOperations.PopCount((Xs[w] & other.Zs[w]) ^ (Zs[w] & other.Xs[w]));
        }

        return (parity & 1) == 0;
    }

    /// <summary>The operator with the opposite sign.</summary>
    public static PauliString operator -(PauliString p) => new(p.NumQubits, p.Xs, p.Zs, !p.IsNegative);

    /// <inheritdoc/>
    public bool Equals(PauliString? other) => other is not null && other.NumQubits == NumQubits && other.IsNegative == IsNegative
        && other.Xs.AsSpan().SequenceEqual(Xs) && other.Zs.AsSpan().SequenceEqual(Zs);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as PauliString);

    /// <inheritdoc/>
    public override int GetHashCode() => Xs.Concat(Zs).Aggregate(NumQubits * 2 + (IsNegative ? 1 : 0), HashCode.Combine);

    /// <inheritdoc/>
    public override string ToString()
    {
        var s = new StringBuilder(IsNegative ? "-" : "");
        for (var q = 0; q < NumQubits; q++)
        {
            s.Append(this[q]);
        }

        return s.ToString();
    }

    internal static void Check(int a, int b)
    {
        if (a != b)
        {
            throw new ArgumentException("The numbers of qubits differ.");
        }
    }

    internal static bool Bit(ulong[] words, int q) => (words[q >> 6] >> (q & 63) & 1) != 0;

    private void Set(int q, bool x, bool z)
    {
        if (x)
        {
            Xs[q >> 6] |= 1UL << q;
        }

        if (z)
        {
            Zs[q >> 6] |= 1UL << q;
        }
    }
}

/// <summary>
/// A stabilizer state of up to $10^4$ qubits under Clifford gates, stored as the tableau of $n$ destabilizers and $n$
/// stabilizers (Aaronson–Gottesman). All probabilities are exact: $0$, powers of $\tfrac12$ or $1$.
/// </summary>
public sealed class StabilizerState
{
    private sealed class Row(int words)
    {
        public ulong[] X = new ulong[words];
        public ulong[] Z = new ulong[words];
        public bool Negative;

        public Row Copy() => new(0) { X = (ulong[])X.Clone(), Z = (ulong[])Z.Clone(), Negative = Negative };
    }

    private readonly Row[] _rows;

    /// <summary>The state $|0\dots0\rangle$.</summary>
    public StabilizerState(int numQubits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(numQubits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(numQubits, 10_000);
        NumQubits = numQubits;
        _rows = new Row[2 * numQubits];
        for (var i = 0; i < _rows.Length; i++)
        {
            _rows[i] = new Row((numQubits + 63) / 64);
        }

        for (var q = 0; q < numQubits; q++)
        {
            _rows[q].X[q >> 6] |= 1UL << q;
            _rows[numQubits + q].Z[q >> 6] |= 1UL << q;
        }
    }

    private StabilizerState(int numQubits, Row[] rows)
    {
        NumQubits = numQubits;
        _rows = rows;
    }

    /// <summary>Number of qubits.</summary>
    public int NumQubits { get; }

    /// <summary>The $n$ generators of the stabilizer group.</summary>
    public IReadOnlyList<PauliString> Stabilizers => _rows.Skip(NumQubits)
        .Select(r => new PauliString(NumQubits, (ulong[])r.X.Clone(), (ulong[])r.Z.Clone(), r.Negative)).ToList();

    /// <summary>An independent copy.</summary>
    public StabilizerState Clone() => new(NumQubits, _rows.Select(r => r.Copy()).ToArray());

    /// <summary>Hadamard.</summary>
    public StabilizerState H(int qubit) => Update(qubit, (ref bool x, ref bool z, ref bool sign) =>
    {
        sign ^= x && z;
        (x, z) = (z, x);
    });

    /// <summary>The phase gate $S$.</summary>
    public StabilizerState S(int qubit) => Update(qubit, (ref bool x, ref bool z, ref bool sign) =>
    {
        sign ^= x && z;
        z ^= x;
    });

    /// <summary>$S^\dagger$.</summary>
    public StabilizerState SDagger(int qubit) => Z(qubit).S(qubit);

    /// <summary>Pauli $X$.</summary>
    public StabilizerState X(int qubit) => Update(qubit, (ref bool x, ref bool z, ref bool sign) => sign ^= z);

    /// <summary>Pauli $Y$.</summary>
    public StabilizerState Y(int qubit) => Update(qubit, (ref bool x, ref bool z, ref bool sign) => sign ^= x ^ z);

    /// <summary>Pauli $Z$.</summary>
    public StabilizerState Z(int qubit) => Update(qubit, (ref bool x, ref bool z, ref bool sign) => sign ^= x);

    /// <summary>Controlled NOT.</summary>
    public StabilizerState Cnot(int control, int target)
    {
        CheckQubit(control);
        CheckQubit(target);
        if (control == target)
        {
            throw new ArgumentException("Qubit indices must be distinct.");
        }

        int cw = control >> 6, tw = target >> 6, cb = control & 63, tb = target & 63;
        foreach (var r in _rows)
        {
            ulong xc = r.X[cw] >> cb & 1, zc = r.Z[cw] >> cb & 1, xt = r.X[tw] >> tb & 1, zt = r.Z[tw] >> tb & 1;
            r.Negative ^= (xc & zt & (xt ^ zc ^ 1)) != 0;
            r.X[tw] ^= xc << tb;
            r.Z[cw] ^= zt << cb;
        }

        return this;
    }

    /// <summary>Controlled Z.</summary>
    public StabilizerState Cz(int control, int target) => H(target).Cnot(control, target).H(target);

    /// <summary>Swaps two qubits.</summary>
    public StabilizerState Swap(int a, int b) => a == b ? this : Cnot(a, b).Cnot(b, a).Cnot(a, b);

    /// <summary>Applies an error or correction given as a Pauli string.</summary>
    public StabilizerState Apply(PauliString pauli)
    {
        PauliString.Check(pauli.NumQubits, NumQubits);
        for (var q = 0; q < NumQubits; q++)
        {
            _ = pauli[q] switch { 'X' => X(q), 'Y' => Y(q), 'Z' => Z(q), _ => this };
        }

        return this;
    }

    /// <summary>
    /// Applies the gates of a circuit; only the identity, $X,Y,Z,H,S,S^\dagger$, CNOT, CZ and SWAP are accepted.
    /// </summary>
    /// <exception cref="NotSupportedException">The circuit contains another gate.</exception>
    public StabilizerState Apply(QuantumCircuit circuit)
    {
        ArgumentNullException.ThrowIfNull(circuit);
        PauliString.Check(circuit.NumQubits, NumQubits);
        var actions = circuit.Operations.Select(o => Translate(o.Gate, o.Qubits)).ToList();
        foreach (var action in actions)
        {
            action(this);
        }

        return this;
    }

    /// <summary>$\langle P\rangle$, which is $1$, $-1$ or $0$.</summary>
    public int Expectation(PauliString pauli)
    {
        PauliString.Check(pauli.NumQubits, NumQubits);
        return Anticommuting(pauli) >= 0 ? 0 : DeterministicSign(pauli);
    }

    /// <summary>The probability of reading <paramref name="outcome"/> ($0$ or $1$) on a qubit.</summary>
    public Rational ProbabilityOfQubit(int qubit, int outcome)
    {
        CheckOutcome(outcome);
        CheckQubit(qubit);
        var e = Expectation(PauliString.On(NumQubits, qubit, 'Z'));
        return e == 0 ? new Rational(1, 2) : (e > 0) == (outcome == 0) ? Rational.One : Rational.Zero;
    }

    /// <summary>The probability of the basis state given as a bit string, character $q$ for qubit $q$.</summary>
    public Rational Probability(string bits)
    {
        ArgumentNullException.ThrowIfNull(bits);
        PauliString.Check(bits.Length, NumQubits);
        var state = Clone();
        var halves = 0;
        for (var q = 0; q < NumQubits; q++)
        {
            var wanted = bits[q] switch { '0' => 0, '1' => 1, _ => throw new ArgumentException("Expected 0 or 1.", nameof(bits)) };
            var (outcome, random) = state.Measure(PauliString.On(NumQubits, q, 'Z'), wanted);
            if (random)
            {
                halves++;
            }
            else if (outcome != wanted)
            {
                return Rational.Zero;
            }
        }

        return new Rational(BigInteger.One, BigInteger.One << halves);
    }

    /// <summary>Measures a qubit in the computational basis and collapses the state.</summary>
    public int Measure(int qubit, Random? random = null)
    {
        CheckQubit(qubit);
        return Measure(PauliString.On(NumQubits, qubit, 'Z'), (random ?? Random.Shared).Next(2)).Outcome;
    }

    /// <summary>
    /// Measures a Pauli observable: outcome $0$ means eigenvalue $+1$. If the outcome is not determined, the state is projected
    /// onto <paramref name="ifRandom"/> and the flag says that both outcomes had probability $\tfrac12$.
    /// </summary>
    public (int Outcome, bool WasRandom) Measure(PauliString observable, int ifRandom)
    {
        CheckOutcome(ifRandom);
        PauliString.Check(observable.NumQubits, NumQubits);
        var p = Anticommuting(observable);
        if (p < 0)
        {
            return (DeterministicSign(observable) > 0 ? 0 : 1, false);
        }

        for (var i = 0; i < _rows.Length; i++)
        {
            if (i != p && i != p - NumQubits && !Commutes(_rows[i], observable))
            {
                Multiply(_rows[i], _rows[p]);
            }
        }

        _rows[p - NumQubits] = _rows[p];
        _rows[p] = new Row(observable.Xs.Length)
        {
            X = (ulong[])observable.Xs.Clone(),
            Z = (ulong[])observable.Zs.Clone(),
            Negative = observable.IsNegative ^ (ifRandom == 1),
        };
        return (ifRandom, true);
    }

    private delegate void Conjugation(ref bool x, ref bool z, ref bool negative);

    private StabilizerState Update(int qubit, Conjugation rule)
    {
        CheckQubit(qubit);
        int w = qubit >> 6, b = qubit & 63;
        foreach (var r in _rows)
        {
            bool x = (r.X[w] >> b & 1) != 0, z = (r.Z[w] >> b & 1) != 0, negative = r.Negative;
            rule(ref x, ref z, ref negative);
            r.X[w] = (r.X[w] & ~(1UL << b)) | ((x ? 1UL : 0) << b);
            r.Z[w] = (r.Z[w] & ~(1UL << b)) | ((z ? 1UL : 0) << b);
            r.Negative = negative;
        }

        return this;
    }

    private static Action<StabilizerState> Translate(QuantumGate gate, int[] q)
    {
        if (gate.NumQubits == 1)
        {
            if (gate.SameAs(QuantumGate.H)) { return s => s.H(q[0]); }
            if (gate.SameAs(QuantumGate.S)) { return s => s.S(q[0]); }
            if (gate.SameAs(QuantumGate.S.Adjoint())) { return s => s.SDagger(q[0]); }
            if (gate.SameAs(QuantumGate.X)) { return s => s.X(q[0]); }
            if (gate.SameAs(QuantumGate.Y)) { return s => s.Y(q[0]); }
            if (gate.SameAs(QuantumGate.Z)) { return s => s.Z(q[0]); }
            if (gate.SameAs(QuantumGate.Identity)) { return _ => { }; }
        }
        else if (gate.NumQubits == 2)
        {
            if (gate.SameAs(QuantumGate.CNOT)) { return s => s.Cnot(q[0], q[1]); }
            if (gate.SameAs(QuantumGate.CZ)) { return s => s.Cz(q[0], q[1]); }
            if (gate.SameAs(QuantumGate.SWAP)) { return s => s.Swap(q[0], q[1]); }
        }

        throw new NotSupportedException($"Gate '{gate.Name}' is not one of the supported Clifford gates.");
    }

    // Index of a stabilizer row that anticommutes with p, or -1.
    private int Anticommuting(PauliString p)
    {
        for (var i = NumQubits; i < _rows.Length; i++)
        {
            if (!Commutes(_rows[i], p))
            {
                return i;
            }
        }

        return -1;
    }

    // p commutes with every stabilizer, so +p or -p is the product of those whose destabilizer anticommutes with p.
    private int DeterministicSign(PauliString p)
    {
        var product = new Row(p.Xs.Length);
        for (var i = 0; i < NumQubits; i++)
        {
            if (!Commutes(_rows[i], p))
            {
                Multiply(product, _rows[NumQubits + i]);
            }
        }

        return product.Negative == p.IsNegative ? 1 : -1;
    }

    private static bool Commutes(Row r, PauliString p)
    {
        var parity = 0;
        for (var w = 0; w < r.X.Length; w++)
        {
            parity ^= BitOperations.PopCount((r.X[w] & p.Zs[w]) ^ (r.Z[w] & p.Xs[w]));
        }

        return (parity & 1) == 0;
    }

    // target := source * target, tracking the power of i (irrelevant phases only occur in destabilizer rows).
    private static void Multiply(Row target, Row source)
    {
        var exponent = (target.Negative ? 2 : 0) + (source.Negative ? 2 : 0);
        for (var w = 0; w < target.X.Length; w++)
        {
            ulong x1 = source.X[w], z1 = source.Z[w], x2 = target.X[w], z2 = target.Z[w];
            var plus = (x1 & z1 & z2 & ~x2) | (x1 & ~z1 & z2 & x2) | (~x1 & z1 & x2 & ~z2);
            var minus = (x1 & z1 & x2 & ~z2) | (x1 & ~z1 & z2 & ~x2) | (~x1 & z1 & x2 & z2);
            exponent += BitOperations.PopCount(plus) - BitOperations.PopCount(minus);
            target.X[w] = x1 ^ x2;
            target.Z[w] = z1 ^ z2;
        }

        target.Negative = (exponent & 3) == 2;
    }

    private void CheckQubit(int q)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(q);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(q, NumQubits);
    }

    private static void CheckOutcome(int outcome)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(outcome);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(outcome, 1);
    }
}

/// <summary>
/// A stabilizer code with one logical qubit and a syndrome table for the correctable single-qubit errors.
/// Syndrome bit $i$ is $1$ if the error anticommutes with generator $i$.
/// </summary>
public sealed class StabilizerCode
{
    private readonly Dictionary<string, PauliString> _decoder = [];

    private StabilizerCode(string name, string[] generators, string logicalX, string logicalZ, string errors)
    {
        Name = name;
        Generators = generators.Select(PauliString.Parse).ToList();
        LogicalX = PauliString.Parse(logicalX);
        LogicalZ = PauliString.Parse(logicalZ);
        _decoder[new string('0', generators.Length)] = PauliString.Identity(NumQubits);
        foreach (var pauli in errors)
        {
            for (var q = 0; q < NumQubits; q++)
            {
                var e = PauliString.On(NumQubits, q, pauli);
                _decoder.TryAdd(Syndrome(e), e);
            }
        }
    }

    /// <summary>The 3-qubit repetition code; it corrects one bit flip $X$ and no phase flip.</summary>
    public static StabilizerCode BitFlip3 { get; } = new("3-qubit bit flip", ["ZZI", "IZZ"], "XXX", "ZII", "X");

    /// <summary>The 5-qubit code; it corrects every single-qubit error.</summary>
    public static StabilizerCode Perfect5 { get; } = new("5-qubit", ["XZZXI", "IXZZX", "XIXZZ", "ZXIXZ"], "XXXXX", "ZZZZZ", "XYZ");

    /// <summary>The 7-qubit Steane code; it corrects every single-qubit error.</summary>
    public static StabilizerCode Steane7 { get; } = new(
        "7-qubit Steane", ["IIIXXXX", "IXXIIXX", "XIXIXIX", "IIIZZZZ", "IZZIIZZ", "ZIZIZIZ"], "XXXXXXX", "ZZZZZZZ", "XYZ");

    /// <summary>Name of the code.</summary>
    public string Name { get; }

    /// <summary>Stabilizer generators.</summary>
    public IReadOnlyList<PauliString> Generators { get; }

    /// <summary>The logical $X$.</summary>
    public PauliString LogicalX { get; }

    /// <summary>The logical $Z$.</summary>
    public PauliString LogicalZ { get; }

    /// <summary>Number of physical qubits.</summary>
    public int NumQubits => LogicalZ.NumQubits;

    /// <summary>The encoded state $|0_L\rangle$ or $|1_L\rangle$.</summary>
    public StabilizerState Encode(int logical = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(logical);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(logical, 1);
        var state = new StabilizerState(NumQubits);
        // |0...0> overlaps with |0_L>, so projecting onto the +1 eigenspaces never contradicts a determined outcome.
        foreach (var g in Generators.Append(LogicalZ))
        {
            state.Measure(g, 0);
        }

        return logical == 1 ? state.Apply(LogicalX) : state;
    }

    /// <summary>The syndrome of an error, one character per generator.</summary>
    public string Syndrome(PauliString error) => string.Concat(Generators.Select(g => g.CommutesWith(error) ? '0' : '1'));

    /// <summary>
    /// Measures the generators on a state and projects it accordingly. A code state with Pauli errors has a determined syndrome
    /// and stays unchanged; for any other state an undetermined outcome is drawn with probability $\tfrac12$ each.
    /// </summary>
    public string MeasureSyndrome(StabilizerState state, Random? random = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        return string.Concat(Generators.Select(g => state.Measure(g, (random ?? Random.Shared).Next(2)).Outcome == 0 ? '0' : '1'));
    }

    /// <summary>The Pauli operator that undoes the most likely error, or <c>null</c> for a syndrome outside the table.</summary>
    public PauliString? Correction(string syndrome) => _decoder.GetValueOrDefault(syndrome);
}
