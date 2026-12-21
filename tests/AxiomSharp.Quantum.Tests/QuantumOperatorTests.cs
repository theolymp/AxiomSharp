using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Quantum.Tests;

/// <summary>Operator and bit-string short forms agree with the explicit API.</summary>
public class QuantumOperatorTests
{
    [Fact]
    public void Ket_ReadsBitStringWithQubit0First()
    {
        // |101> = |1>|0>|1> has index 1*4 + 0*2 + 1 = 5
        Assert.Equal(QuantumState.Basis(3, 5), QuantumState.Ket("101"));
        Assert.Equal(QuantumState.One(), QuantumState.Ket("1"));
        Assert.Throws<ArgumentException>(() => QuantumState.Ket("102"));
        Assert.Throws<ArgumentException>(() => QuantumState.Ket(""));
    }

    [Fact]
    public void GateTimesState_EqualsApply()
    {
        var viaOperator = QuantumGate.X * QuantumState.Ket("0");
        Assert.Equal(QuantumState.One(), viaOperator);
        var bell = QuantumGate.CNOT * (QuantumGate.H ^ QuantumGate.Identity) * QuantumState.Ket("00");
        Assert.Equal(QuantumState.Bell(0), bell);
    }

    [Fact]
    public void GateProduct_RightFactorActsFirst()
    {
        // Z X |0> = Z|1> = -|1>, whereas X Z |0> = X|0> = |1>: the order matters, and b * a means "a first"
        var zx = QuantumGate.Z * QuantumGate.X * QuantumState.Ket("0");
        Assert.Equal(-CyclotomicNumber.One, zx[1]);
        var xz = QuantumGate.X * QuantumGate.Z * QuantumState.Ket("0");
        Assert.Equal(CyclotomicNumber.One, xz[1]);
        var composed = QuantumGate.Compose(QuantumGate.X, QuantumGate.Z) * QuantumState.Ket("0");   // X first, then Z
        Assert.Equal(zx, composed);
    }

    [Fact]
    public void Adjoint_IsInverse()
    {
        // S^† S = I
        var id = ~QuantumGate.S * QuantumGate.S;
        Assert.Equal(CyclotomicNumber.One, id[0, 0]);
        Assert.Equal(CyclotomicNumber.One, id[1, 1]);
        Assert.Equal(CyclotomicNumber.Zero, id[0, 1]);
    }

    [Fact]
    public void Tensor_OfStatesAndGates()
    {
        Assert.Equal(QuantumState.Ket("01"), QuantumState.Ket("0") ^ QuantumState.Ket("1"));
        var xi = QuantumGate.X ^ QuantumGate.Identity;               // flips qubit 0
        Assert.Equal(QuantumState.Ket("10"), xi * QuantumState.Ket("00"));
    }

    [Fact]
    public void Circuit_MultiQubitShortForms()
    {
        // H on all three qubits = uniform superposition: every outcome has probability 1/8
        var s = new QuantumCircuit(3).H(0, 1, 2).Run();
        Assert.All(s.Probabilities(), p => Assert.Equal(new Rational(1, 8), p));
        // Toffoli flips the target when both controls are 1: |110> -> |111>
        var t = new QuantumCircuit(3).X(0, 1).Toffoli(0, 1, 2).Run();
        Assert.Equal(QuantumState.Ket("111"), t);
        var sw = new QuantumCircuit(2).X(0).Swap(0, 1).Run();
        Assert.Equal(QuantumState.Ket("01"), sw);
        // CZ on |11> gives -|11>
        var cz = new QuantumCircuit(2).X(0, 1).Cz(0, 1).Run();
        Assert.Equal(-CyclotomicNumber.One, cz[3]);
    }
}
