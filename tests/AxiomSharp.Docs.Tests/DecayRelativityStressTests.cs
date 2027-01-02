using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Physics;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Docs.Tests;

public class DecayRelativityStressTests
{
    private static Rational R(int n, int d = 1) => new(n, d);

    private static double D(Expression e) => e.Evaluate(30).ToDouble();

    private static void Close(double expected, double actual, double tolerance = 1e-9)
        => Assert.True(Math.Abs(expected - actual) <= tolerance * (1 + Math.Abs(expected)), $"{expected} != {actual}");

    // Runge-Kutta integration of the decay equations as the independent route
    private static double[] Integrate(double[,] rate, double[] start, double until, int steps = 4000)
    {
        var y = (double[])start.Clone();
        var h = until / steps;
        double[] F(double[] v) => [.. Enumerable.Range(0, v.Length).Select(i => Enumerable.Range(0, v.Length).Sum(j => rate[i, j] * v[j]))];
        double[] Add(double[] a, double[] k, double f) => [.. a.Select((x, i) => x + f * k[i])];
        for (var s = 0; s < steps; s++)
        {
            var k1 = F(y);
            var k2 = F(Add(y, k1, h / 2));
            var k3 = F(Add(y, k2, h / 2));
            var k4 = F(Add(y, k3, h));
            y = [.. y.Select((x, i) => x + h / 6 * (k1[i] + 2 * k2[i] + 2 * k3[i] + k4[i]))];
        }

        return y;
    }

    [Theory]
    [InlineData(3, 2, 5)]
    [InlineData(2, 2, 5)]
    [InlineData(2, 5, 2)]
    [InlineData(4, 4, 4)]
    public void ChainsAgreeWithNumericalIntegration(int first, int second, int third)
    {
        var a = Nuclide.WithDecayConstant(R(first, 10));
        var b = Nuclide.WithDecayConstant(R(second, 10));
        var c = Nuclide.WithDecayConstant(R(third, 10));
        var end = Nuclide.Stable();
        var chain = new DecayChain(a.To(b, R(3, 4)), a.To(c, R(1, 4)), b >> c, c >> end);
        var run = chain.Starting((a, 100), (b, 7));
        var (la, lb, lc) = (first / 10.0, second / 10.0, third / 10.0);
        var expected = Integrate(
            new[,] { { -la, 0, 0, 0 }, { 0.75 * la, -lb, 0, 0 }, { 0.25 * la, lb, -lc, 0 }, { 0, 0, lc, 0 } }, [100, 7, 0, 0], 6);
        Nuclide[] order = [a, b, c, end];
        for (var i = 0; i < 4; i++)
        {
            Close(expected[i], D(run.Amount(order[i], 6)), 1e-8);
        }
    }

    [Fact]
    public void MaximumWithoutClosedFormIsEnclosed()
    {
        var second = new Rational(1).Seconds();
        var a = Nuclide.WithHalfLife(second);
        var b = Nuclide.WithHalfLife(second);
        var c = Nuclide.WithHalfLife(second);
        var end = Nuclide.Stable();

        // equal constants: N_c = N (lambda t)^2 exp(-lambda t) / 2 is largest at t = 2 / lambda = 2 / ln 2
        var maximum = new DecayChain(a >> b, b >> c, c >> end).Starting((a, 1000)).Maximum(c);
        Assert.Equal(DecayMaximumStatus.Approximated, maximum.Status);
        Close(2 / Math.Log(2), D(maximum.Time!.Value));
        Assert.True(maximum.ErrorBound > Rational.Zero && maximum.ErrorBound < new Rational(1, 1_000_000_000_000_000_000));

        // daughter present at the start: compare with dense sampling of the exact amount
        var slow = Nuclide.WithHalfLife(new Rational(5).Seconds());
        var run = new DecayChain(slow >> a, a >> end).Starting((slow, 1000), (a, 10));
        var peak = run.Maximum(a);
        Assert.Equal(DecayMaximumStatus.Approximated, peak.Status);
        var at = Enumerable.Range(0, 801).Select(i => new Rational(i, 100))
            .MaxBy(t => D(run.Amount(a, Expression.Constant(t))));
        Assert.InRange(D(peak.Time!.Value), at.ToDouble() - 0.01, at.ToDouble() + 0.01);

        // a daughter that only decays is largest at the start
        Assert.Equal(DecayMaximumStatus.AtStart, new DecayChain(slow >> a, a >> end).Starting((a, 10)).Maximum(a).Status);
    }

    [Fact]
    public void MaximumEquilibriumAndDating()
    {
        var parent = Nuclide.WithHalfLife(100.0.JulianYears());
        var daughter = Nuclide.WithHalfLife(new Rational(1).JulianYears());
        var end = Nuclide.Stable();
        var chain = new DecayChain(parent >> daughter, daughter >> end);
        Assert.Equal("parent", parent.Name);
        Assert.Equal(DecayEquilibrium.Transient, chain.Equilibrium(parent, daughter));
        Assert.Equal(DecayEquilibrium.Secular, chain.Equilibrium(parent, daughter, 100));
        Assert.Equal(DecayEquilibrium.None, chain.Equilibrium(daughter, end));
        Assert.Equal(new Rational(100, 99), ((ConstantExpression)chain.ActivityRatioLimit(parent, daughter)).Value);

        var run = chain.Starting((parent, 1000));
        var maximum = run.Maximum(daughter);
        Assert.Equal(DecayMaximumStatus.Exact, maximum.Status);
        var t = D(maximum.Time!.Value);
        var at = D(run.Amount(daughter, maximum.Time.Value));
        Assert.True(at > D(run.Amount(daughter, Expression.Constant(Rational.FromDecimal((decimal)(t * 0.99))))));
        Assert.True(at > D(run.Amount(daughter, Expression.Constant(Rational.FromDecimal((decimal)(t * 1.01))))));
        Assert.Equal(DecayMaximumStatus.NoMaximum, run.Maximum(end).Status);
        Assert.Equal(DecayMaximumStatus.AtStart, run.Maximum(parent).Status);

        // one half-life leaves half; a ratio 3:1 of daughter to parent means two half-lives
        var year = 31557600.0;
        Close(100 * year, D(parent.AgeFromRemaining(R(1, 2)).Value));
        var direct = new DecayChain(parent >> end);
        Close(200 * year, D(direct.AgeFromRatio(parent, end, 3).Value));
        Assert.Throws<ArgumentException>(() => direct.AgeFromRatio(parent, end, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => parent.AgeFromRemaining(0));
    }

    [Fact]
    public void BadChainsAreRefused()
    {
        var a = Nuclide.WithDecayConstant(1);
        var b = Nuclide.WithDecayConstant(2);
        var s = Nuclide.Stable();
        Assert.Contains("more than 1", Assert.Throws<ArgumentException>(() => new DecayChain(a.To(b, R(2, 3)), a.To(s, R(2, 3)))).Message);
        Assert.Contains("cycle", Assert.Throws<ArgumentException>(() => new DecayChain(a >> b, b >> a)).Message);
        Assert.Contains("stable", Assert.Throws<ArgumentException>(() => new DecayChain(s >> a)).Message);
        Assert.Throws<ArgumentException>(() => new DecayChain(a >> b).Starting((s, 1)));
        Assert.Throws<ArgumentException>(() => new DecayChain(a >> b).Starting((a, -1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Nuclide.WithDecayConstant(0));
        Assert.Throws<ArgumentException>(() => Nuclide.WithHalfLife(default));
    }

    [Fact]
    public void BoostsConserveTheInvariantMass()
    {
        var random = new Random(116);
        for (var i = 0; i < 6; i++)
        {
            var momentum = FourMomentum.Of(20 + random.Next(5), R(random.Next(-9, 9), 100_000_000_0), R(random.Next(-9, 9), 100_000_000_0), R(1, 100_000_000_0));
            var boost = LorentzTransformation.Boost(R(random.Next(-5, 6), 10).OfLightSpeed(), R(random.Next(-5, 6), 10).OfLightSpeed());
            var moved = boost.Apply(momentum);
            Close(D(momentum.MassSquared) * 1e32, D(moved.MassSquared) * 1e32);
            var back = boost.Inverse.Apply(moved);
            Close(D(momentum.Energy.Value), D(back.Energy.Value));
        }
    }

    [Fact]
    public void ComposedBoostsContainARotation()
    {
        var first = LorentzTransformation.Boost(R(3, 5).OfLightSpeed());
        var second = LorentzTransformation.Boost(0, R(4, 5).OfLightSpeed());
        var (boost, _, rotation, cos) = (second * first).Decompose();
        // gamma1 = 5/4, gamma2 = 5/3: cos = (g1 + g2)/(1 + g1 g2) = 35/37
        Close(35.0 / 37, D(cos));
        var product = boost * rotation;
        for (var i = 0; i < 4; i++)
        {
            for (var j = 0; j < 4; j++)
            {
                Close(D((second * first)[i, j]), D(product[i, j]));
            }
        }

        Close(1, D(rotation[0, 0]));
        Close(0, D(rotation[0, 1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => LorentzTransformation.Boost(Rational.One.OfLightSpeed()));
    }

    [Fact]
    public void DecaysThresholdsAndProperTime()
    {
        var m = 5.0.Kilograms();
        var decay = Relativity.Decay(5, 2, 1);
        Assert.Equal(DecayKinematics.Allowed, decay.Status);
        var c = 299792458.0;
        Close(5 * c * c, D(decay.FirstEnergy!.Value + decay.SecondEnergy!.Value));
        var p = D(decay.Momentum!.Value);
        Close(Math.Pow(D(decay.FirstEnergy.Value), 2), Math.Pow(2 * c * c, 2) + p * p * c * c);
        Assert.Equal(DecayKinematics.AtThreshold, Relativity.Decay(m, 2, 3).Status);
        Assert.Equal(DecayKinematics.Forbidden, Relativity.Decay(1, 2, 3).Status);
        // equal masses, products of total mass four times one: T = (16 - 4) m c^2 / 2 = 6 m c^2
        Close(6 * c * c, D(Relativity.ThresholdEnergy(1, 1, 1, 1, 1, 1).Value));

        var path = new Worldline(new SpacetimeEvent(0), new SpacetimeEvent(5, new Rational(3 * 299792458)),
            new SpacetimeEvent(10));
        Close(8, D(path.ProperTime.Value));
        Assert.StartsWith("<svg", path.ToSvg(R(1, 2).OfLightSpeed()));
        Assert.Throws<ArgumentException>(() => new Worldline(new SpacetimeEvent(0), new SpacetimeEvent(1, new Rational(3 * 299792458))));
    }

    [Theory]
    [InlineData(50, 10, 0, 40, 0, 0)]
    [InlineData(2, 2, 2, 1, 1, 1)]
    [InlineData(3, -1, 4, 2, 5, -2)]
    [InlineData(1, 2, 3, 0, 0, 0)]
    public void PrincipalStressesSolveTheCharacteristicPolynomial(int sx, int sy, int sz, int xy, int yz, int zx)
    {
        var stress = StressTensor.Spatial(sx, sy, sz, xy, yz, zx);
        var (i1, i2, i3) = stress.Invariants;
        var values = new List<double>();
        foreach (var principal in stress.Principal)
        {
            var v = D(principal.Stress.Value);
            Close(0, v * v * v - i1.ToDouble() * v * v + i2.ToDouble() * v - i3.ToDouble(), 1e-8);
            foreach (var n in principal.Directions)
            {
                values.Add(v);
                var d = n.Select(D).ToArray();
                Assert.True(d.Sum(x => x * x) > 1e-12);
                for (var i = 0; i < 3; i++)
                {
                    Close(v * d[i], Enumerable.Range(0, 3).Sum(j => D(stress[i, j].Value) * d[j]), 1e-8);
                }
            }
        }

        Assert.Equal(3, values.Count);
        Close(i1.ToDouble(), values.Sum());
    }

    [Fact]
    public void CriteriaRosetteAndHooke()
    {
        var uniaxial = StressTensor.Plane(200.0.Megapascals(), 0, 0);
        Assert.Equal(YieldVerdict.AtYield, uniaxial.Compare(200.0.Megapascals()).Tresca);
        Assert.Equal(YieldVerdict.AtYield, uniaxial.Compare(200.0.Megapascals()).VonMises);
        // pure shear: Tresca 2 tau, von Mises sqrt(3) tau
        var shear = StressTensor.Plane(0, 0, 100).Compare(180);
        Assert.Equal(YieldVerdict.Elastic, shear.VonMises);
        Assert.Equal(YieldVerdict.Yields, shear.Tresca);
        // an irreducible cubic still decides
        Assert.Equal(YieldVerdict.Elastic, StressTensor.Spatial(3, -1, 4, 2, 5, -2).Compare(100).Tresca);

        var strain = PlaneStrain.FromRosette(RosetteKind.Delta, R(1, 1000), R(2, 1000), R(-1, 1000));
        foreach (var (angle, reading) in new[] { (0.0, 0.001), (60.0, 0.002), (120.0, -0.001) })
        {
            var (c, s) = (Math.Cos(angle * Math.PI / 180), Math.Sin(angle * Math.PI / 180));
            Close(reading, D(strain.Ex) * c * c + D(strain.Ey) * s * s + D(strain.Gamma) * s * c);
        }

        var material = new IsotropicMaterial(200000, R(3, 10));
        var stress = StressTensor.Spatial(10, 20, 30, 4, 5, 6);
        var back = material.Stress(material.Strain(stress));
        Close(10, D(back.Xx.Value));
        Close(5, D(back.Yz.Value));
        Assert.Throws<ArgumentOutOfRangeException>(() => new IsotropicMaterial(1, R(1, 2)));
        Assert.Contains("<circle", stress.ToSvg());
    }

    [Fact]
    public void PrincipalDirectionsAreReduced()
    {
        // 80, 20 and 40 MPa: principal stresses 100, 0, 0 MPa; the direction of 100 MPa is (2, 1, 0)
        var stress = StressTensor.Plane(80.0.Megapascals(), 20.0.Megapascals(), 40.0.Megapascals());
        var largest = Assert.Single(stress.Principal[0].Directions);
        Assert.Equal([R(2, 1), R(1, 1), R(0, 1)], largest.Select(e => ((ConstantExpression)e).Value));
        Assert.All(stress.Principal[1].Directions.SelectMany(d => d), e => Assert.True(Math.Abs(D(e)) <= 5));

        // surd directions lose the common rational factor
        var surd = StressTensor.Plane(2.0.Megapascals(), 0.0.Megapascals(), 1.0.Megapascals());
        Assert.All(surd.Principal.SelectMany(p => p.Directions).SelectMany(d => d), e => Assert.True(Math.Abs(D(e)) < 10));
    }

    [Fact]
    public void RotatedFacesEventsMomentaAndActivity()
    {
        var stress = StressTensor.Plane(40, -40, 30);
        var (normal, shear) = stress.Rotated(Expression.Constant(R(1, 2)) * Fn.Atan(R(3, 4)));
        Close(50, D(normal.Value));
        Close(0, D(shear.Value));
        Close(50, D(stress.MohrCircle.Radius.Value));
        var strain = new PlaneStrain(4, -4, 6);
        Close(5, D(strain.Principal.Largest));
        Close(Math.Atan2(6, 8) / 2, D(strain.PrincipalAngle.Value));

        var boost = LorentzTransformation.Boost(R(3, 5).OfLightSpeed());
        var moved = boost.Apply(new SpacetimeEvent(2, 299792458));
        var c = 299792458.0;
        Close((2 + 0.6 * 1) * 1.25, D(moved.T));
        Close(3 * c * c, c * c * D(moved.T) * D(moved.T) - D(moved.X) * D(moved.X));

        var pair = FourMomentum.Moving(1, R(3, 5).OfLightSpeed()) + FourMomentum.Moving(1, R(-3, 5).OfLightSpeed());
        Close(2.5, D(pair.InvariantMass.Value));

        var source = Nuclide.WithDecayConstant(R(1, 10));
        var run = new DecayChain(source >> Nuclide.Stable()).Starting((source, 1000));
        Close(100 * Math.Exp(-1), D(run.Activity(source, 10).Value));
    }
}
