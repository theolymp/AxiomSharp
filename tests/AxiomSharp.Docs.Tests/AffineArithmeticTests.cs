using AxiomSharp.FunctionalAnalysis;

namespace AxiomSharp.Docs.Tests;

/// <summary>Affine enclosures against values at grid points of the box and against plain interval arithmetic.</summary>
public class AffineArithmeticTests
{
    private static readonly VariableExpression X = (VariableExpression)Expression.Variable("x");
    private static readonly VariableExpression Y = (VariableExpression)Expression.Variable("y");
    private static readonly Rational Slack = new(1, 1_000_000_000_000);

    private static RationalInterval Range(Rational lower, Rational upper) => new(lower, upper);

    private static Expression Sample(int which) => which switch
    {
        0 => (X * Y) - X,
        1 => (X - Y) * (X + Y),
        2 => (Expression.Pow(X, 3) - (2 * X * Y)) / ((Y * Y) + 1),
        3 => Fn.Exp(X) - (X * Fn.Sin(Y)),
        4 => Fn.Sqrt((X * X) + (Y * Y) + 1) - X,
        5 => Fn.Ln((X * X) + 2) * Fn.Cos(X - Y),
        6 => 1 / ((X * X) + (Y * Y) - (X / 100) + 1),
        7 => Fn.Sin(X) - X + (Expression.Pow(X, 3) / 6),
        _ => Fn.Tanh(X * Y) + (Expression.Pow(X, 4) - Expression.Pow(Y, 2)),
    };

    public static TheoryData<int> Samples => new(Enumerable.Range(0, 9));

    [Theory]
    [MemberData(nameof(Samples))]
    public void TheBoundContainsTheValuesAtAllGridPoints(int which)
    {
        var e = Sample(which);
        foreach (var (x, y) in new[]
        {
            (Range(0, 1), Range(-1, 2)), (Range(-3, -1), Range(2, 5)), (Range(new(1, 2), new(5, 8)), Range(0, 0)), (Range(-7, 4), Range(-1, 1)),
        })
        {
            var bounds = AffineArithmetic.Bound(e, X.Over(x.Lower, x.Upper), Y.Over(y.Lower, y.Upper));
            var own = bounds.Form.ToInterval();
            for (int i = 0; i <= 8; i++)
            {
                for (int j = 0; j <= 8; j++)
                {
                    var value = e.Substitute("x", Expression.Constant(x.Lower + (x.Width * i / 8)))
                        .Substitute("y", Expression.Constant(y.Lower + (y.Width * j / 8))).Evaluate(20);
                    foreach (var enclosure in new[] { bounds.Bound, own, bounds.Interval ?? bounds.Bound })
                    {
                        Assert.True(enclosure.Lower - Slack <= value && value <= enclosure.Upper + Slack, $"{e}: {value} outside {enclosure}");
                    }
                }
            }

            if (bounds.Interval is { } plain)
            {
                Assert.True(plain.Lower - Slack <= bounds.Bound.Lower && bounds.Bound.Upper <= plain.Upper + Slack);
            }
        }
    }

    [Fact]
    public void SharedSymbolsCancel()
    {
        var x = AffineForm.From(0, 10);
        Assert.Equal(AffineForm.Constant(0), x - x);
        // two symbols are independent
        Assert.Equal(new(-10, 10), (AffineForm.From(0, 10) - AffineForm.From(0, 10)).ToInterval());
        // x = 5 + 5e: (5 + 5e)(5 - 5e) = 25 - 25 e^2 with e^2 in [0, 1]
        Assert.Equal(new(0, 25), (x * (10 - x)).ToInterval());
        var bounds = AffineArithmetic.Bound(X * (10 - X), X.Over(0, 10));
        Assert.Equal(new(0, 100), bounds.Interval);
        Assert.Equal(new(0, 25), bounds.Bound);
    }

    [Fact]
    public void AffineIsNotAlwaysTighter()
    {
        // x = e: x*x is [0, 1] by both
        var square = AffineArithmetic.Bound(Expression.Pow(X, 2), X.Over(-1, 1));
        Assert.Equal(new(0, 1), square.Bound);
        // (1 + e1)(1 + e2) = 1 + e1 + e2 + [-1, 1] reaches -2 although the range is [0, 4]
        var product = AffineForm.From(0, 2) * AffineForm.From(0, 2);
        Assert.Equal(new(-2, 4), product.ToInterval());
        Assert.Equal(new(0, 4), AffineArithmetic.Bound(X * Y, X.Over(0, 2), Y.Over(0, 2)).Bound);
    }

    [Fact]
    public void FunctionsOfAFormEncloseTheValues()
    {
        var symbol = new NoiseSymbol("u");
        var x = AffineForm.From(1, 2, symbol);
        var forms = new (AffineForm Form, Func<Rational, Rational> F)[]
        {
            (x.Exp(), v => RationalMath.Exp(v, 30)), (x.Ln(), v => RationalMath.Ln(v, 30)), (x.Sqrt(), v => RationalMath.Sqrt(v, 30)),
            (x.Reciprocal(), v => 1 / v), (x.Sin(), v => RationalMath.Sin(v, 30)), (x.Cos(), v => RationalMath.Cos(v, 30)),
            (x.Square(), v => v * v), (x.Pow(5), v => Rational.Pow(v, 5)), (x.Pow(-2), v => 1 / (v * v)), (1 / x, v => 1 / v),
        };
        foreach (var (form, f) in forms)
        {
            for (int i = 0; i <= 20; i++)
            {
                // x = 3/2 + u/2: at this u the terms of the other symbols make up the difference
                var u = new Rational(i - 10, 10);
                var value = f(new Rational(3, 2) + (u / 2));
                var linear = form.Center + (form.CoefficientOf(symbol) * u);
                var rest = form.Radius - Rational.Abs(form.CoefficientOf(symbol));
                Assert.True(Rational.Abs(value - linear) <= rest + Slack, $"{form} at {u}");
            }
        }
    }

    [Fact]
    public void MisuseIsRefused()
    {
        Assert.Throws<ArgumentException>(() => AffineForm.From(1, 0));
        Assert.Throws<ArgumentException>(() => X.Over(1, 0));
        Assert.Throws<ArgumentException>(() => AffineArithmetic.Bound(X + Y, X.Over(0, 1)));
        Assert.Throws<ArgumentException>(() => AffineArithmetic.Bound(X, X.Over(0, 1), X.Over(0, 2)));
        Assert.Throws<ArgumentException>(() => AffineArithmetic.Bound(X, default(VariableRange)));
        Assert.Throws<DivideByZeroException>(() => 1 / AffineForm.From(-1, 1));
        Assert.Throws<DivideByZeroException>(() => AffineArithmetic.Bound(1 / X, X.Over(-1, 1)));
        Assert.Throws<NotSupportedException>(() => AffineForm.From(-1, 1).Sqrt());
        Assert.Throws<ArgumentOutOfRangeException>(() => AffineForm.From(0, 1).Exp(0));
    }
}
