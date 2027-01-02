using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Quantum.Tests;

public class BoundStateTests
{
    private static double Number(Expression e) => e.Evaluate(40).ToDouble();

    public static TheoryData<int, int, int> States
    {
        get
        {
            var data = new TheoryData<int, int, int>();
            foreach (var z in new[] { 1, 3 })
            {
                for (var n = 1; n <= 5; n++)
                {
                    for (var l = 0; l < n; l++)
                    {
                        data.Add(n, l, z);
                    }
                }
            }

            return data;
        }
    }

    // Kramers' relations, and the virial theorem <T> = -E = -<V>/2
    [Theory]
    [MemberData(nameof(States))]
    public void ExpectationValues(int n, int l, int z)
    {
        var state = HydrogenState.Of(n, l, 0, z);

        Assert.Equal(Rational.One, state.Expectation(0));
        Assert.Equal(new Rational((3 * n * n) - (l * (l + 1)), 2 * z), state.Expectation(1));
        Assert.Equal(new Rational(n * n * ((5 * n * n) + 1 - (3 * l * (l + 1))), 2 * z * z), state.Expectation(2));
        Assert.Equal(new Rational(z, n * n), state.Expectation(-1));
        Assert.Equal(-state.EnergyInRydberg, state.KineticExpectation);
        Assert.Equal(2 * state.EnergyInRydberg, state.PotentialExpectation);
    }

    [Fact]
    public void RadialFunctionsAreOrthonormal()
    {
        for (var l = 0; l < 3; l++)
        {
            for (var n = l + 1; n <= 5; n++)
            {
                for (var k = l + 1; k <= 5; k++)
                {
                    var overlap = HydrogenState.Of(n, l).Overlap(HydrogenState.Of(k, l));
                    Assert.Equal(n == k ? 1 : 0, Number(overlap), 1e-20);
                }
            }
        }

        Assert.Equal(0, Number(HydrogenState.Of(2, 1).Overlap(HydrogenState.Of(2, 0))));
        Assert.Throws<ArgumentException>(() => HydrogenState.Of(1, 0).Overlap(HydrogenState.Of(1, 0, charge: 2)));
    }

    // the written functions, integrated numerically by Simpson's rule, are normalised
    [Theory]
    [InlineData(3, 1, 1)]
    [InlineData(4, 2, -2)]
    [InlineData(3, 2, 0)]
    public void WrittenWaveFunctionsAreNormalised(int n, int l, int m)
    {
        var state = HydrogenState.Of(n, l, m);
        var r = Expression.Variable("r");
        var theta = Expression.Variable("t");
        var radial = state.RadialDistribution(r);
        var polar = state.Polar(theta) * state.Polar(theta) * Expression.Sin(theta);

        double Simpson(Func<Rational, double> f, int length, int steps)
        {
            var h = new Rational(length, steps);
            var sum = 0.0;
            for (var i = 0; i <= steps; i++)
            {
                sum += f(h * i) * (i == 0 || i == steps ? 1 : i % 2 == 1 ? 4 : 2);
            }

            return sum * h.ToDouble() / 3;
        }

        Assert.Equal(1, Simpson(x => radial.Substitute("r", Expression.Constant(x)).Evaluate(30).ToDouble(), 80, 400), 1e-5);
        var angle = 2 * Math.PI * Simpson(x => polar.Substitute("t", Expression.Constant(x * new Rational(314159265358979, 100000000000000) / 4)).Evaluate(30).ToDouble(), 4, 100)
            * Math.PI / 4;
        Assert.Equal(1, angle, 1e-6);
    }

    [Fact]
    public void KnownFunctions()
    {
        // R_10 = 2 e^{-r}, R_21 = r e^{-r/2} / (2 sqrt 6)
        Assert.Equal(2 * Math.Exp(-1.5), Number(HydrogenState.Of(1, 0).Radial(new Rational(3, 2))), 1e-15);
        Assert.Equal(1.5 * Math.Exp(-0.75) / (2 * Math.Sqrt(6)), Number(HydrogenState.Of(2, 1).Radial(new Rational(3, 2))), 1e-15);
        // Y_00^2 = 1 / (4 pi); |1s|^2 = e^{-2r} / pi
        Assert.Equal(Math.Exp(-2) / Math.PI, Number(HydrogenState.Of(1, 0).Density(1, 1)), 1e-15);
        var pz = HydrogenState.Of(2, 1).RealOrbital(2, 0, 0);
        Assert.Equal(2 * Math.Exp(-1) / (4 * Math.Sqrt(2 * Math.PI)), Number(pz), 1e-15);
    }

    [Fact]
    public void RadiiAndNodes()
    {
        Assert.Equal(1, Number(HydrogenState.Of(1, 0).MostLikelyRadius()!), 1e-15);
        Assert.Equal(4, Number(HydrogenState.Of(2, 1).MostLikelyRadius()!), 1e-15);
        Assert.Equal(3, Number(HydrogenState.Of(3, 2, 0, 3).MostLikelyRadius()!), 1e-15);
        // 2s: the outer maximum is at 3 + sqrt 5
        Assert.Equal(3 + Math.Sqrt(5), Number(HydrogenState.Of(2, 0).MostLikelyRadius()!), 1e-14);
        Assert.Equal(3 + Math.Sqrt(5), HydrogenState.Of(2, 0).MostLikelyRadius(30).ToDouble(), 1e-14);
        Assert.Equal([2], HydrogenState.Of(2, 0).NodeRadii().Select(r => r.ToDouble()));
        var nodes = HydrogenState.Of(3, 0).NodeRadii().Select(r => r.ToDouble()).ToArray();
        Assert.Equal((9 - (3 * Math.Sqrt(3))) / 2, nodes[0], 1e-14);
        Assert.Equal((9 + (3 * Math.Sqrt(3))) / 2, nodes[1], 1e-14);
        var s3 = HydrogenState.Of(3, 0);
        Assert.Null(s3.MostLikelyRadius());
        // the distribution is lower on both sides of the maximum
        var best = s3.MostLikelyRadius(20);
        double P(Rational r) => Number(s3.RadialDistribution(r));
        Assert.True(P(best) > P(best - new Rational(1, 100)) && P(best) > P(best + new Rational(1, 100)) && best > 10);
        Assert.Equal(Number(HydrogenState.Of(2, 0).MostLikelyRadius()!), HydrogenState.Of(2, 0).MostLikelyRadius(500).ToDouble(), 1e-14);
        Assert.Throws<ArgumentOutOfRangeException>(() => HydrogenState.Of(2, 0).MostLikelyRadius(501));
    }

    [Fact]
    public void Transitions()
    {
        var ground = HydrogenState.Of(1, 0);
        var lyman = HydrogenState.Of(2, 1).TransitionTo(ground, HydrogenState.RydbergCodata2022);

        Assert.Equal(PhotonProcess.Emission, lyman.Process);
        Assert.True(lyman.DipoleAllowed);
        // 4/3 of 1/R_infinity = 91.1267 nm
        Assert.Equal(121.5023e-9, Number(lyman.Wavelength!.Value), 1e-12);
        Assert.False(HydrogenState.Of(2, 0).TransitionTo(ground, HydrogenState.RydbergCodata2022).DipoleAllowed);
        Assert.Equal(PhotonProcess.Absorption, ground.TransitionTo(HydrogenState.Of(2, 1), 1).Process);
        var same = HydrogenState.Of(2, 0).TransitionTo(HydrogenState.Of(2, 1), 1);
        Assert.Equal(PhotonProcess.Degenerate, same.Process);
        Assert.Null(same.Wavelength);
        Assert.Equal(new Rational(-9, 4), HydrogenState.Of(2, 0, 0, 3).EnergyInRydberg);
    }

    [Fact]
    public void ImpossibleNumbersAreRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new OrbitalNumbers(0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new OrbitalNumbers(2, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => new OrbitalNumbers(2, 1, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => new OrbitalNumbers(31, 0));
        Assert.Throws<ArgumentException>(() => new HydrogenState(default));
        Assert.Throws<ArgumentOutOfRangeException>(() => HydrogenState.Of(1, 0, 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => HydrogenState.Of(1, 0).Expectation(-3));
        Assert.Equal(2, HydrogenState.Of(2, 0).Expectation(-1) * 8);
    }

    // <x^2> = <p^2> = n + 1/2 (virial theorem), <x^4> = (6 n^2 + 6 n + 3)/4
    [Fact]
    public void Oscillator()
    {
        for (var n = 0; n <= 8; n++)
        {
            var state = new OscillatorState(n);
            Assert.Equal(new Rational((2 * n) + 1, 2), state.Expectation(2));
            Assert.Equal(new Rational((2 * n) + 1, 2), state.SquaredMomentumExpectation);
            Assert.Equal(new Rational((6 * n * n) + (6 * n) + 3, 4), state.Expectation(4));
            Assert.Equal(Rational.Zero, state.Expectation(3));
            Assert.Equal(1, Number(state.Overlap(state)), 1e-20);
            Assert.Equal(0, Number(state.Overlap(new OscillatorState(n + 2))), 1e-20);
            Assert.Equal(n, state.Nodes().Length);
        }

        Assert.Equal(Math.Exp(-0.5) / Math.Pow(Math.PI, 0.25) * Math.Sqrt(2), Number(new OscillatorState(1).WaveFunction(1)), 1e-15);
        Assert.Equal(1, new OscillatorState(1).MostLikelyPosition().ToDouble(), 1e-15);
        // n = 2: |x| = sqrt(5/2)
        Assert.Equal(Math.Sqrt(2.5), new OscillatorState(2).MostLikelyPosition().ToDouble(), 1e-15);
        Assert.Equal(Rational.Zero, new OscillatorState(0).MostLikelyPosition());
        // hbar omega (n + 1/2)
        Assert.Equal(1, Number(new OscillatorState(2).Energy(1000).Value) / (1.054571817e-34 * 1000 * 2.5), 1e-9);
        Assert.Equal(Math.Sqrt(1.054571817e-34 / 1e-23), Number(OscillatorState.Length(new Rational(1, System.Numerics.BigInteger.Pow(10, 26)), 1000).Value), 1e-9);
        Assert.Throws<ArgumentOutOfRangeException>(() => new OscillatorState(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new OscillatorState(2).Expectation(-1));
    }

    [Fact]
    public void Sections()
    {
        foreach (var state in new[] { HydrogenState.Of(1, 0), HydrogenState.Of(3, 2), HydrogenState.Of(3, 1, -1) })
        {
            var svg = state.SectionSvg(61);
            Assert.Contains("z in a0", svg);
            Assert.Contains("<rect", svg);
            Assert.DoesNotContain("NaN", svg);
        }

        // the 2p_z orbital is positive above and negative below
        var pz = HydrogenState.Of(2, 1).SectionSvg(41);
        Assert.Contains("#1f77b4", pz);
        Assert.Contains("#d62728", pz);
        Assert.Throws<ArgumentOutOfRangeException>(() => HydrogenState.Of(1, 0).SectionSvg(5));
    }
}
