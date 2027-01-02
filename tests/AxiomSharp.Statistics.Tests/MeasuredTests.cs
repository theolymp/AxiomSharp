using AxiomSharp.Core;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using AxiomSharp.Units.Solving;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Statistics.Tests;

public class MeasuredTests
{
    private static Rational R(Expression e) => e is ConstantExpression c ? c.Value : e.Evaluate(40);

    private static Rational Number(string text) => decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

    private static void Near(double expected, Rational actual, double relative = 1e-12)
        => Assert.InRange(actual.ToDouble(), expected - Math.Abs(expected) * relative - 1e-300, expected + Math.Abs(expected) * relative + 1e-300);

    [Fact]
    public void ReadingsGiveMeanAndVarianceOfTheMeanExactly()
    {
        // mean 5/2; squares 9/4+1/4+1/4+9/4 = 5; variance of the mean 5/(4*3)
        var m = Measured.FromReadings((Rational)1, 2, 3, 4);

        Assert.Equal(new Rational(5, 2), R(m.Value));
        Assert.Equal(new Rational(5, 12), R(m.Variance));
        Assert.Equal((Rational)3, m.DegreesOfFreedom);
    }

    [Theory]
    [InlineData(ToleranceShape.Rectangular, 3)]
    [InlineData(ToleranceShape.Triangular, 6)]
    public void ToleranceVarianceFollowsFromTheShape(ToleranceShape shape, int divisor)
    {
        var m = Measured.Within(10, new Rational(3, 10), shape);

        Assert.Equal(new Rational(9, 100) / divisor, R(m.Variance));
        Assert.Null(m.DegreesOfFreedom);
    }

    [Fact]
    public void NormalToleranceDividesByItsCoverageFactor()
    {
        var m = Measured.Within(10, new Rational(3, 10), ToleranceShape.Normal, 3);

        Assert.Equal(new Rational(1, 10), R(m.StandardUncertainty));
    }

    [Fact]
    public void TheSameMeasurementTwiceDoesNotCountTwice()
    {
        var a = Measured.Of(5, new Rational(1, 10));
        var b = Measured.Of(5, new Rational(1, 10));
        var x = Var.New();
        var y = Var.New();

        Assert.Equal(Rational.Zero, R((a - a).Variance));
        Assert.Equal(new Rational(1, 25), R((a + a).Variance));
        Assert.Equal(new Rational(1, 50), R((a - b).Variance));
        Assert.Equal(Rational.Zero, R((x - y).Propagate(x.Is(a), y.Is(a)).Result.Variance));
        Assert.Equal(Rational.Zero, R((x - x).Propagate(x.Is(a)).Result.Variance));
        // a result used again stays correlated with its input
        var doubled = (2 * x).Propagate(x.Is(a)).Result;
        Assert.Equal(Rational.Zero, R((doubled - 2 * a).Variance));
        Assert.Equal(Rational.One, R(doubled.Correlation(a)));
    }

    [Fact]
    public void QuantitiesCarryUnitsThroughTheFormula()
    {
        var u = Var.New();
        var i = Var.New();
        var voltage = Measured.Of(12.0m.Volts(), 0.05m.Volts());
        var current = Measured.Of(2.0m.Amperes(), 0.01m.Amperes());

        var r = (u / i).Propagate(u.Is(voltage), i.Is(current));

        Assert.Equal((Rational)6, R(r.Value));
        // (6*0.05/12)^2 + (6*0.01/2)^2
        Assert.Equal(new Rational(625, 1000000) + new Rational(9, 10000), R(r.Result.Variance));
        Assert.Equal(PhysicalUnit.SI(12.0m.Volts().ToQuantity().Dimensions / 2.0m.Amperes().ToQuantity().Dimensions).Symbol, r.Result.Unit.Symbol);
        Assert.Equal(new Rational(1, 2), R(r[u].Sensitivity));
        Assert.Equal(Rational.One, R(r.Budget.Aggregate((Expression)Expression.Constant(Rational.Zero), (s, l) => s + l.Share).Simplify()));
        Assert.Equal("6.000(39) " + r.Result.Unit.Symbol, r.Result.ToString());
    }

    [Fact]
    public void AnExactQuantityIsAnInputWithoutUncertainty()
    {
        var m = Var.New();
        var g = Var.New();
        var mass = Measured.Of(2.Kilograms(), 10.Grams());

        var force = (m * g).Propagate(m.Is(mass), g.Is(new Rational(981, 100)));

        Assert.Equal(new Rational(981, 100) / 100, R(force.StandardUncertainty));
    }

    [Fact]
    public void CorrelatedInputs()
    {
        var x = Var.New();
        var y = Var.New();
        var a = Measured.Of(10, new Rational(3, 10));
        var b = Measured.Of(20, new Rational(4, 10));

        var sum = (x + y).Propagate(x.Is(a), y.Is(b), Correlation.Between(a, b, new Rational(1, 2)));
        var full = (x - y).Propagate(x.Is(a), y.Is(b), Correlation.Between(a, b, 1));

        Assert.Equal(new Rational(9 + 16 + 12, 100), R(sum.Result.Variance));
        Assert.Equal(new Rational(1, 100), R(full.Result.Variance));
        var shares = sum.Budget.Select(l => R(l.Share)).ToArray();
        Assert.Equal(Rational.One, shares[0] + shares[1]);
    }

    [Fact]
    public void ContradictingCorrelationsAreRefused()
    {
        var x = Var.New();
        var y = Var.New();
        var z = Var.New();
        var a = Measured.Of(1, 1);
        var b = Measured.Of(1, 1);
        var c = Measured.Of(1, 1);
        var minus = new Rational(-9, 10);

        var e = Assert.Throws<ArgumentException>(() => (x + y + z).Propagate(x.Is(a), y.Is(b), z.Is(c),
            Correlation.Between(a, b, minus), Correlation.Between(a, c, minus), Correlation.Between(b, c, minus)));
        Assert.Contains("semidefinite", e.Message);
        Assert.Throws<ArgumentException>(() => Correlation.Between(a, a, 0));
        Assert.Throws<ArgumentException>(() => Correlation.Between(a + b, c, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Correlation.Between(a, b, 2));
    }

    [Fact]
    public void WelchSatterthwaite()
    {
        var x = Var.New();
        var y = Var.New();
        var a = Measured.Of(1, 3, 4);
        var b = Measured.Of(1, 4, 9);

        var r = (x + y).Propagate(x.Is(a), y.Is(b)).Result;

        // 25^2 / (81/4 + 256/9)
        Assert.Equal((Rational)625 / (new Rational(81, 4) + new Rational(256, 9)), r.DegreesOfFreedom);
        Near(2.1788128296672284, Measured.Of(0, 1, 12).CoverageFactor(new Rational(95, 100)), 1e-9);
    }

    [Fact]
    public void VanishingDerivativesAreAnAnswerOfTheirOwn()
    {
        var x = Var.New();
        var a = Measured.Of(0, new Rational(1, 2));

        var r = Expression.Pow(x, 2).Propagate(x.Is(a));

        Assert.Equal(PropagationStatus.FirstDerivativesVanish, r.Status);
        var e = Assert.Throws<InvalidOperationException>(() => r.Result);
        Assert.Contains("SecondOrder", e.Message);
        // x = sigma z: mean sigma^2, variance 2 sigma^4
        Assert.Equal(new Rational(1, 4), R(r.SecondOrder.Bias));
        Assert.Equal(new Rational(1, 8), R(r.SecondOrder.Variance));
        var mc = r.MonteCarlo(200_000, 1);
        Assert.InRange(mc.Mean.ToDouble(), 0.24, 0.26);
        Assert.InRange(mc.StandardDeviation.ToDouble() * mc.StandardDeviation.ToDouble(), 0.118, 0.132);
    }

    [Fact]
    public void SecondOrderOfAProductOfIndependentValues()
    {
        var x = Var.New();
        var y = Var.New();

        var r = (x * y).Propagate(x.Is(Measured.Of(3, 2)), y.Is(Measured.Of(5, 7)));

        // 25*4 + 9*49 + 4*49
        Assert.Equal((Rational)737, R(r.SecondOrder.Variance));
        Assert.Equal((Rational)15, R(r.SecondOrder.Mean));
    }

    [Fact]
    public void AKinkIsNotDifferentiable()
    {
        var x = Var.New();

        // |x| has the slopes -1 and 1 at 0, so neither 0 nor 1 is the sensitivity there
        Assert.Equal(PropagationStatus.NotDifferentiable, Fn.Abs(x).Propagate(x.Is(Measured.Of(0, 1))).Status);

        // x |x| has the slope 0 from both sides: differentiable, only the linear formula says nothing
        Assert.Equal(PropagationStatus.FirstDerivativesVanish, (x * Fn.Abs(x)).Propagate(x.Is(Measured.Of(0, 1))).Status);

        // away from the kink the slope is -1: the uncertainty stays 1
        var r = Fn.Abs(x).Propagate(x.Is(Measured.Of(-3, 1)));
        Assert.Equal(PropagationStatus.Linear, r.Status);
        Assert.Equal((Rational)1, R(r.StandardUncertainty));
    }

    [Fact]
    public void NotDifferentiable()
    {
        var x = Var.New();

        var r = Expression.Sqrt(x).Propagate(x.Is(Measured.Of(0, 1)));

        Assert.Equal(PropagationStatus.NotDifferentiable, r.Status);
        Assert.Throws<InvalidOperationException>(() => r.Result);
        var mc = r.MonteCarlo(10_000, 3);
        Assert.InRange(mc.Rejected, 4700, 5300);
    }

    [Fact]
    public void MonteCarloAgreesWithLinearPropagationAndIsReproducible()
    {
        var u = Var.New();
        var r = Var.New();
        var result = (u * u / r).Propagate(u.Is(Measured.Within(230, 2, ToleranceShape.Rectangular)), r.Is(Measured.Of(100, new Rational(1, 2))));

        var mc = result.MonteCarlo(400_000, 7);

        Near(R(result.StandardUncertainty).ToDouble(), mc.StandardDeviation, 0.01);
        Assert.Equal(mc, result.MonteCarlo(400_000, 7));
    }

    [Fact]
    public void MonteCarloSamplesCorrelatedInputsJointly()
    {
        var x = Var.New();
        var y = Var.New();
        var a = Measured.Of(10, new Rational(3, 10));
        var b = Measured.Of(20, new Rational(4, 10));

        var mc = (x - y).Propagate(x.Is(a), y.Is(b), Correlation.Between(a, b, new Rational(9, 10))).MonteCarlo(200_000, 5);

        // 0.09 + 0.16 - 2*0.9*0.12 = 0.034
        Assert.InRange(mc.StandardDeviation.ToDouble(), Math.Sqrt(0.034) * 0.99, Math.Sqrt(0.034) * 1.01);
    }

    [Fact]
    public void SensitivitiesAgreeWithFiniteDifferences()
    {
        var x = Var.New();
        var y = Var.New();
        var z = Var.New();
        var formula = Fn.Exp(x / y) * Fn.Sin(z) + Fn.Ln(y * z) / x;
        var result = formula.Propagate(x.Is(Measured.Of(new Rational(13, 10), 1)), y.Is(Measured.Of(new Rational(7, 10), 1)), z.Is(Measured.Of(2, 1)));
        double F(double a, double b, double c) => Math.Exp(a / b) * Math.Sin(c) + Math.Log(b * c) / a;
        const double h = 1e-6;

        Near((F(1.3 + h, 0.7, 2) - F(1.3 - h, 0.7, 2)) / (2 * h), R(result[x].Sensitivity), 1e-6);
        Near((F(1.3, 0.7 + h, 2) - F(1.3, 0.7 - h, 2)) / (2 * h), R(result[y].Sensitivity), 1e-6);
        Near((F(1.3, 0.7, 2 + h) - F(1.3, 0.7, 2 - h)) / (2 * h), R(result[z].Sensitivity), 1e-6);
    }

    [Theory]
    [InlineData("1234", "3", "1234.0(3.0)", "1234.0 +/- 3.0")]
    [InlineData("1.23449", "0.005", "1.2345(50)", "1.2345 +/- 0.0050")]
    [InlineData("12.34", "1.5", "12.3(1.5)", "12.3 +/- 1.5")]
    [InlineData("12345", "300", "12350(300)", "12350 +/- 300")]
    [InlineData("12345", "3000", "12300(3000)", "12300 +/- 3000")]
    [InlineData("0.5", "0.0996", "0.50(10)", "0.50 +/- 0.10")]
    [InlineData("-2.5", "1.2", "-2.5(1.2)", "-2.5 +/- 1.2")]
    public void Notation(string value, string uncertainty, string parentheses, string plusMinus)
    {
        var m = Measured.Of(Number(value), Number(uncertainty));
        var stored = R(m.Value);

        Assert.Equal(parentheses, m.ToString(UncertaintyNotation.Parentheses));
        Assert.Equal(plusMinus, m.ToString(UncertaintyNotation.PlusMinus));
        Assert.Equal(stored, R(m.Value));
    }

    [Fact]
    public void NotationWithUnitAndDigits()
    {
        var m = Measured.Of(1.234m.Volts(), 0.005m.Volts());

        Assert.Equal("1.234(5) V", m.ToString(UncertaintyNotation.Parentheses, 1));
        Assert.Equal("(1.234 +/- 0.005) V", m.ToString(UncertaintyNotation.PlusMinus, 1));
        Assert.Contains(@"\pm", m.ToLatex());
        Assert.Throws<ArgumentException>(() => m.ToString(UncertaintyNotation.Unspecified));
    }

    [Fact]
    public void MisuseNamesTheCause()
    {
        var x = Var.New();
        var y = Var.New();
        var a = Measured.Of(1, 1);

        Assert.Contains("y", Assert.Throws<ArgumentException>(() => (x + y).Propagate(x.Is(a))).Message);
        Assert.Contains("does not occur", Assert.Throws<ArgumentException>(() => (x + 1).Propagate(x.Is(a), y.Is(a))).Message);
        Assert.Contains("two values", Assert.Throws<ArgumentException>(() => (x + 1).Propagate(x.Is(a), x.Is(a))).Message);
        Assert.Throws<DimensionalAnalysisException>(() => (x + y).Propagate(x.Is(Measured.Of(1.Volts(), 1.Volts())), y.Is(a)));
        Assert.Throws<DimensionalAnalysisException>(() => a + Measured.Of(1.Volts(), 1.Volts()));
        Assert.Throws<ArgumentException>(() => Measured.Of(1.Volts(), 1.Amperes()));
        Assert.Throws<ArgumentOutOfRangeException>(() => Measured.Of(1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Measured.Of(1, 1, 0));
        Assert.Throws<ArgumentException>(() => Measured.FromReadings((Rational)1));
        Assert.Throws<ArgumentException>(() => Measured.Within(1, 1, ToleranceShape.Unspecified));
        Assert.Throws<ArgumentException>(() => Measured.Within(1, 1, ToleranceShape.Normal));
        Assert.Throws<ArgumentException>(() => Measured.Within(1, 1, ToleranceShape.Rectangular, 2));
        Assert.Throws<DivideByZeroException>(() => a / (a - a));
    }

    [Fact]
    public void ACelsiusUncertaintyIsADifference()
    {
        var t = Measured.Of(20m.Celsius(), 0.5m.DegreesCelsius());

        Assert.Equal(new Rational(29315, 100), R(t.Value));
        Assert.Equal(new Rational(1, 4), R(t.Variance));
    }
}
