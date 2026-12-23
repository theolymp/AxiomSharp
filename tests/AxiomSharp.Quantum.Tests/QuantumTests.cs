using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Quantum;

namespace AxiomSharp.Quantum.Tests;

public class QuantumTests
{
    private static CyclotomicNumber R(long n, long d = 1) => CyclotomicNumber.Of(new Rational(n, d));
    private static readonly CyclotomicNumber InvSqrt2 = CyclotomicNumber.InverseSqrt(new Rational(2));

    [Fact]
    public void Hadamard_Squared_IsIdentity()
    {
        // H^2 = (1/2) [[1+1, 1-1],[1-1, 1+1]] = I  (the sqrt2 factors multiply to 1/2 exactly)
        var hh = QuantumGate.Compose(QuantumGate.H, QuantumGate.H);
        for (var i = 0; i < 2; i++)
        {
            for (var j = 0; j < 2; j++)
            {
                Assert.Equal(i == j ? CyclotomicNumber.One : CyclotomicNumber.Zero, hh[i, j]);
            }
        }
    }

    [Fact]
    public void Hadamard_ActsOnZero_GivesPlus()
    {
        var plus = QuantumState.Zero(1).Apply(QuantumGate.H, 0);
        Assert.Equal(QuantumState.Plus(), plus);
        Assert.Equal(InvSqrt2, plus[0]);
        Assert.Equal(new Rational(1, 2), plus.Probability(0));
    }

    [Fact]
    public void PauliAlgebra_XYEqualsIZ_AndSquaresAreIdentity()
    {
        // XY = iZ: [[0,1],[1,0]]·[[0,-i],[i,0]] = [[i,0],[0,-i]] = i·diag(1,-1)
        var xy = QuantumGate.Compose(QuantumGate.Y, QuantumGate.X); // X applied after Y => X·Y
        Assert.Equal(CyclotomicNumber.I, xy[0, 0]);
        Assert.Equal(-CyclotomicNumber.I, xy[1, 1]);
        var yy = QuantumGate.Compose(QuantumGate.Y, QuantumGate.Y);
        Assert.Equal(CyclotomicNumber.One, yy[0, 0]);
        Assert.Equal(CyclotomicNumber.Zero, yy[0, 1]);
    }

    [Fact]
    public void T_Squared_IsS_AndS_Squared_IsZ()
    {
        // T = diag(1, e^{i pi/4}); (e^{i pi/4})^2 = i
        var tt = QuantumGate.Compose(QuantumGate.T, QuantumGate.T);
        Assert.Equal(QuantumGate.S[1, 1], tt[1, 1]);
        var ss = QuantumGate.Compose(QuantumGate.S, QuantumGate.S);
        Assert.Equal(QuantumGate.Z[1, 1], ss[1, 1]);
    }

    [Fact]
    public void Adjoint_IsInverse()
    {
        var u = QuantumGate.Compose(QuantumGate.T.Adjoint(), QuantumGate.T);
        Assert.Equal(CyclotomicNumber.One, u[1, 1]);
        Assert.Equal(QuantumGate.S[1, 1].Conjugate(), QuantumGate.Sdg[1, 1]);
    }

    [Fact]
    public void NonUnitaryMatrix_IsRejected()
    {
        var m = new[,] { { R(1), R(1) }, { R(0), R(1) } };
        Assert.Throws<ArgumentException>(() => new QuantumGate("bad", m));
    }

    [Fact]
    public void Bell_State_FromHadamardAndCnot()
    {
        // |00> -H on qubit 0-> (|00>+|10>)/sqrt2 -CNOT(0,1)-> (|00>+|11>)/sqrt2
        var bell = new QuantumCircuit(2).H(0).Cnot(0, 1).Run();
        Assert.Equal(QuantumState.Bell(0), bell);
        Assert.Equal(new Rational(1, 2), bell.Probability(0));
        Assert.Equal(Rational.Zero, bell.Probability(1));
        Assert.Equal(new Rational(1, 2), bell.Probability(3));
    }

    [Fact]
    public void Bell_State_IsEntangled_WithMaximallyMixedReducedState()
    {
        var bell = QuantumState.Bell(0);
        Assert.Equal(2, bell.SchmidtRank(0));
        Assert.True(bell.IsEntangled());
        // rho_A = Tr_B |Phi+><Phi+| = I/2: purity 1/2, entropy 1 bit
        var rhoA = bell.ReducedDensityMatrix(0);
        Assert.Equal(new Rational(1, 2), rhoA.Purity);
        Assert.Equal(R(1, 2), rhoA[0, 0]);
        Assert.Equal(CyclotomicNumber.Zero, rhoA[0, 1]);
        Assert.Equal(1.0, rhoA.VonNeumannEntropy(), 12);
        // the global state is pure
        Assert.True(bell.ToDensityMatrix().IsPure);
    }

    [Fact]
    public void ProductState_IsNotEntangled()
    {
        var s = QuantumState.Plus().TensorProduct(QuantumState.Zero(1));
        Assert.Equal(1, s.SchmidtRank(0));
        Assert.False(s.IsEntangled());
        Assert.True(s.ReducedDensityMatrix(0).IsPure);
    }

    [Fact]
    public void AllBellStates_AreOrthonormal()
    {
        for (var a = 0; a < 4; a++)
        {
            for (var b = 0; b < 4; b++)
            {
                Assert.Equal(a == b ? CyclotomicNumber.One : CyclotomicNumber.Zero, QuantumState.Bell(a).InnerProduct(QuantumState.Bell(b)));
            }
        }
    }

    [Fact]
    public void Cnot_TruthTable()
    {
        // basis index = 2*control + target; CNOT: 00->00, 01->01, 10->11, 11->10
        Assert.Equal(QuantumState.Basis(2, 0), QuantumState.Basis(2, 0).Apply(QuantumGate.CNOT, 0, 1));
        Assert.Equal(QuantumState.Basis(2, 1), QuantumState.Basis(2, 1).Apply(QuantumGate.CNOT, 0, 1));
        Assert.Equal(QuantumState.Basis(2, 3), QuantumState.Basis(2, 2).Apply(QuantumGate.CNOT, 0, 1));
        Assert.Equal(QuantumState.Basis(2, 2), QuantumState.Basis(2, 3).Apply(QuantumGate.CNOT, 0, 1));
        // control and target swapped via qubit list: now qubit 1 controls qubit 0
        Assert.Equal(QuantumState.Basis(2, 3), QuantumState.Basis(2, 1).Apply(QuantumGate.CNOT, 1, 0));
    }

    [Fact]
    public void Controlled_X_EqualsCnot_AndToffoliIsControlledCnot()
    {
        var cx = QuantumGate.X.Controlled();
        for (var i = 0; i < 4; i++)
        {
            for (var j = 0; j < 4; j++)
            {
                Assert.Equal(QuantumGate.CNOT[i, j], cx[i, j]);
            }
        }

        var ccx = QuantumGate.CNOT.Controlled();
        for (var i = 0; i < 8; i++)
        {
            for (var j = 0; j < 8; j++)
            {
                Assert.Equal(QuantumGate.Toffoli[i, j], ccx[i, j]);
            }
        }
    }

    [Fact]
    public void Swap_IsThreeCnots()
    {
        // SWAP = CNOT(0,1) CNOT(1,0) CNOT(0,1)
        var g = new QuantumCircuit(2).Cnot(0, 1).Cnot(1, 0).Cnot(0, 1).ToGate();
        for (var i = 0; i < 4; i++)
        {
            for (var j = 0; j < 4; j++)
            {
                Assert.Equal(QuantumGate.SWAP[i, j], g[i, j]);
            }
        }
    }

    [Fact]
    public void Hzh_EqualsX()
    {
        // H Z H = X (Hadamard exchanges the X and Z bases)
        var c = new QuantumCircuit(1).H(0).Z(0).H(0).ToGate();
        for (var i = 0; i < 2; i++)
        {
            for (var j = 0; j < 2; j++)
            {
                Assert.Equal(QuantumGate.X[i, j], c[i, j]);
            }
        }
    }

    [Fact]
    public void Ghz_And_W_States()
    {
        var ghz = new QuantumCircuit(3).H(0).Cnot(0, 1).Cnot(1, 2).Run();
        Assert.Equal(QuantumState.Ghz(3), ghz);
        Assert.Equal(new Rational(1, 2), ghz.ProbabilityOfQubit(2, 1));
        // measuring qubit 2 collapses qubit 0: GHZ correlations
        Assert.Equal(Rational.One, ghz.Collapse(2, 1).ProbabilityOfQubit(0, 1));

        var w = QuantumState.W(3);
        Assert.Equal(new Rational(1, 3), w.Probability(4));
        Assert.Equal(new Rational(1, 3), w.Probability(2));
        Assert.Equal(new Rational(1, 3), w.Probability(1));
        Assert.True(w.IsEntangled());
        // W state: tracing out one qubit leaves a mixed 2-qubit state
        Assert.Equal(new Rational(5, 9), w.ReducedDensityMatrix(0, 1).Purity); // eigenvalues 2/3 and 1/3: 4/9 + 1/9
    }

    [Fact]
    public void Collapse_OfBell_FixesOtherQubit()
    {
        var after = QuantumState.Bell(0).Collapse(0, 1);
        Assert.Equal(QuantumState.Basis(2, 3), after);
    }

    [Fact]
    public void DensityMatrix_MaximallyMixed_And_Mixture()
    {
        var mm = DensityMatrix.MaximallyMixed(2);
        Assert.Equal(new Rational(1, 4), mm.Purity);
        Assert.Equal(2.0, mm.VonNeumannEntropy(), 12);
        // 1/2|0><0| + 1/2|1><1| = I/2 is the same as the mixture of |+> and |-> (different ensembles, same state)
        var m1 = DensityMatrix.Mixture((new Rational(1, 2), QuantumState.Basis(1, 0)), (new Rational(1, 2), QuantumState.Basis(1, 1)));
        var m2 = DensityMatrix.Mixture((new Rational(1, 2), QuantumState.Plus()), (new Rational(1, 2), QuantumState.Minus()));
        for (var i = 0; i < 2; i++)
        {
            for (var j = 0; j < 2; j++)
            {
                Assert.Equal(m1[i, j], m2[i, j]);
            }
        }
    }

    [Fact]
    public void DensityMatrix_Unitary_And_Expectation()
    {
        // |+><+| has <X> = 1, <Z> = 0
        var rho = QuantumState.Plus().ToDensityMatrix();
        Assert.Equal(CyclotomicNumber.One, rho.Expectation(QuantumGate.X));
        Assert.Equal(CyclotomicNumber.Zero, rho.Expectation(QuantumGate.Z));
        // H maps |0><0| to |+><+|
        var evolved = QuantumState.Zero(1).ToDensityMatrix().ApplyUnitary(QuantumGate.H, 0);
        for (var i = 0; i < 2; i++)
        {
            for (var j = 0; j < 2; j++)
            {
                Assert.Equal(rho[i, j], evolved[i, j]);
            }
        }

        Assert.Equal(CyclotomicNumber.One, evolved.Fidelity(QuantumState.Plus()));
    }

    [Fact]
    public void BitFlipChannel_MixesState()
    {
        // Bit-flip channel with p = 1/2: Kraus operators I/sqrt2 and X/sqrt2.
        var s = InvSqrt2;
        var k0 = new[,] { { s, CyclotomicNumber.Zero }, { CyclotomicNumber.Zero, s } };
        var k1 = new[,] { { CyclotomicNumber.Zero, s }, { s, CyclotomicNumber.Zero } };
        var rho = QuantumState.Zero(1).ToDensityMatrix().ApplyChannel([k0, k1]);
        // 1/2 |0><0| + 1/2 |1><1| = I/2
        Assert.Equal(new Rational(1, 2), rho.Purity);
        Assert.Throws<ArgumentException>(() => rho.ApplyChannel([k0]));
    }

    [Fact]
    public void Qft_Matches_DefinitionAndIsUnitary()
    {
        // QFT_1 = H
        var f1 = QuantumGate.Qft(1);
        for (var i = 0; i < 2; i++)
        {
            for (var j = 0; j < 2; j++)
            {
                Assert.Equal(QuantumGate.H[i, j], f1[i, j]);
            }
        }
        // QFT_2 on |1>: (1/2)(1, i, -1, -i)
        var s = QuantumState.Basis(2, 1).Apply(QuantumGate.Qft(2));
        Assert.Equal(R(1, 2) * CyclotomicNumber.I, s[1]);
        Assert.Equal(R(-1, 2), s[2]);
        // construction itself checked unitarity; for n=3 too
        Assert.Equal(3, QuantumGate.Qft(3).NumQubits);
        // QFT_4 on |1>: amplitudes zeta_16^k / 4, so the amplitude of |1> is (cos(pi/8) + i sin(pi/8))/4
        var q4 = QuantumState.Basis(4, 1).Apply(QuantumGate.Qft(4));
        Assert.Equal(new Rational(1, 4) * CyclotomicNumber.RootOfUnity(1, 16), q4[1]);
        Assert.All(Enumerable.Range(0, 16), k => Assert.Equal(new Rational(1, 16), q4.Probability(k)));
    }

    [Fact]
    public void DeutschJozsa_DistinguishesConstantFromBalanced()
    {
        // amplitude of |0..0> = (1/2^n) sum_x (-1)^f(x): constant -> ±1, balanced -> 0
        var c0 = QuantumAlgorithms.DeutschJozsa(_ => false, 3);
        Assert.True(c0.IsConstant);
        Assert.Equal(Rational.One, c0.ProbabilityAllZero);
        var c1 = QuantumAlgorithms.DeutschJozsa(_ => true, 3);
        Assert.True(c1.IsConstant);
        var parity = QuantumAlgorithms.DeutschJozsa(x => (System.Numerics.BitOperations.PopCount((uint)x) & 1) == 1, 3);
        Assert.False(parity.IsConstant);
        Assert.Equal(Rational.Zero, parity.ProbabilityAllZero);
        var msb = QuantumAlgorithms.DeutschJozsa(x => x >= 4, 3);
        Assert.False(msb.IsConstant);
        Assert.Throws<ArgumentException>(() => QuantumAlgorithms.DeutschJozsa(x => x == 0, 3));
    }

    [Fact]
    public void BernsteinVazirani_RecoversSecret()
    {
        for (var secret = 0; secret < 16; secret++)
        {
            Assert.Equal(secret, QuantumAlgorithms.BernsteinVazirani(secret, 4));
        }
    }

    [Fact]
    public void Grover_FourItems_OneIteration_IsCertain()
    {
        // N=4, M=1: sin(3θ) = 1 with sin θ = 1/2, so one iteration gives probability exactly 1
        Assert.Equal(1, QuantumAlgorithms.GroverIterations(2, 1));
        var s = QuantumAlgorithms.Grover(x => x == 2, 2);
        Assert.Equal(Rational.One, s.Probability(2));
        Assert.Equal(QuantumState.Basis(2, 2), s);
    }

    [Fact]
    public void Grover_EightItems_TwoIterations_Probability()
    {
        // N=8, M=1: sin θ = 1/√8; after k iterations P = sin²((2k+1)θ).
        var s = QuantumAlgorithms.Grover(x => x == 5, 3);
        // independent derivation: cos2θ = 1 - 2/8 = 3/4, sin2θ = √7/4; P_k = sin²((2k+1)θ); for k=2 use sin5θ = 5sinθ - 20sin³θ + 16sin⁵θ
        // with sinθ² = 1/8: sin²5θ = (1/8)(5 - 20/8 + 16/64)² = (1/8)(11/4)² = 121/128
        Assert.Equal(new Rational(121, 128), s.Probability(5));
        Assert.Equal(Rational.One, s.Probabilities().Aggregate(Rational.Zero, (a, p) => a + p));
    }

    [Fact]
    public void ToMatrix_ProducesSymbolicHadamard()
    {
        var m = QuantumGate.H.ToMatrix();
        Assert.Equal(2, m.Rows);
    }

    [Fact]
    public void UnnormalizedState_IsRejected_AndNormalizedOnRequest()
    {
        Assert.Throws<ArgumentException>(() => new QuantumState([R(1), R(1)]));
        var s = QuantumState.FromUnnormalized(R(1), R(1));
        Assert.Equal(QuantumState.Plus(), s);
        // (3, 4i) has norm 5
        var t = QuantumState.FromUnnormalized(R(3), R(4) * CyclotomicNumber.I);
        Assert.Equal(new Rational(9, 25), t.Probability(0));
    }
}
