namespace AxiomSharp.Dynamics.Tests;

// expected values are derived by hand, the derivation stands next to them
public class BifurcationTests
{
    private static Expression Q(long n, long d = 1) => Expression.Constant(new Rational(n, d));

    private static void Same(Expression expected, Expression? actual)
        => Assert.True((expected - actual!).Simplify() is ConstantExpression { Value.IsZero: true }, $"{expected} expected, not {actual}");

    private static double Value(Expression e) => e.Evaluate(EvaluationContext.Empty.WithDigits(30)).ToDouble();

    private static Bifurcation Single(DynamicalSystem system, VariableExpression parameter)
    {
        var found = system.Bifurcations(parameter);
        Assert.Equal(SolutionStatus.Complete, found.Status);
        return Assert.Single(found.Candidates);
    }

    [Fact]
    public void Fold()
    {
        var x = Var.New();
        var r = Var.New();

        var b = Single(new DynamicalSystem((x, r + x * x)), r);

        // x^2 = -r: two fixed points for r < 0; g_r = 1, g_xx = 2
        Assert.Equal((FlowVerdict.Holds, BifurcationKind.Fold), (b.Verdict, b.Kind));
        Same(Q(0), b.Value);
        Same(Q(0), b[x]);
        Same(Q(1), b.Transversality);
        Same(Q(2), b.Coefficient);
        Assert.Equal(BifurcationSide.Below, b.Side);
        Assert.Null(b.Criticality);
    }

    [Fact]
    public void Transcritical()
    {
        var x = Var.New();
        var r = Var.New();

        var b = Single(new DynamicalSystem((x, r * x - x * x)), r);

        // g_xx = -2, g_rx = 1, g_rr = 0: discriminant 1
        Assert.Equal((FlowVerdict.Holds, BifurcationKind.Transcritical), (b.Verdict, b.Kind));
        Same(Q(0), b.Value);
        Same(Q(1), b.Transversality);
        Same(Q(-2), b.Coefficient);
        Assert.Null(b.Side);
    }

    [Theory]
    [InlineData(-1, Criticality.Supercritical, BifurcationSide.Above)]
    [InlineData(1, Criticality.Subcritical, BifurcationSide.Below)]
    public void Pitchfork(int sign, Criticality criticality, BifurcationSide side)
    {
        var x = Var.New();
        var r = Var.New();

        var b = Single(new DynamicalSystem((x, r * x + sign * x * x * x)), r);

        // x^2 = -r / sign; g_rx = 1, g_xxx = 6 sign
        Assert.Equal((FlowVerdict.Holds, BifurcationKind.Pitchfork), (b.Verdict, b.Kind));
        Same(Q(6 * sign), b.Coefficient);
        Assert.Equal(criticality, b.Criticality);
        Assert.Equal(side, b.Side);
    }

    [Fact]
    public void QuinticIsNoGenericPitchfork()
    {
        var x = Var.New();
        var r = Var.New();

        var b = Single(new DynamicalSystem((x, r * x - x * x * x * x * x)), r);

        Assert.Equal((FlowVerdict.Fails, BifurcationKind.Undecided), (b.Verdict, b.Kind));
        Assert.Contains("cubic", b.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void FoldWithDifferentNullVectors()
    {
        var x = Var.New();
        var y = Var.New();
        var r = Var.New();

        var b = Single(new DynamicalSystem((x, y), (y, r + x * x - y)), r);

        // J = [[0,1],[0,-1]]: v = (1,0), w = (1,1); w . F_r = 1, w . D^2F(v,v) = 2
        Assert.Equal((FlowVerdict.Holds, BifurcationKind.Fold), (b.Verdict, b.Kind));
        Same(Q(1), b.Transversality);
        Same(Q(2), b.Coefficient);
        Assert.Equal(BifurcationSide.Below, b.Side);
    }

    [Fact]
    public void TranscriticalInThePlane()
    {
        var x = Var.New();
        var y = Var.New();
        var r = Var.New();

        var b = Single(new DynamicalSystem((x, r * x - x * y), (y, x - y)), r);

        // y = x, so x' = r x - x^2
        Assert.Equal((FlowVerdict.Holds, BifurcationKind.Transcritical), (b.Verdict, b.Kind));
        Same(Q(-2), b.Coefficient);
        Same(Q(1), b.Transversality);
    }

    [Fact]
    public void PitchforkOnACurvedCentreManifold()
    {
        var x = Var.New();
        var y = Var.New();
        var r = Var.New();

        var b = Single(new DynamicalSystem((x, r * x - x * y), (y, x * x - y)), r);

        // y = x^2 + ..., so x' = r x - x^3 and g_xxx = -6: the term comes from the curvature of the manifold alone
        Assert.Equal((FlowVerdict.Holds, BifurcationKind.Pitchfork), (b.Verdict, b.Kind));
        Same(Q(-6), b.Coefficient);
        Assert.Equal(Criticality.Supercritical, b.Criticality);
    }

    [Fact]
    public void SupercriticalHopf()
    {
        var x = Var.New();
        var y = Var.New();
        var mu = Var.New();

        var b = Single(new DynamicalSystem((x, y), (y, (mu - x * x) * y - x)), mu);

        // trace mu, so alpha = 1/2; in polar coordinates averaging gives r' = mu r / 2 - r^3 / 8
        Assert.Equal((FlowVerdict.Holds, BifurcationKind.Hopf), (b.Verdict, b.Kind));
        Assert.Equal(CriticalEigenvalues.ImaginaryPair, b.Critical);
        Same(Q(0), b.Value);
        Same(Q(1, 2), b.Transversality);
        Same(Q(-1, 8), b.Coefficient);
        Same(Q(1), b.Frequency);
        Assert.Equal((Criticality.Supercritical, BifurcationSide.Above), (b.Criticality, b.Side));
    }

    [Theory]
    [InlineData(1, 0, 1)]
    [InlineData(2, 1, 1)]
    [InlineData(1, 3, 2)]
    [InlineData(-3, 1, 1)]
    public void LyapunovCoefficientOfLienardSystems(int p, int q, int k)
    {
        var x = Var.New();
        var y = Var.New();
        var mu = Var.New();

        // x'' + (-mu + p x + q x^2) x' + x + k x^2 = 0. With z^2 = 2 G(x) = x^2 + 2 k x^3 / 3 + ... the damping integral is
        // F(z) = p z^2 / 2 + (q - p k) z^3 / 3 + ..., and averaging over a circle gives l = -(q - p k) / 8
        var found = new DynamicalSystem((x, y), (y, -x - k * x * x - (-mu + p * x + q * x * x) * y)).Bifurcations(mu);

        var b = Assert.Single(found.Proved);
        Assert.Equal(BifurcationKind.Hopf, b.Kind);
        Same(Q(p * k - q, 8), b.Coefficient);
    }

    [Fact]
    public void VanDerPolIsLinearAtItsCriticalValue()
    {
        var x = Var.New();
        var y = Var.New();
        var mu = Var.New();

        var b = Single(new DynamicalSystem((x, y), (y, mu * (1 - x * x) * y - x)), mu);

        Assert.Equal((FlowVerdict.Undecided, BifurcationKind.Undecided), (b.Verdict, b.Kind));
        Same(Q(0), b.Coefficient);
        Assert.Contains("Lyapunov", b.Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void ASaddleWithTraceZeroIsNoHopfPoint()
    {
        var x = Var.New();
        var y = Var.New();
        var mu = Var.New();

        // trace mu vanishes at mu = 0, but the determinant is -(1 + mu) = -1 there
        var found = new DynamicalSystem((x, (1 + mu) * x), (y, -y)).Bifurcations(mu);

        Assert.DoesNotContain(found.Candidates, c => c.Critical == CriticalEigenvalues.ImaginaryPair);

        // at mu = -1 the whole x axis is fixed: reported as not complete
        Assert.NotEqual(SolutionStatus.Complete, found.Status);
        Assert.Empty(found.Proved);
    }

    [Fact]
    public void Brusselator()
    {
        var x = Var.New();
        var y = Var.New();
        var a = Var.New(Domain.PositiveReals);
        var b = Var.New();

        var hopf = Single(new DynamicalSystem((x, a + x * x * y - (b + 1) * x), (y, b * x - x * x * y)), b);

        // x = a, y = b/a, trace b - 1 - a^2, determinant a^2
        Assert.Equal((FlowVerdict.Holds, BifurcationKind.Hopf), (hopf.Verdict, hopf.Kind));
        Same(Q(5), hopf.Value.Substitute(a, Q(2)).Simplify());
        Same(a, hopf[x]);
        Same(Q(1, 2), hopf.Transversality);
        Same(a, hopf.Frequency);

        // at a = 1, with u = x - 1 and s = -(u + y - 2): s' = 0 and u' = -s - u^3 - 2 u s - u^2 s,
        // so 16 l = f_uuu + f_us f_uu = -6; in general l = -(a^2 + 2) / (8 a^2)
        foreach (long at in new long[] { 1, 2, 5 })
        {
            Same(Q(-((at * at) + 2), 8 * at * at), hopf.Coefficient!.Substitute(a, Q(at)).Simplify());
        }

        Assert.Equal((Criticality.Supercritical, BifurcationSide.Above), (hopf.Criticality, hopf.Side));
    }

    [Fact]
    public void WithoutADomainTheDeterminantIsUndecided()
    {
        var x = Var.New();
        var y = Var.New();
        var a = Var.New();
        var b = Var.New();

        var found = new DynamicalSystem((x, a + x * x * y - (b + 1) * x), (y, b * x - x * x * y)).Bifurcations(b);

        Assert.Empty(found.Proved);
    }

    [Fact]
    public void FitzHughNagumoOnsetIsSubcritical()
    {
        var v = Var.New();
        var w = Var.New();
        var current = Var.New();
        Expression a = Q(7, 10), b = Q(4, 5), eps = Q(2, 25);

        var found = new DynamicalSystem((v, v - v * v * v / 3 - w + current), (w, eps * (v + a - b * w))).Bifurcations(current);

        Assert.Equal(SolutionStatus.Complete, found.Status);
        Assert.Equal(2, found.Proved.Length);

        // trace 1 - v^2 - eps b = 0: v = -+ sqrt(117/125); I = (v + a)/b - v + v^3/3
        // 16 l = -2 + 4 b v^2 / (1 - eps b^2), the same at both points and positive
        double root = Math.Sqrt(117.0 / 125);
        double Current(double at) => ((at + 0.7) / 0.8) - at + (at * at * at / 3);
        var lower = found.Proved.Single(h => Value(h[v]) < 0);
        var upper = found.Proved.Single(h => Value(h[v]) > 0);
        Assert.Equal(Current(-root), Value(lower.Value), 1e-9);
        Assert.Equal(Current(root), Value(upper.Value), 1e-9);
        Assert.All(found.Proved, h =>
        {
            Assert.Equal((BifurcationKind.Hopf, Criticality.Subcritical), (h.Kind, h.Criticality!.Value));
            Assert.Equal((-2 + (4 * 0.8 * 0.936 / (1 - (0.08 * 0.64)))) / 16, Value(h.Coefficient!), 1e-9);
        });
        Assert.Equal((BifurcationSide.Below, BifurcationSide.Above), (lower.Side!.Value, upper.Side!.Value));
    }

    [Fact]
    public void ThreeStatesHaveNoHopfAnalysis()
    {
        var x = Var.New();
        var y = Var.New();
        var z = Var.New();
        var r = Var.New();

        var found = new DynamicalSystem((x, r + x * x), (y, -y), (z, -z)).Bifurcations(r);

        Assert.Equal(SolutionStatus.Partial, found.Status);
        Assert.Contains(found.Gaps, g => g.Contains("three or more states", StringComparison.Ordinal));
        Assert.Equal(BifurcationKind.Fold, Assert.Single(found.Proved).Kind);
    }

    [Fact]
    public void TheDomainOfTheParameterIsRespected()
    {
        var x = Var.New();
        var r = Var.New(Domain.PositiveReals);

        // the fold of r + 1 + x^2 is at r = -1
        Assert.Empty(new DynamicalSystem((x, r + 1 + x * x)).Bifurcations(r).Candidates);
    }

    [Fact]
    public void SaturationTermWithAPole()
    {
        var x = Var.New();
        var r = Var.New();
        var system = new DynamicalSystem((x, x * (1 - x) - r * x / (1 + x)));

        // x = 0 or (1 - x)(1 + x) = r; at x = 0: f_x = 1 - r, f_xx = -2 + 2 r, f_xxx = -6 r
        var b = Single(system, r);

        Assert.Equal((FlowVerdict.Holds, BifurcationKind.Pitchfork), (b.Verdict, b.Kind));
        Same(Q(1), b.Value);
        Same(Q(0), b[x]);
        Same(Q(-6), b.Coefficient);
        Assert.Equal((Criticality.Supercritical, BifurcationSide.Below), (b.Criticality, b.Side));
        var rest = system.FixedPoints().Points.Single(p => p[x].Simplify() is ConstantExpression { Value.IsZero: true });
        Assert.Equal(3, rest.Regions().Length);
        Assert.Throws<ArgumentException>(() => system.At((x, -1)));
    }

    [Fact]
    public void PredatorPreyWithSaturation()
    {
        var x = Var.New();
        var y = Var.New();
        var r = Var.New(Domain.PositiveReals);
        var system = new DynamicalSystem((x, x * (1 - x / r) - x * y / (1 + x)), (y, -y / 2 + x * y / (1 + x)));

        var found = system.Bifurcations(r);

        // coexistence x = 1, y = 2 (1 - 1/r): it leaves (1, 0) at r = 1; the top (r - 1)/2 of the prey nullcline passes 1 at r = 3
        Assert.Equal(SolutionStatus.Complete, found.Status);
        Assert.Equal(2, found.Proved.Length);
        var exchange = found.Proved.Single(b => b.Kind == BifurcationKind.Transcritical);
        Same(Q(1), exchange.Value);
        Same(Q(1), exchange[x]);
        Same(Q(0), exchange[y]);
        var hopf = found.Proved.Single(b => b.Kind == BifurcationKind.Hopf);
        Same(Q(3), hopf.Value);
        Same(Q(1), hopf[x]);
        Same(Q(4, 3), hopf[y]);
        Assert.Equal((Criticality.Supercritical, BifurcationSide.Above), (hopf.Criticality, hopf.Side));

        // (-1, ...) is no point although the denominators were cleared
        var points = system.FixedPoints().Points;
        Assert.Equal(3, points.Length);
        Assert.All(points, p => Assert.NotEmpty(p.Regions()));
    }

    [Fact]
    public void ParameterInTheDenominator()
    {
        var x = Var.New();
        var r = Var.New();
        var system = new DynamicalSystem((x, x * (1 - x) - x / r));

        // x = 0 and x = 1 - 1/r cross at r = 1; r = 0 is outside the domain
        var b = Single(system, r);

        Assert.Equal(BifurcationKind.Transcritical, b.Kind);
        Same(Q(1), b.Value);
        Assert.Equal(2, system.FixedPoints().Points.Length);
    }

    [Fact]
    public void MapsWithAPole()
    {
        var x = Var.New();
        var y = Var.New();
        var r = Var.New(Domain.PositiveReals);
        var map = new IteratedMap((x, x * (1 - x / r) - x * y / (1 + x)), (y, -y / 2 + x * y / (1 + x)));

        var found = map.FixedPoints();

        // f(p) = p: y = 0 gives x = 0 only, else x = -3 and y = -6 / r; no orbit at the pole x = -1
        Assert.Equal(2, found.Orbits.Length);
        Assert.All(found.Orbits, o => Assert.False((o.Points[0][x] + 1).Simplify() is ConstantExpression { Value.IsZero: true }));
    }

    [Fact]
    public void FamiliesOfFoldsAreReportedAsAGap()
    {
        var x = Var.New();
        var r = Var.New();

        var found = new DynamicalSystem((x, r - Fn.Sin(x))).Bifurcations(r);

        Assert.Equal(SolutionStatus.Unknown, found.Status);
        Assert.Empty(found.Candidates);
        Assert.NotEmpty(found.Gaps);
    }

    [Fact]
    public void OnlyParametersOfTheSystem()
    {
        var x = Var.New();
        var r = Var.New();
        var other = Var.New();
        var system = new DynamicalSystem((x, r + x * x));

        Assert.Throws<ArgumentException>(() => system.Bifurcations(x));
        Assert.Contains("parameter", Assert.Throws<ArgumentException>(() => system.Bifurcations(other)).Message, StringComparison.Ordinal);
    }
}
