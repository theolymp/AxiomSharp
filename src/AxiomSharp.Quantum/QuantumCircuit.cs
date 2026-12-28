using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Quantum;

/// <summary>An ordered list of gates on specific qubits, simulated exactly.</summary>
public sealed class QuantumCircuit
{
    private readonly List<(QuantumGate Gate, int[] Qubits)> _ops = [];

    /// <summary>Creates an empty circuit on <paramref name="numQubits"/> qubits.</summary>
    public QuantumCircuit(int numQubits)
    {
        if (numQubits < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(numQubits));
        }

        NumQubits = numQubits;
    }

    internal IReadOnlyList<(QuantumGate Gate, int[] Qubits)> Operations => _ops;

    /// <summary>Number of qubits.</summary>
    public int NumQubits { get; }

    /// <summary>Number of gates.</summary>
    public int Count => _ops.Count;

    /// <summary>Appends <paramref name="gate"/> acting on <paramref name="qubits"/>.</summary>
    public QuantumCircuit Add(QuantumGate gate, params int[] qubits)
    {
        if (qubits.Length != gate.NumQubits)
        {
            throw new ArgumentException($"Gate '{gate.Name}' needs {gate.NumQubits} qubit indices.");
        }

        if (qubits.Any(q => q < 0 || q >= NumQubits))
        {
            throw new ArgumentOutOfRangeException(nameof(qubits));
        }

        _ops.Add((gate, (int[])qubits.Clone()));
        return this;
    }

    private QuantumCircuit Each(QuantumGate gate, int[] qubits)
    {
        foreach (var q in qubits)
        {
            Add(gate, q);
        }

        return this;
    }

    /// <summary>Appends a Hadamard on each listed qubit: <c>H(0, 1, 2)</c>.</summary>
    public QuantumCircuit H(params int[] qubits) => Each(QuantumGate.H, qubits);

    /// <summary>Appends a Pauli-X on each listed qubit.</summary>
    public QuantumCircuit X(params int[] qubits) => Each(QuantumGate.X, qubits);

    /// <summary>Appends a Pauli-Y on each listed qubit.</summary>
    public QuantumCircuit Y(params int[] qubits) => Each(QuantumGate.Y, qubits);

    /// <summary>Appends a Pauli-Z on each listed qubit.</summary>
    public QuantumCircuit Z(params int[] qubits) => Each(QuantumGate.Z, qubits);

    /// <summary>Appends an S gate (phase $\pi/2$) on each listed qubit.</summary>
    public QuantumCircuit S(params int[] qubits) => Each(QuantumGate.S, qubits);

    /// <summary>Appends a T gate (phase $\pi/4$) on each listed qubit.</summary>
    public QuantumCircuit T(params int[] qubits) => Each(QuantumGate.T, qubits);

    /// <summary>Appends a CNOT.</summary>
    public QuantumCircuit Cnot(int control, int target) => Add(QuantumGate.CNOT, control, target);

    /// <summary>Appends a controlled-Z.</summary>
    public QuantumCircuit Cz(int control, int target) => Add(QuantumGate.CZ, control, target);

    /// <summary>Appends a SWAP.</summary>
    public QuantumCircuit Swap(int a, int b) => Add(QuantumGate.SWAP, a, b);

    /// <summary>Appends a Toffoli (CCNOT).</summary>
    public QuantumCircuit Toffoli(int control1, int control2, int target) => Add(QuantumGate.Toffoli, control1, control2, target);

    /// <summary>Runs the circuit on <paramref name="state"/>.</summary>
    public QuantumState Run(QuantumState state)
    {
        if (state.NumQubits != NumQubits)
        {
            throw new ArgumentException("State size does not match the circuit.");
        }

        foreach (var (g, q) in _ops)
        {
            state = state.Apply(g, q);
        }

        return state;
    }

    /// <summary>Runs the circuit on $|0\ldots0\rangle$.</summary>
    public QuantumState Run() => Run(QuantumState.Zero(NumQubits));

    /// <summary>The unitary of the whole circuit (columns are the images of the basis states).</summary>
    public QuantumGate ToGate()
    {
        var d = 1 << NumQubits;
        var m = Amplitude.Filled(d, d);
        for (var c = 0; c < d; c++)
        {
            var s = Run(QuantumState.Basis(NumQubits, c));
            for (var r = 0; r < d; r++)
            {
                m[r, c] = s[r];
            }
        }
        return new QuantumGate($"circuit[{_ops.Count}]", m);
    }
}
