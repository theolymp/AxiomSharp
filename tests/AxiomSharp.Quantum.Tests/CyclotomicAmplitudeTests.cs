using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Quantum;

namespace AxiomSharp.Quantum.Tests;

/// <summary>Amplitudes in fields with several surds and roots of unity, rotation gates, the general QFT, entropies, phase estimation.</summary>
public class CyclotomicAmplitudeTests
{
    private static CyclotomicNumber Sqrt(long n, long d = 1) => CyclotomicNumber.Sqrt(new Rational(n, d));
    private static CyclotomicNumber Zeta(int k, int n) => CyclotomicNumber.RootOfUnity(k, n);
    private static readonly CyclotomicNumber I = CyclotomicNumber.I;

    [Fact]
    public void Surds_MultiplyAndInvert()
    {
        Assert.Equal(Sqrt(6), Sqrt(2) * Sqrt(3));
        Assert.Equal(CyclotomicNumber.Of(-1), (Sqrt(2) + Sqrt(3)) * (Sqrt(2) - Sqrt(3)));    // 2 - 3
        var x = 1 + Sqrt(2) + Sqrt(3);
        Assert.Equal(CyclotomicNumber.One, x * x.Reciprocal());
        Assert.Equal(Sqrt(1, 2), Sqrt(2) / 2);                                              // sqrt(1/2) = sqrt2/2
        Assert.Equal(I * Sqrt(3), CyclotomicNumber.Sqrt(-3));
        Assert.True((Sqrt(2) * Sqrt(2)).IsRational);
    }

    [Fact]
    public void RootsOfUnity_AgreeWithSurds()
    {
        // zeta_8 = (1 + i)/sqrt 2
        Assert.Equal((1 + I) / Sqrt(2), Zeta(1, 8));
        // quadratic Gauss sums: zeta_5 - zeta_5^2 - zeta_5^3 + zeta_5^4 = sqrt 5, zeta_3 - zeta_3^2 = i sqrt 3
        Assert.Equal(Sqrt(5), Zeta(1, 5) - Zeta(2, 5) - Zeta(3, 5) + Zeta(4, 5));
        Assert.Equal(I * Sqrt(3), Zeta(1, 3) - Zeta(2, 3));
        // the same number at different levels hashes equally (normalised trace)
        var viaZeta = Zeta(1, 8) + Zeta(7, 8);
        Assert.Equal(Sqrt(2), viaZeta);
        Assert.Equal(Sqrt(2).GetHashCode(), viaZeta.GetHashCode());
        // zeta_n^n = 1, conjugate = inverse
        Assert.Equal(CyclotomicNumber.One, Zeta(1, 12).Pow(12));
        Assert.Equal(Zeta(1, 12).Reciprocal(), Zeta(1, 12).Conjugate());
    }

    [Fact]
    public void Trigonometric_Values_AreExact()
    {
        Assert.Equal(Sqrt(2) / 2, CyclotomicNumber.CosPi(new Rational(1, 4)));
        Assert.Equal(Sqrt(3) / 2, CyclotomicNumber.CosPi(new Rational(1, 6)));
        Assert.Equal(CyclotomicNumber.Of(new Rational(1, 2)), CyclotomicNumber.SinPi(new Rational(1, 6)));
        // sin^2(pi/8) = (1 - cos(pi/4))/2 = (2 - sqrt2)/4
        var s = CyclotomicNumber.SinPi(new Rational(1, 8));
        Assert.Equal((2 - Sqrt(2)) / 4, s * s);
        // cos(pi/8) = sqrt(2 + sqrt2)/2 is not in any Q(sqrt d1, ..., i); its value matches the series
        var c = CyclotomicNumber.CosPi(new Rational(1, 8));
        Assert.Null(c.ToSurdForm());
        var reference = RationalMath.Cos(RationalMath.Pi(50) / 8, 40);
        Assert.True(Rational.Abs(c.Approximate(30).Re - reference) < new Rational(1, BigInteger.Pow(10, 28)));
    }

    [Fact]
    public void SurdForm_OfMultiquadraticNumbers()
    {
        // (1 + i) sqrt 2 / 2 + sqrt 6 at level 24 (after mixing zeta_8 and sqrt 3)
        var z = Zeta(1, 8) + Sqrt(6);
        var form = z.ToSurdForm();
        Assert.NotNull(form);
        Assert.Contains((new BigInteger(2), new Rational(1, 2), new Rational(1, 2)), form!);
        Assert.Contains((new BigInteger(6), Rational.One, Rational.Zero), form!);
        Assert.Equal(@"\frac{1}{2}\sqrt{2} + \sqrt{6} + \frac{1}{2}\sqrt{2}\,i", z.ToLatex());
    }

    [Fact]
    public void Hadamard_On_W_State_MixesSqrt2AndSqrt3()
    {
        // H on qubit 0 of (|100> + |010> + |001>)/sqrt3: |100> -> (|000> - |100>)/sqrt2, so a_000 = 1/sqrt6, a_100 = -1/sqrt6
        var w = QuantumState.W(3);
        var hw = w.Apply(QuantumGate.H, 0);
        Assert.Equal(Sqrt(1, 6), hw[0]);
        Assert.Equal(-Sqrt(1, 6), hw[4]);
        Assert.Equal(Sqrt(1, 6), hw[2]);   // |010> -> (|010> + |110>)/sqrt2
        Assert.Equal(Sqrt(1, 6), hw[6]);
        Assert.All(new[] { 0, 1, 2, 4, 5, 6 }, k => Assert.Equal(new Rational(1, 6), hw.Probability(k)));
        Assert.Equal(w, hw.Apply(QuantumGate.H, 0));
    }

    [Fact]
    public void RotationGates()
    {
        // Rx(pi) = -iX, Ry(pi/2)|0> = |+>, Phase(pi/4) = T, Phase(pi/2) = S, Rz(theta) = e^{-i theta/2} P(theta)
        var rx = QuantumGate.Rx(Rational.One);
        Assert.Equal(-I, rx[0, 1]);
        Assert.Equal(CyclotomicNumber.Zero, rx[0, 0]);
        Assert.Equal(QuantumState.Plus(), QuantumState.Zero(1).Apply(QuantumGate.Ry(new Rational(1, 2)), 0));
        for (var i = 0; i < 2; i++)
        {
            for (var j = 0; j < 2; j++)
            {
                Assert.Equal(QuantumGate.T[i, j], QuantumGate.Phase(new Rational(1, 4))[i, j]);
                Assert.Equal(QuantumGate.S[i, j], QuantumGate.Phase(new Rational(1, 2))[i, j]);
                Assert.Equal(CyclotomicNumber.ExpIPi(new Rational(-1, 6)) * QuantumGate.Phase(new Rational(1, 3))[i, j],
                    QuantumGate.Rz(new Rational(1, 3))[i, j]);
            }
        }
        // angle as an expression
        var r = QuantumGate.Rotation('x', Expression.Pi / Expression.Constant(new Rational(3)));
        Assert.Equal(QuantumGate.Rx(new Rational(1, 3))[0, 1], r[0, 1]);
        Assert.Throws<ArgumentException>(() => QuantumGate.Rotation('x', Expression.Constant(Rational.One)));
    }

    [Fact]
    public void IrrationalProbabilities_AreExactFieldElements()
    {
        // Rx(pi/4)|0> = cos(pi/8)|0> - i sin(pi/8)|1>: P(0) = cos^2(pi/8) = (2 + sqrt2)/4
        var s = QuantumState.Zero(1).Apply(QuantumGate.Rx(new Rational(1, 4)), 0);
        Assert.Equal((2 + Sqrt(2)) / 4, s.ExactProbability(0));
        Assert.Equal((2 - Sqrt(2)) / 4, s.ExactProbabilityOfQubit(0, 1));
        Assert.Throws<InvalidOperationException>(() => s.Probability(0));
        var approx = (2 + RationalMath.Sqrt(2, 40)) / 4;
        Assert.True(Rational.Abs(s.ApproximateProbability(0) - approx) < new Rational(1, BigInteger.Pow(10, 28)));
    }

    [Fact]
    public void Qft4_IsUnitary()
    {
        var f = QuantumGate.Qft(4);
        var product = QuantumGate.Compose(f, f.Adjoint());   // the constructor checks unitarity of F F^dagger = I exactly
        for (var i = 0; i < 16; i++)
        {
            for (var j = 0; j < 16; j++)
            {
                Assert.Equal(i == j ? CyclotomicNumber.One : CyclotomicNumber.Zero, product[i, j]);
            }
        }
    }

    [Fact]
    public void Entropy_OfGeneralStates()
    {
        // reduced W state on qubits 0, 1 has eigenvalues 2/3, 1/3, 0, 0: S = log2 3 - 2/3
        var rho = QuantumState.W(3).ReducedDensityMatrix(0, 1);
        Assert.Equal(Math.Log2(3) - 2.0 / 3, rho.VonNeumannEntropy(), 12);
        var eigen = rho.ApproximateEigenvalues();
        Assert.Equal(1.0 / 3, eigen[2], 12);
        Assert.Equal(2.0 / 3, eigen[3], 12);

        // qubit state 3/4 |0><0| + 1/4 |+><+|: eigenvalues (1 +- sqrt(2P - 1))/2 with the purity P
        var q = DensityMatrix.Mixture((new Rational(3, 4), QuantumState.Zero(1)), (new Rational(1, 4), QuantumState.Plus()));
        var root = Math.Sqrt(2 * q.Purity.ToDouble() - 1);
        double H(double l) => l <= 0 ? 0 : -l * Math.Log2(l);
        var entropy = H((1 + root) / 2) + H((1 - root) / 2);
        Assert.Equal(entropy, q.VonNeumannEntropy(), 12);
        // S(rho || I/2) = Tr rho log rho - Tr rho log(I/2) = 1 - S(rho)
        Assert.Equal(1 - entropy, q.RelativeEntropy(DensityMatrix.MaximallyMixed(1)), 12);
        Assert.Equal(0.0, q.RelativeEntropy(q), 12);
        Assert.Equal(double.PositiveInfinity, DensityMatrix.MaximallyMixed(1).RelativeEntropy(QuantumState.Zero(1).ToDensityMatrix()));
    }

    [Fact]
    public void TraceDistance_OfPureStates()
    {
        // pure states: T = sqrt(1 - |<psi|phi>|^2); |<0|+>|^2 = 1/2
        var zero = QuantumState.Zero(1).ToDensityMatrix();
        var plus = QuantumState.Plus().ToDensityMatrix();
        Assert.Equal(Math.Sqrt(0.5), zero.TraceDistance(plus), 12);
        Assert.Equal(1.0, zero.TraceDistance(QuantumState.One().ToDensityMatrix()), 12);
        Assert.Equal(0.0, plus.TraceDistance(plus));
    }

    [Fact]
    public void PhaseEstimation_ExactAndSpread()
    {
        // T|1> = e^{2 pi i / 8}|1>: phase 1/8 = 001 in binary, found with probability 1 by 3 counting qubits
        var (_, exact) = QuantumAlgorithms.PhaseEstimation(QuantumGate.T, QuantumState.One(), 3);
        Assert.Equal(CyclotomicNumber.One, exact[1]);
        Assert.All(Enumerable.Range(0, 8).Where(x => x != 1), x => Assert.Equal(CyclotomicNumber.Zero, exact[x]));

        // P(2 pi/3)|1> = e^{2 pi i/3}|1>: phase 1/3, two counting qubits:
        // p(x) = |sum_{y=0}^{3} e^{2 pi i y (1/3 - x/4)}|^2 / 16 (computed here directly from the formula)
        var (_, spread) = QuantumAlgorithms.PhaseEstimation(QuantumGate.Phase(new Rational(2, 3)), QuantumState.One(), 2);
        var total = CyclotomicNumber.Zero;
        for (var x = 0; x < 4; x++)
        {
            var sum = CyclotomicNumber.Zero;
            for (var y = 0; y < 4; y++)
            {
                sum += CyclotomicNumber.ExpIPi(2 * y * (new Rational(1, 3) - new Rational(x, 4)));
            }

            Assert.Equal(new Rational(1, 16) * sum.AbsSquared, spread[x]);
            total += spread[x];
        }
        Assert.Equal(CyclotomicNumber.One, total);
        // the most likely outcome is x = 1 (1/4 is the closest multiple of 1/4 to 1/3)
        Assert.Equal(1, Enumerable.Range(0, 4).MaxBy(x => spread[x].Approximate(20).Re));
    }
}
