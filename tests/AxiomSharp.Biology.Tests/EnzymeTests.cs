using AxiomSharp.Dynamics;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Biology.Tests;

public class EnzymeTests
{
    private static void Equal(Expression expected, Expression actual)
        => Assert.Equal((Expression)0, AxiomSharp.Calculus.ExpressionTidy.Tidy(expected - actual));

    // E + S <-> ES -> E + P, optionally with an inhibitor on E, on ES or both (dead ends, reversible)
    private static (EnzymeSteadyState State, MichaelisMentenLaw Law) Mechanism(InhibitionKind kind, Expression s, Expression i,
        Expression k1, Expression k2, Expression k3, Expression on, Expression off, Expression on2, Expression off2)
    {
        var free = EnzymeState.New("E");
        var complex = EnzymeState.New("ES");
        var blocked = EnzymeState.New("EI");
        var both = EnzymeState.New("ESI");
        var substrate = Ligand.Substrate(s, "S");
        var inhibitor = Ligand.Inhibitor(i, "I");
        var product = Ligand.Product(name: "P");
        var steps = new List<EnzymeStep>
        {
            EnzymeStep.Binding(free, complex, substrate, (Si<AssociationRate>)k1),
            EnzymeStep.Step(complex, free, (Si<Frequency>)k2),
            EnzymeStep.Step(complex, free, (Si<Frequency>)k3).Releasing(product),
        };
        Expression? competitive = null, uncompetitive = null;
        if (kind is InhibitionKind.Competitive or InhibitionKind.Mixed)
        {
            steps.Add(EnzymeStep.Binding(free, blocked, inhibitor, (Si<AssociationRate>)on));
            steps.Add(EnzymeStep.Step(blocked, free, (Si<Frequency>)off));
            competitive = off / on;
        }

        if (kind is InhibitionKind.Uncompetitive or InhibitionKind.Mixed)
        {
            steps.Add(EnzymeStep.Binding(complex, both, inhibitor, (Si<AssociationRate>)on2));
            steps.Add(EnzymeStep.Step(both, complex, (Si<Frequency>)off2));
            uncompetitive = off2 / on2;
        }

        var e0 = Var.New();
        var state = new EnzymeMechanism([.. steps]).SteadyState((Si<Concentration>)e0);
        var law = new MichaelisMentenLaw((Si<ReactionVelocity>)(k3 * e0), (Si<Concentration>)((k2 + k3) / k1),
            competitive is null ? (Si<Concentration>?)null : (Si<Concentration>)competitive, uncompetitive is null ? (Si<Concentration>?)null : (Si<Concentration>)uncompetitive);
        return (state, law);
    }

    [Theory]
    [InlineData(InhibitionKind.None)]
    [InlineData(InhibitionKind.Competitive)]
    [InlineData(InhibitionKind.Uncompetitive)]
    [InlineData(InhibitionKind.Mixed)]
    public void KingAltmanGivesTheKnownRateLawsWithLetters(InhibitionKind kind)
    {
        var s = Var.New();
        var i = Var.New();
        var k1 = Var.New();
        var k2 = Var.New();
        var k3 = Var.New();
        var on = Var.New();
        var off = Var.New();
        var on2 = Var.New();
        var off2 = Var.New();
        var (state, law) = Mechanism(kind, s, i, k1, k2, k3, on, off, on2, off2);
        var expected = law.Velocity((Si<Concentration>)s, kind == InhibitionKind.None ? (Si<Concentration>?)null : (Si<Concentration>)i);
        Assert.Equal(kind, law.Kind);
        Equal(expected, state.Velocity());
    }

    [Fact]
    public void KingAltmanAgreesWithTheLinearSteadyStateForRandomMechanisms()
    {
        var random = new Random(101);
        Rational Number() => new(random.Next(1, 10), random.Next(1, 10));
        for (var round = 0; round < 200; round++)
        {
            var n = random.Next(2, 6);
            var states = Enumerable.Range(0, n).Select(k => EnzymeState.New("E" + k)).ToArray();
            var ligand = Ligand.Substrate((Si<Concentration>)Number(), "S");
            var product = Ligand.Product(name: "P");
            var steps = new List<EnzymeStep>();
            var rate = new Rational[n, n];
            var released = new Rational[n];
            void Add(int a, int b, bool binds, bool releases)
            {
                var k = Number();
                if (binds)
                {
                    steps.Add(EnzymeStep.Binding(states[a], states[b], ligand, (Si<AssociationRate>)k));
                    k *= ((ConstantExpression)ligand.Concentration).Value;
                }
                else
                {
                    var step = EnzymeStep.Step(states[a], states[b], (Si<Frequency>)k);
                    steps.Add(releases ? step.Releasing(product) : step);
                    released[a] += releases ? k : Rational.Zero;
                }

                rate[a, b] += k;
            }

            // a cycle through all states keeps the steady state unique; further arrows are random
            for (var a = 0; a < n; a++)
            {
                Add(a, (a + 1) % n, random.Next(2) == 0, false);
            }

            Add(1, 0, false, true);
            for (var extra = random.Next(6); extra > 0; extra--)
            {
                var a = random.Next(n);
                Add(a, (a + 1 + random.Next(n - 1)) % n, random.Next(3) == 0, random.Next(3) == 0);
            }

            var expected = SteadyShares(rate);
            var solved = new EnzymeMechanism([.. steps]).SteadyState(7);
            for (var a = 0; a < n; a++)
            {
                Assert.Equal((Expression)expected[a], solved.Share(states[a]));
            }

            var velocity = Enumerable.Range(0, n).Aggregate(Rational.Zero, (sum, a) => sum + released[a] * expected[a]) * 7;
            Assert.Equal((Expression)velocity, (Expression)solved.Velocity());
        }
    }

    // the independent route: inflow = outflow for all states but one, and the shares add up to 1
    private static Rational[] SteadyShares(Rational[,] rate)
    {
        var n = rate.GetLength(0);
        var a = new Rational[n, n + 1];
        for (var i = 0; i < n - 1; i++)
        {
            for (var j = 0; j < n; j++)
            {
                if (i != j)
                {
                    a[i, j] += rate[j, i];
                    a[i, i] -= rate[i, j];
                }
            }
        }

        for (var j = 0; j <= n; j++)
        {
            a[n - 1, j] = Rational.One;
        }

        for (var column = 0; column < n; column++)
        {
            var pivot = column;
            while (a[pivot, column].IsZero)
            {
                pivot++;
            }

            for (var j = 0; j <= n; j++)
            {
                (a[column, j], a[pivot, j]) = (a[pivot, j], a[column, j]);
            }

            for (var i = 0; i < n; i++)
            {
                if (i != column && !a[i, column].IsZero)
                {
                    var factor = a[i, column] / a[column, column];
                    for (var j = column; j <= n; j++)
                    {
                        a[i, j] -= factor * a[column, j];
                    }
                }
            }
        }

        return [.. Enumerable.Range(0, n).Select(i => a[i, n] / a[i, i])];
    }

    [Fact]
    public void EveryQuantityOfTheLawComesBack()
    {
        var law = new MichaelisMentenLaw(10, 2, 3, 5);
        var v = law.Velocity(4, 6); // 10*4 / (2*3 + 4*11/5) = 200/74
        Equal(new Rational(100, 37), v);
        Equal(4, law.SubstrateFor(v, 6));
        Equal(6, law.InhibitorFor(v, 4));
        Equal(10, law.MaximumFrom(v, 4, 6));
        Equal(2, law.MichaelisFrom(v, 4, 6));
        Equal(3, law.CompetitiveFrom(v, 4, 6));
        Equal(5, law.UncompetitiveFrom(v, 4, 6));
        Equal(20, law.CatalyticConstant(new Rational(1, 2)).Value);
        Equal(new Rational(1, 2), law.EnzymeFor(20));
    }

    [Fact]
    public void TimeCourseAgreesWithTheCompiledFlowAndComesBack()
    {
        var law = new MichaelisMentenLaw(2, 1, 4);
        var s = Var.New();
        var flow = new DynamicalSystem((s, -2 * s / (new Rational(3, 2) + s))).Compile<double>().Trajectory(3, (s, 5.0));
        var left = law.SubstrateAt(3, 5, 2).Value; // alpha = 1 + 2/4
        var number = Real.FromExpression(left).ToString(20);
        Assert.Equal(flow[s][^1], double.Parse(number, System.Globalization.CultureInfo.InvariantCulture), 1e-6);
        Assert.Equal(3.0, law.TimeTo((Si<Concentration>)left, 5, 2).Value.EvaluateDouble(), 1e-9);
        Assert.Equal(5.0, law.InitialFor((Si<Concentration>)left, 3, 2).Value.EvaluateDouble(), 1e-9);
        Assert.Equal(2.0, law.MaximumFromCourse(5, (Si<Concentration>)left, 3, 2).Value.EvaluateDouble(), 1e-9);
        Assert.Equal(1.0, law.MichaelisFromCourse(5, (Si<Concentration>)left, 3, 2).Value.EvaluateDouble(), 1e-9);
        Equal(5, law.SubstrateAt(0, 5));
        Equal(0, law.TimeTo(5, 5));
    }

    [Fact]
    public void UnitsAreConverted()
    {
        var law = new MichaelisMentenLaw((Si<ReactionVelocity>)2, 0.5.MolesPerLiter());
        Equal(500, law.Michaelis);
        Equal(1, law.Velocity(500));
        var free = EnzymeState.New();
        var bound = EnzymeState.New();
        var substrate = Ligand.Substrate(1.MolesPerLiter());
        var step = EnzymeStep.Binding(free, bound, substrate, Rates.PerMolarSecond(3));
        var state = new EnzymeMechanism(step, EnzymeStep.Step(bound, free, 6)).SteadyState(1);
        Assert.Equal("substrate", substrate.Name);
        Equal(new Rational(1, 3), state.Share(bound)); // on 3/s, off 6/s
        Equal(new Rational(2, 3), state.Share(free));
    }

    [Fact]
    public void VelocityHasNoCommonNumericalContent()
    {
        var s = Var.New();
        var free = EnzymeState.New();
        var bound = EnzymeState.New();
        var substrate = Ligand.Substrate((Si<Concentration>)s);
        var product = Ligand.Product();
        var state = new EnzymeMechanism(
            EnzymeStep.Binding(free, bound, substrate, Rates.PerMolarSecond(1_000_000)),
            EnzymeStep.Step(bound, free, 100),
            EnzymeStep.Step(bound, free, 50).Releasing(product)).SteadyState(1);
        // v = 50 * 1000 s / (1000 s + 150), content 50; the share 1000 s / (1000 s + 150), content 50
        Assert.Equal("1000 * s / (20 * s + 3)", state.Velocity().Value.ToString());
        Assert.Equal("20 * s / (20 * s + 3)", state.Share(bound).ToString());
        Assert.Equal("3 / (20 * s + 3)", state.ConcentrationOf(free).Value.ToString());
    }

    [Fact]
    public void MisuseSaysWhatIsWrong()
    {
        var a = EnzymeState.New("a");
        var b = EnzymeState.New("b");
        var c = EnzymeState.New("c");
        var s = Ligand.Substrate(1, "s");
        var p = Ligand.Product(name: "p");
        Assert.Throws<ArgumentException>(() => EnzymeStep.Step(a, a, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => EnzymeStep.Step(a, b, -1));
        Assert.Throws<InvalidOperationException>(() => EnzymeStep.Binding(a, b, s, 1).Releasing(p));
        Assert.Throws<ArgumentException>(() => EnzymeStep.Step(a, b, 1).Releasing(s));
        var dead = new EnzymeMechanism(EnzymeStep.Step(a, b, 1), EnzymeStep.Step(a, c, 1));
        Assert.Contains("not unique", Assert.Throws<InvalidOperationException>(() => dead.SteadyState(1)).Message);
        var fine = new EnzymeMechanism(EnzymeStep.Step(a, b, 1), EnzymeStep.Step(b, a, 1)).SteadyState(1);
        Assert.Throws<ArgumentException>(() => fine.Share(c));
        Assert.Throws<ArgumentException>(() => fine.Velocity(p));
        Assert.Throws<InvalidOperationException>(() => fine.Velocity());
        var law = new MichaelisMentenLaw(10, 2);
        Assert.Throws<ArgumentException>(() => law.Velocity(1, 1));
        Assert.Throws<ArgumentException>(() => law.SubstrateFor(10));
        Assert.Throws<InvalidOperationException>(() => law.InhibitorFor(1, 1));
        Assert.Throws<ArgumentException>(() => law.MichaelisFrom(11, 1));
        Assert.Throws<ArgumentException>(() => law.TimeTo(5, 4));
        Assert.Throws<ArgumentException>(() => law.InitialFor(0, 1));
        Assert.Throws<ArgumentException>(() => law.MichaelisFromCourse(100, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MichaelisMentenLaw(10, 0));
        Assert.Throws<ArgumentException>(() => new MichaelisMentenLaw(10, double.NaN));
    }
}
