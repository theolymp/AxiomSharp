using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Quantum;

namespace AxiomSharp.Quantum.Tests;

public class ShorTests
{
    private static CyclotomicNumber R(long n, long d = 1) => CyclotomicNumber.Of(new Rational(n, d));

    [Fact]
    public void OrderFinding_7mod15_HasFourExactPeaks()
    {
        // 7 has order 4 mod 15 (7^2 = 49 ≡ 4, 7^4 ≡ 16 ≡ 1). Q = 256 is a multiple of r = 4, so every comb has M = 64
        // elements and sum_j zeta^(4cj) is 64 for 64 | c and 0 otherwise: P(c) = 4 * 64^2 / 256^2 = 1/4 at c = 0, 64, 128, 192.
        var of = QuantumAlgorithms.OrderFinding(7, 15);
        Assert.Equal(8, of.CountingQubits);
        for (int c = 0; c < 256; c++)
        {
            Assert.Equal(c % 64 == 0 ? R(1, 4) : CyclotomicNumber.Zero, of.OutcomeProbabilities[c]);
        }
        // c/Q = 1/4 and 3/4 reveal r = 4; c = 0 and c/Q = 1/2 (denominator 2, 7^2 ≢ 1) do not.
        Assert.Equal(4, of.Order);
        Assert.Equal(4, of.RecoveredOrders[64]);
        Assert.Equal(4, of.RecoveredOrders[192]);
        Assert.Null(of.RecoveredOrders[0]);
        Assert.Null(of.RecoveredOrders[128]);
        Assert.Equal(R(1, 2), of.SuccessProbability);
    }

    [Fact]
    public void OrderFinding_2mod21_IrrationalDistributionIsExact()
    {
        // r = 6 does not divide Q = 512: the probabilities are irrational, but they still sum to exactly 1.
        var of = QuantumAlgorithms.OrderFinding(2, 21);
        Assert.Equal(9, of.CountingQubits);
        var total = of.OutcomeProbabilities.Aggregate(CyclotomicNumber.Zero, (s, p) => s + p);
        Assert.Equal(CyclotomicNumber.One, total);
        Assert.All(of.OutcomeProbabilities, p => Assert.True(p.IsReal));

        // c = 256 = 3 Q / r: zeta_512^(256 x) = (-1)^x is constant on each comb x0 + 6j, so |S|^2 = M^2 with
        // M = 86 (x0 = 0, 1) or 85 (x0 = 2..5), 512 = 6*85 + 2: P = (2*86^2 + 4*85^2) / 512^2 = 43692/262144 = 10923/65536.
        Assert.Equal(R(10923, 65536), of.OutcomeProbabilities[256]);
        Assert.Equal(6, of.Order);
        // c = 85 ≈ Q/6: convergents of 85/512 are 0, 1/6, ... -> r = 6. c = 256 gives 1/2 only.
        Assert.Equal(6, of.RecoveredOrders[85]);
        Assert.Null(of.RecoveredOrders[256]);
        // The textbook lower bound for one run is (phi(r)/r) * 4/pi^2 = (1/3) * 0.405 = 0.135.
        Assert.True(of.SuccessProbability.Approximate(10).Re > new Rational(135, 1000));
    }

    [Fact]
    public void OrderFindingRegister_MatchesDistributionThroughExactQft()
    {
        // Deferred measurement: P(c) = sum_y |X_y|/Q * |<c|QFT|phi_y>|^2. For a = 2, N = 21, t = 4 (Q = 16, r = 6) the combs
        // x0 + 6j have 3 elements for x0 = 0..3 and 2 for x0 = 4, 5; the work values are y = 2^x0 mod 21.
        int[] work = [1, 2, 4, 8, 16, 11];
        int[] sizes = [3, 3, 3, 3, 2, 2];
        var of = QuantumAlgorithms.OrderFinding(2, 21, countingQubits: 4);
        for (int c = 0; c < 16; c++)
        {
            var sum = CyclotomicNumber.Zero;
            for (int i = 0; i < work.Length; i++)
            {
                var reg = QuantumAlgorithms.OrderFindingRegister(2, 21, 4, work[i]);
                sum += R(sizes[i], 16) * reg.ExactProbability(c);
            }
            Assert.Equal(sum, of.OutcomeProbabilities[c]);
        }
    }

    [Fact]
    public void Shor_Factors15And21()
    {
        // N = 15: a = 2 has order 4, 2^2 = 4, gcd(4 - 1, 15) = 3.
        var r15 = QuantumAlgorithms.Shor(15);
        Assert.Equal((3, 5), (r15.Factor1, r15.Factor2));
        Assert.Equal(2, r15.Base);
        Assert.Equal(4, r15.Order);
        Assert.Equal(ShorMethod.OrderFinding, r15.Method);

        // N = 21: a = 2 has order 6, 2^3 = 8 ≢ -1, gcd(7, 21) = 7.
        var r21 = QuantumAlgorithms.Shor(21);
        Assert.Equal((7, 3), (r21.Factor1, r21.Factor2));
        Assert.Equal(6, r21.Order);
    }

    [Fact]
    public void Shor_ClassicalShortcutsAndRejectedBases()
    {
        Assert.Equal(ShorMethod.EvenNumber, QuantumAlgorithms.Shor(22).Method);
        var nine = QuantumAlgorithms.Shor(27);
        Assert.Equal((ShorMethod.PerfectPower, 3), (nine.Method, nine.Factor1));
        var lucky = QuantumAlgorithms.Shor(15, a: 6);                 // gcd(6, 15) = 3
        Assert.Equal((ShorMethod.CommonDivisor, 3), (lucky.Method, lucky.Factor1));
        Assert.Throws<ArgumentException>(() => QuantumAlgorithms.Shor(13));
        // 14 ≡ -1 (mod 15) has order 2 and 14^1 ≡ -1: no factor from this base.
        Assert.Throws<ArgumentException>(() => QuantumAlgorithms.Shor(15, a: 14));
    }

    [Fact]
    public void Shor_SampledMeasurementAndSteps()
    {
        var run = Steps.Capture(() => QuantumAlgorithms.Shor(15, a: 7, random: new Random(1)));
        Assert.Equal((3, 5), (run.Value.Factor1, run.Value.Factor2));
        Assert.Contains(run.Value.MeasuredOutcome, new int?[] { 64, 192 });
        Assert.Contains("Order finding", run.Steps.ToString());
        Assert.Contains("gcd", run.Steps.ToString());
    }
}
