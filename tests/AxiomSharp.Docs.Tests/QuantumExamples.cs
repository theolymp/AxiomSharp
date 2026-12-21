using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Quantum;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/quantum.md.</summary>
public class QuantumExamples
{
    [Fact]
    public void HadamardOnZero()
    {
        #region HadamardOnZero
        // short form: gate * ket, written like H|0> on paper; Ket("0") is |0>
        var plus = QuantumGate.H * QuantumState.Ket("0");           // (|0> + |1>)/sqrt 2
        // explicit form: apply a gate to chosen qubits of a register
        var explicitPlus = QuantumState.Zero(1).Apply(QuantumGate.H, 0);

        CyclotomicNumber amplitude = plus[0];                       // (1/2) sqrt 2, exact
        Rational p0 = plus.Probability(0);                          // 1/2
        var back = QuantumGate.H * plus;                            // H·H = I: returns |0>
        var same = (QuantumGate.H * QuantumGate.H) * plus;          // gates multiply like matrices (right factor first)
        QuantumGate hAdjoint = ~QuantumGate.H;                      // adjoint U†; H is self-adjoint, so H† = H
        QuantumState ket101 = QuantumState.Ket("1") ^ QuantumState.Ket("0") ^ QuantumState.Ket("1");   // |101> by tensor product
        #endregion

        Assert.Equal(plus, explicitPlus);
        Assert.Equal(plus, same);
        Assert.Equal(QuantumState.Plus(), plus);
        Assert.Equal(QuantumState.Basis(3, 5), ket101);
        Assert.Equal(QuantumState.Ket("101"), ket101);
        Assert.Equal(QuantumGate.H[1, 1], hAdjoint[1, 1]);

        Assert.Equal(new Rational(1, 2), p0);
        Assert.Equal(QuantumState.Zero(1), back);
        Assert.Equal(CyclotomicNumber.Sqrt(2) / 2, amplitude);
    }

    [Fact]
    public void BellState()
    {
        #region BellState
        // |00> -> H on qubit 0 -> CNOT(control 0, target 1)
        var bell = new QuantumCircuit(2).H(0).Cnot(0, 1).Run();
        // short form with gate operators on the whole register: CNOT · (H ⊗ I) |00>
        var viaOperators = QuantumGate.CNOT * (QuantumGate.H ^ QuantumGate.Identity) * QuantumState.Ket("00");

        int schmidtRank = bell.SchmidtRank(0);                       // 2: entangled
        var rhoA = bell.ReducedDensityMatrix(0);                     // I/2
        Rational purity = rhoA.Purity;                               // 1/2
        double entropy = rhoA.VonNeumannEntropy();                   // 1 bit
        bool globalPure = bell.ToDensityMatrix().IsPure;             // true
        #endregion

        Assert.Equal(QuantumState.Bell(0), bell);
        Assert.Equal(bell, viaOperators);
        Assert.Equal(2, schmidtRank);
        Assert.Equal(new Rational(1, 2), purity);
        Assert.Equal(1.0, entropy, 12);
        Assert.True(globalPure);
    }

    [Fact]
    public void FieldsAndRotations()
    {
        #region FieldsAndRotations
        // H (needs sqrt 2) on the W state (needs sqrt 3): amplitudes in Q(sqrt 2, sqrt 3)
        var hw = QuantumState.W(3).Apply(QuantumGate.H, 0);
        CyclotomicNumber a000 = hw[0];                                  // 1/sqrt 6 = (1/6) sqrt 6

        // Rx(pi/4)|0> = cos(pi/8)|0> - i sin(pi/8)|1>: an irrational probability, exact as a field element
        var rotated = QuantumState.Zero(1).Apply(QuantumGate.Rx(1.Over(4)), 0);
        CyclotomicNumber p0 = rotated.ExactProbability(0);              // (2 + sqrt 2)/4
        Rational p0Approx = rotated.ApproximateProbability(0, 10);      // 0.8535533906 (10 decimals)

        // phase estimation of T|1> = e^{2 pi i/8}|1> with 3 counting qubits: outcome 001 with probability 1
        var (_, outcomes) = QuantumAlgorithms.PhaseEstimation(QuantumGate.T, QuantumState.One(), 3);
        CyclotomicNumber p001 = outcomes[1];                            // 1
        #endregion

        Assert.Equal(CyclotomicNumber.Sqrt(new Rational(1, 6)), a000);
        Assert.Equal((2 + CyclotomicNumber.Sqrt(2)) / 4, p0);
        Assert.True(Rational.Abs(p0Approx - new Rational(8535533906, 10_000_000_000)) < new Rational(1, 10_000_000_000));
        Assert.Equal(CyclotomicNumber.One, p001);
    }

    [Fact]
    public void DeutschJozsaExample()
    {
        #region DeutschJozsa
        var constant = QuantumAlgorithms.DeutschJozsa(_ => true, 3);
        var balanced = QuantumAlgorithms.DeutschJozsa(x => x >= 4, 3);   // f(x) = highest bit of x

        // constant: P(|000>) = 1; balanced: P(|000>) = 0 (exactly, not approximately)
        Rational pConstant = constant.ProbabilityAllZero;
        Rational pBalanced = balanced.ProbabilityAllZero;
        #endregion

        Assert.True(constant.IsConstant);
        Assert.False(balanced.IsConstant);
        Assert.Equal(Rational.One, pConstant);
        Assert.Equal(Rational.Zero, pBalanced);
    }

    [Fact]
    public void GroverExample()
    {
        #region Grover
        // 4 items, item 2 marked: one iteration finds it with probability exactly 1
        var one = QuantumAlgorithms.Grover(x => x == 2, 2);
        Rational p = one.Probability(2);

        // 8 items: after 2 iterations the marked item has probability 121/128
        var two = QuantumAlgorithms.Grover(x => x == 5, 3);
        Rational p8 = two.Probability(5);
        #endregion

        Assert.Equal(Rational.One, p);
        Assert.Equal(new Rational(121, 128), p8);
    }

    [Fact]
    public void ShorExample()
    {
        #region Shor
        // Order finding for a = 7 mod 15 with t = 8 counting qubits (Q = 256): the order is r = 4, so the counting
        // register shows the four outcomes c = 0, 64, 128, 192, each with probability exactly 1/4.
        OrderFindingResult of = QuantumAlgorithms.OrderFinding(7, 15);
        CyclotomicNumber p64 = of.OutcomeProbabilities[64];          // 1/4
        // 64/256 = 1/4 and 192/256 = 3/4 reveal r = 4; 0 and 128/256 = 1/2 do not: one run succeeds with probability 1/2
        CyclotomicNumber success = of.SuccessProbability;           // 1/2

        // The whole algorithm: 7^2 = 49 ≡ 4 (mod 15), gcd(4 - 1, 15) = 3
        ShorResult shor = QuantumAlgorithms.Shor(15, a: 7);         // 15 = 3 * 5, Order = 4
        #endregion

        Assert.Equal(CyclotomicNumber.Of(new Rational(1, 4)), p64);
        Assert.Equal(CyclotomicNumber.Of(new Rational(1, 2)), success);
        Assert.Equal((3, 5, 4), (shor.Factor1, shor.Factor2, shor.Order));
    }
}
