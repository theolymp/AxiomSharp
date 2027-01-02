using AxiomSharp.Biology;
using AxiomSharp.Dynamics;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Biology.Tests;

public class EpidemicTests
{
    private static bool Same(Expression a, Expression b) => AxiomSharp.Calculus.ExpressionTidy.Tidy(a - b) is ConstantExpression { Value.IsZero: true }
        || (a - b).Simplify() is ConstantExpression { Value.IsZero: true };

    [Fact]
    public void ReproductionNumberWithLettersMatchesTheKnownForms()
    {
        var beta = Var.New();
        var gamma = Var.New();
        var sigma = Var.New();
        var mu = Var.New();
        double Value(Expression e) => e.EvaluateDouble(("beta", 3), ("gamma", 1), ("sigma", 2), ("mu", 5));
        // by hand: one infected stage beta/(gamma+mu), with a latent stage additionally sigma/(sigma+mu)
        Assert.Equal(3.0, Value(Epidemic.Sir(beta, gamma).Reproduction().Value), 1e-12);
        Assert.Equal(0.5, Value(Epidemic.Sir(beta, gamma, mu).Reproduction().Value), 1e-12);
        Assert.Equal(0.5, Value(Epidemic.Sis(beta, gamma, mu).Reproduction().Value), 1e-12);
        Assert.Equal(0.5 * 2.0 / 7.0, Value(Epidemic.Seir(beta, sigma, gamma, mu).Reproduction().Value), 1e-12);
    }

    [Fact]
    public void ReadyModelsHaveExactThresholds()
    {
        var sir = Epidemic.Sir(new Rational(1, 2), new Rational(1, 4));
        var r0 = sir.Reproduction();
        Assert.Equal((Expression)2, r0.Value);
        Assert.Equal((Expression)new Rational(1, 2), r0.HerdImmunityThreshold);
        Assert.Equal((Expression)0, Epidemic.Sir(1, 2).Reproduction().HerdImmunityThreshold);
        Assert.Equal((Expression)3, Epidemic.Sir(Rates.Per(3, 4.Days()), Rates.Once(4.Days())).Reproduction().Value);
    }

    [Fact]
    public void TwoHostModelUsesThePerronRoot()
    {
        // vector and host infect each other: K has zeros on the diagonal, R0 is the root of the product
        var (s, i) = (Compartment.New("s"), Compartment.Infected("i"));
        var (v, w) = (Compartment.New("v"), Compartment.Infected("w"));
        var model = new CompartmentModel(
            Flow.Infection(s, i, 8 * s.Size * w.Size), Flow.Infection(v, w, 2 * v.Size * i.Size),
            Flow.Death(i, 2 * i.Size), Flow.Death(w, 2 * w.Size));
        var r0 = model.Reproduction((s, 1), (v, 1));
        Assert.Equal((Expression)2, r0.Value); // sqrt(8/2 * 2/2)
    }

    [Fact]
    public void IndependentStrainsGiveTheLargestAndLettersKeepTheBlocks()
    {
        var s = Compartment.New("s");
        var (i, j) = (Compartment.Infected("i"), Compartment.Infected("j"));
        CompartmentModel Model(Expression a, Expression b) => new(
            Flow.Infection(s, i, a * s.Size * i.Size), Flow.Infection(s, j, b * s.Size * j.Size),
            Flow.Death(i, 1 * i.Size), Flow.Death(j, 1 * j.Size));
        Assert.Equal((Expression)3, Model(2, 3).Reproduction((s, 1)).Value);
        var (p, q) = (Var.New(), Var.New());
        var open = Model(p, q).Reproduction((s, 1));
        Assert.Equal(2, open.Blocks.Length);
        Assert.Contains("depends on the letters", Assert.Throws<InvalidOperationException>(() => open.Value).Message);
    }

    [Fact]
    public void DiseaseFreeStateIsSolvedOrAskedFor()
    {
        var s = Compartment.New("s");
        var i = Compartment.Infected("i");
        var born = new CompartmentModel(Flow.Birth(s, 5), Flow.Death(s, 1 * s.Size), Flow.Infection(s, i, s.Size * i.Size), Flow.Death(i, 2 * i.Size));
        Assert.Equal((Expression)new Rational(5, 2), born.Reproduction().Value); // s = 5, R0 = 5/2
        var closed = new CompartmentModel(Flow.Infection(s, i, s.Size * i.Size), Flow.Death(i, 2 * i.Size));
        Assert.Contains("give them", Assert.Throws<ArgumentException>(() => closed.Reproduction()).Message);
        Assert.Throws<ArgumentException>(() => closed.Reproduction((i, 1)));
        Assert.Throws<ArgumentException>(() => new CompartmentModel(Flow.Birth(i, 1), Flow.Death(i, i.Size * 1)).Reproduction());
        Assert.Throws<ArgumentException>(() => Flow.Infection(i, s, 1));
        Assert.Throws<ArgumentException>(() => Flow.Transfer(s, s, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Flow.Birth(s, -1));
        Assert.Throws<ArgumentException>(() => Epidemic.Sir(double.NaN, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Epidemic.Sir(-1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Epidemic.Sir(1, 0));
    }

    [Fact]
    public void FinalSizeSolvesItsEquationAndAgreesWithTheFlow()
    {
        var sir = Epidemic.Sir(2, 1);
        var end = sir.FinalSize(new Rational(99, 100), new Rational(1, 100));
        var s = end.SusceptibleValue(40);
        // s = s0 exp(-R0 (s0 + i0 - s)) with R0 = 2, s0 + i0 = 1
        var right = new Rational(99, 100) * RationalMath.Exp(-2 * (1 - s), 40);
        Assert.True(Rational.Abs(s - right) < new Rational(1, System.Numerics.BigInteger.Pow(10, 35)));
        var flow = sir.Equations.Compile<double>().Trajectory(80,
            (sir.Susceptible, 0.99), (sir.Infectious, 0.01), (sir.Removed, 0));
        Assert.Equal(s.ToDouble(), flow[sir.Susceptible][^1], 1e-6);
        Assert.Equal(end.AttackedValue().ToDouble(), 1 - s.ToDouble(), 1e-12);
    }

    [Fact]
    public void FinalSizeOfASmallIntroductionAndBelowTheThreshold()
    {
        // R0 = 2: the attacked share z of 1 - z = exp(-2 z) is 0.7968121300200199...
        Assert.Equal(0.7968121300200199, Epidemic.Sir(2, 1).FinalSize().AttackedValue().ToDouble(), 1e-14);
        Assert.Equal((Expression)1, Epidemic.Sir(1, 2).FinalSize().Susceptible);
        Assert.Equal((Expression)1, Epidemic.Sir(1, 1).FinalSize().Susceptible);
        Assert.Equal(0.7968121300200199, Epidemic.Seir(2, 5, 1).FinalSize().AttackedValue().ToDouble(), 1e-14);
        Assert.True(Epidemic.Sir(2, 1).FinalSize().SusceptibleValue(500) > Rational.Zero);
        Assert.Throws<ArgumentOutOfRangeException>(() => Epidemic.Sir(2, 1).FinalSize().SusceptibleValue(501));
        Assert.Throws<ArgumentException>(() => Epidemic.Sir(2, 1).FinalSize(1, new Rational(1, 2)));
        Assert.Throws<InvalidOperationException>(() => Epidemic.Sir(2, 1, 1).FinalSize());
        Assert.Equal(Epidemic.Sir(2, 1).FinalSize(new Rational(99, 100), new Rational(1, 100)).Susceptible,
            Epidemic.Sir(2, 1).FinalSize(infected: new Rational(1, 100)).Susceptible);
        var beta = Var.New();
        var letters = Epidemic.Sir(beta, 1).FinalSize();
        Assert.Throws<InvalidOperationException>(() => letters.SusceptibleValue());
        Assert.Equal(0.20318786997998, letters.Susceptible.EvaluateDouble(("beta", 2)), 1e-12);
    }

    [Fact]
    public void PeakMatchesTheFlow()
    {
        var sir = Epidemic.Sir(3, 1);
        var peak = sir.Peak(new Rational(999, 1000), new Rational(1, 1000));
        Assert.Equal((Expression)new Rational(1, 3), peak.Susceptible);
        var flow = sir.Equations.Compile<double>().Trajectory(20,
            (sir.Susceptible, 0.999), (sir.Infectious, 0.001), (sir.Removed, 0));
        var highest = Enumerable.Range(0, 20001).Max(k => flow.At(k * 0.001, sir.Infectious));
        Assert.Equal(peak.Infected.Evaluate(30).ToDouble(), highest, 1e-5);
        Assert.Equal((Expression)new Rational(1, 100), Epidemic.Sir(1, 2).Peak(new Rational(99, 100), new Rational(1, 100)).Infected);
    }

    [Fact]
    public void SisIsLogistic()
    {
        var sis = Epidemic.Sis(3, 1);
        var flow = sis.Equations.Compile<double>().Trajectory(4, (sis.Susceptible, 0.9), (sis.Infectious, 0.1));
        var exact = sis.InfectedAt(2, new Rational(1, 10));
        Assert.Equal(flow.At(2, sis.Infectious), exact.Evaluate(30).ToDouble(), 1e-6);
        Assert.Equal((Expression)new Rational(1, 12), Epidemic.Sis(1, 1).InfectedAt(2, new Rational(1, 10)));
    }

    [Fact]
    public void LogisticGrowthInEveryDirection()
    {
        var growth = new LogisticGrowth(new Rational(1, 2), 1000, 10);
        var later = growth.At(6);
        Assert.Equal(6.0, growth.TimeTo(later).Value.Evaluate(30).ToDouble(), 1e-20);
        Assert.Equal(0.5, LogisticGrowth.RateFor(1000, 10, 6, later).Value.Evaluate(30).ToDouble(), 1e-20);
        Assert.Equal(1000.0, LogisticGrowth.CapacityFor(new Rational(1, 2), 10, 6, later).Evaluate(30).ToDouble(), 1e-20);
        Assert.Equal(10.0, LogisticGrowth.InitialFor(new Rational(1, 2), 1000, 6, later).Evaluate(30).ToDouble(), 1e-20);
        var x = Var.New();
        var flow = growth.Equation(x).Compile<double>().Trajectory(6, (x, 10.0));
        Assert.Equal(later.Evaluate(30).ToDouble(), flow[x][^1], 1e-4);
        Assert.Throws<ArgumentException>(() => growth.TimeTo(1000));
        Assert.Throws<ArgumentException>(() => growth.TimeTo(5));
        Assert.Throws<ArgumentException>(() => LogisticGrowth.CapacityFor(1, 10, 1, 100));
        Assert.Throws<ArgumentException>(() => LogisticGrowth.InitialFor(1, 100, 10, 200));
        Assert.Equal((Expression)0, growth.TimeTo(10).Value);
    }

    [Fact]
    public void PredatorAndPreyKeepTheInvariant()
    {
        var (x, y) = (Var.New(), Var.New());
        var model = new PredatorPrey(x, y, 1, 2, 3, 4);
        Assert.Equal(FlowVerdict.Holds, model.Verify().Verdict);
        Assert.Equal(((Expression)new Rational(4, 3), (Expression)new Rational(1, 2)), model.Equilibrium);
        var (a, b, c, d) = (Var.New(), Var.New(), Var.New(), Var.New());
        var letters = new PredatorPrey(x, y, a, b, c, d).Verify();
        Assert.Equal((Expression)0, letters.Rate);
        Assert.Equal(FlowVerdict.Holds, letters.Verdict);                                // dV/dx = c - d/x with c, d > 0
        Assert.NotNull(letters.Integral);
    }
}
