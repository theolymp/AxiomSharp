using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Antennas.Tests;

public class ArrayTests
{
    private static readonly Rational Tiny = new(1, 1_000_000_000);
    private static readonly EvaluationContext Fine = EvaluationContext.Empty.WithDigits(30);

    private static Expression Q(int n, int d = 1) => Expression.Constant(new Rational(n, d));

    private static void Close(Rational expected, Rational actual, Rational? tolerance = null) =>
        Assert.True(Rational.Abs(actual - expected) < (tolerance ?? Tiny), $"expected {expected.ToString("F20")}, got {actual.ToString("F20")}");

    private static Rational Power(LinearArray a, Rational u)
    {
        var f = a.FactorAt(Expression.Constant(u));
        var re = f.Real.Evaluate(Fine);
        var im = f.Imaginary.Evaluate(Fine);
        return (re * re) + (im * im);
    }

    private static Rational IntegralOfPower(LinearArray a)
    {
        var u = Expression.Variable("u");
        var f = a.FactorAt(u);
        return ImproperIntegrals.Quadrature((f.Real * f.Real) + (f.Imaginary * f.Imaginary), u, -1, 1, 15);
    }

    private static void AreZeros(LinearArray a)
    {
        var zeros = a.Zeros();
        Assert.NotEmpty(zeros);
        foreach (var zero in zeros)
        {
            Close(0, Power(a, zero.CosTheta.Evaluate(Fine)));
        }
    }

    [Fact]
    public void UniformZerosAndDirectivity()
    {
        var a = LinearArray.Uniform(4, Q(1, 2));
        AreZeros(a);
        Assert.Equal(["-1", "-1/2", "1/2", "1"], a.Zeros().Select(z => z.CosTheta.Evaluate(Fine).ToString()));
        // at half-wave spacing all sinc terms vanish: D = n
        Close(4, a.Directivity().Evaluate(Fine));
        // five sources: one sine for each of the four distances, not one for each of the ten pairs
        Assert.Equal(4, LinearArray.Uniform(5, new Rational(2, 5)).Directivity().ToString().Split("sin").Length - 1);
        Close(4, a.Directivity(20));
        // second route: D = 2 |AF_max|^2 / integral of |AF|^2 du
        var b = LinearArray.Uniform(3, Q(3, 10)).SteeredTo(Q(1, 2));
        Close(2 * Power(b, new Rational(1, 2)) / IntegralOfPower(b), b.Directivity(15));
        Close(b.Directivity(15), b.Directivity().Evaluate(Fine));
    }

    [Fact]
    public void SpacingToZeroIsOneSource()
    {
        Close(1, LinearArray.Uniform(3, Q(1, 1_000_000)).Directivity(20));
    }

    [Fact]
    public void BinomialHasOneZeroOfFullOrder()
    {
        var a = LinearArray.Binomial(4, Q(1, 2));
        Assert.Equal(["1", "3", "3", "1"], a.Weights.Select(w => w.ToString()));
        Assert.Equal(["-1", "1"], a.Zeros().Select(z => z.CosTheta.Evaluate(Fine).ToString()));
    }

    [Fact]
    public void ChebyshevFromParameterAndRatio()
    {
        // x0 = 3/2: R = T_3(3/2) = 9, amplitudes 27/8 and 27/8 + ... from T_3 = 4x^3 - 3x
        var a = LinearArray.ChebyshevAt(4, Q(1, 2), Q(3, 2));
        Assert.Equal(["27/16", "45/16", "45/16", "27/16"], a.Weights.Select(w => w.ToString()));
        Assert.Equal("9", a.SideLobeRatio!.ToString());
        Close(9, a.Weights.Aggregate(Rational.Zero, (s, w) => s + w.Evaluate(Fine)));
        AreZeros(a);

        var b = LinearArray.Chebyshev(5, Q(1, 2), Q(10));
        Close(10, b.SideLobeRatio!.Evaluate(Fine));
        AreZeros(b);
        // no side lobe exceeds 1
        var zeros = b.Zeros().Select(z => z.CosTheta.Evaluate(Fine)).ToArray();
        for (int i = 0; i < 40; i++)
        {
            var u = zeros[^1] + ((1 - zeros[^1]) * i / 40);
            Assert.True(Power(b, u) <= 1 + Tiny);
        }
    }

    [Fact]
    public void GeneralAmplitudesZerosFromAutocorrelation()
    {
        // 1 + z + z^2 style with other weights: 1, 0, -1 has zeros where z^2 = 1
        var a = LinearArray.Uniform(3, Q(1, 2)).WithWeights(1, 0, -1);
        Assert.Equal(["-1", "0", "1"], a.Zeros().Select(z => z.CosTheta.Evaluate(Fine).ToString()));
        var b = LinearArray.Uniform(3, Q(1, 2)).WithWeights(2, 1, 2);
        Assert.Equal(2, b.Zeros().Length);
        AreZeros(b);
        // no zero on the unit circle
        Assert.Empty(LinearArray.Uniform(2, Q(1, 2)).WithWeights(2, 1).Zeros());
    }

    [Fact]
    public void GratingLobesAndPhases()
    {
        Assert.Empty(LinearArray.Uniform(4, Q(1, 2)).GratingLobes());
        var wide = LinearArray.Uniform(4, Q(3, 2));
        Assert.Equal(["-2/3", "2/3"], wide.GratingLobes().Select(x => x.ToString()));
        Close(16, Power(wide, new Rational(2, 3)));
        Assert.Equal("2/3", LinearArray.GratingLimit(Q(1, 2)).ToString());
        var quadrature = LinearArray.Uniform(2, Q(1, 4)).WithPhases(0, Q(-1, 4));
        Assert.Throws<InvalidOperationException>(() => quadrature.Directivity());
        // cardioid |AF|^2 = 2 + 2 cos(pi (u - 1) / 2): maximum 4 at u = 1, mean 2
        Close(2, quadrature.Directivity(12), new Rational(1, 100_000_000));
    }

    [Fact]
    public void ElementPatternMultiplication()
    {
        var one = LinearArray.Uniform(1, Q(1, 2));
        Close(Antenna.HalfWaveDipole.Directivity(12), one.Directivity(Antenna.HalfWaveDipole, 10), new Rational(1, 100_000_000));
        Assert.Throws<NotSupportedException>(() => one.Directivity(Antenna.QuarterWaveMonopole, 5));
    }

    [Fact]
    public void PlanarProduct()
    {
        var planar = new PlanarArray(LinearArray.Uniform(2, Q(1, 2)), LinearArray.Uniform(3, Q(1, 2)));
        var f = planar.Factor(Q(0), Q(0));
        Close(6, f.Real.Evaluate(Fine));
    }
}
