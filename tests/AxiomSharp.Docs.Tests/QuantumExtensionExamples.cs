using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Quantum;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/quantum.md.</summary>
public class QuantumExtensionExamples
{
    [Fact]
    public void AngularMomentumSample()
    {
        #region AngularMomentumSample
        var half = new Rational(1, 2);
        var cg = AngularMomentum.ClebschGordan(half, half, half, -half, 0, 0);   // sqrt(1/2)
        var sixJ = AngularMomentum.Wigner6J(1, 1, 1, 1, 1, 1);                   // 1/6
        var states = AngularMomentum.Couple(half, half);                         // triplet and singlet
        var (jx, jy, jz, _, _) = AngularMomentum.SpinMatrices(1);
        #endregion

        Assert.Equal(new SignedRoot(1, half), cg);
        Assert.Equal(new SignedRoot(1, new Rational(1, 36)), sixJ);
        Assert.Equal(4, states.Count);
        Assert.Equal((3, 3, 3), (jx.GetLength(0), jy.GetLength(0), jz.GetLength(0)));
    }

    [Fact]
    public void Stabilizers()
    {
        #region Stabilizers
        var ghz = new StabilizerState(100).H(0);
        for (var q = 1; q < 100; q++)
        {
            ghz.Cnot(q - 1, q);
        }

        var half = ghz.Probability(new string('0', 100));               // 1/2

        var code = StabilizerCode.Steane7;
        var state = code.Encode().Apply(PauliString.On(7, 3, 'Y'));     // an error on qubit 3
        state.Apply(code.Correction(code.MeasureSyndrome(state))!);
        var logical = state.Expectation(code.LogicalZ);                 // +1
        #endregion

        Assert.Equal(new Rational(1, 2), half);
        Assert.Equal(1, logical);
    }

    [Fact]
    public void EntanglementMeasures()
    {
        #region EntanglementMeasures
        var rho = DensityMatrix.FromPure(new QuantumCircuit(2).H(0).Cnot(0, 1).Run());
        var verdict = Entanglement.PptTest(rho.ToArray(), 2, 2);    // Entangled
        var concurrence = Entanglement.Concurrence(rho);            // 1
        #endregion

        Assert.Equal(PptVerdict.Entangled, verdict);
        Assert.Equal(Rational.One, concurrence!.Evaluate(new Dictionary<string, Rational>()));
    }
}
