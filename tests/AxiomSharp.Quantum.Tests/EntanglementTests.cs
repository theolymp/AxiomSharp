using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Quantum;

namespace AxiomSharp.Quantum.Tests;

public class EntanglementTests
{
    private static double Value(Expression e) => e.Evaluate(new Dictionary<string, Rational>()).ToDouble();

    // Two-qubit Werner state p |psi-><psi-| + (1 - p)/4.
    private static CyclotomicNumber[,] Werner(Rational p)
    {
        var rho = new CyclotomicNumber[4, 4];
        for (var i = 0; i < 4; i++)
        {
            for (var j = 0; j < 4; j++) { rho[i, j] = CyclotomicNumber.Of(i == j ? (Rational.One - p) / new Rational(4) : Rational.Zero); }
        }

        var half = CyclotomicNumber.Of(p / new Rational(2));
        rho[1, 1] += half;
        rho[2, 2] += half;
        rho[1, 2] -= half;
        rho[2, 1] -= half;
        return rho;
    }

    [Fact]
    public void WernerStatesAreEntangledAboveOneThird()
    {
        // Smallest eigenvalue of the partial transpose is (1 - 3p)/4.
        Assert.Equal(PptVerdict.Separable, Entanglement.PptTest(Werner(new Rational(1, 3)), 2, 2));
        Assert.Equal(PptVerdict.Entangled, Entanglement.PptTest(Werner(new Rational(34, 100)), 2, 2));
        Assert.Equal(PptVerdict.Separable, Entanglement.PptTest(Werner(0), 2, 2));
        Assert.Throws<ArgumentException>(() => Entanglement.PptTest(Werner(2), 2, 2));
        var mixed = new CyclotomicNumber[9, 9];
        for (var i = 0; i < 9; i++)
        {
            for (var j = 0; j < 9; j++) { mixed[i, j] = CyclotomicNumber.Of(i == j ? new Rational(1, 9) : Rational.Zero); }
        }

        Assert.Equal(PptVerdict.Inconclusive, Entanglement.PptTest(mixed, 3, 3));
    }

    [Fact]
    public void ConcurrenceValues()
    {
        var bell = new QuantumCircuit(2).H(0).Cnot(0, 1).Run();
        Assert.Equal(1.0, Value(Entanglement.Concurrence(DensityMatrix.FromPure(bell))!), 12);
        var product = new QuantumCircuit(2).H(0).H(1).Run();
        Assert.Equal(0.0, Value(Entanglement.Concurrence(DensityMatrix.FromPure(product))!), 12);
        // Mixture of a Bell state (weight 3/4) and |01> (weight 1/4): X state, C = 3/4.
        var mixture = DensityMatrix.Mixture((new Rational(3, 4), bell), (new Rational(1, 4), QuantumState.Basis(2, 1)));
        Assert.Equal(0.75, Value(Entanglement.Concurrence(mixture)!), 12);
        // Bell-diagonal with four rational weights: C = 2 max - 1.
        var psi = new QuantumCircuit(2).X(1).H(0).Cnot(0, 1).Run();
        var phiMinus = new QuantumCircuit(2).X(0).H(0).Cnot(0, 1).Run();
        var psiMinus = new QuantumCircuit(2).X(0).X(1).H(0).Cnot(0, 1).Run();
        var diagonal = DensityMatrix.Mixture(
            (new Rational(7, 10), bell), (new Rational(1, 10), psi), (new Rational(1, 10), phiMinus), (new Rational(1, 10), psiMinus));
        Assert.Equal(0.4, Value(Entanglement.Concurrence(diagonal)!), 12);
    }

    [Fact]
    public void ConcurrenceRejectsNonPositiveMatrices()
    {
        var m = new CyclotomicNumber[4, 4];
        for (var i = 0; i < 4; i++)
        {
            for (var j = 0; j < 4; j++) { m[i, j] = CyclotomicNumber.Of(i != j || i == 3 ? Rational.Zero : i == 2 ? -1 : 1); }
        }

        Assert.Throws<ArgumentException>(() => Entanglement.Concurrence(new DensityMatrix(m)));
    }

    [Fact]
    public void ConcurrenceOfEqualIrrationalEigenvaluesIsZero()
    {
        // diag(a, 0, 0, 1 - a): rho times its spin flip is diag(a(1-a), 0, 0, a(1-a)), so the two roots cancel.
        foreach (var a in new[] { CyclotomicNumber.Sqrt(new Rational(1, 2)), CyclotomicNumber.Sqrt(new Rational(1, 3)) })
        {
            var m = new CyclotomicNumber[4, 4];
            for (var i = 0; i < 4; i++)
            {
                for (var j = 0; j < 4; j++) { m[i, j] = CyclotomicNumber.Zero; }
            }

            m[0, 0] = a;
            m[3, 3] = CyclotomicNumber.One - a;
            var c = Entanglement.Concurrence(new DensityMatrix(m))!;
            Assert.Equal(Expression.Constant(Rational.Zero), c);
        }
    }
}
