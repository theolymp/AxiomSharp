using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class PdePoissonTests
{
    private static readonly Expression x = Expression.Variable("x");
    private static readonly Expression y = Expression.Variable("y");
    private static readonly Expression r = Expression.Variable("r");
    private static readonly Expression theta = Expression.Variable("θ");

    private static Rational At(Expression e, string first, Rational a, string second, Rational b)
        => e.Evaluate(EvaluationContext.Empty.WithDigits(40).With(first, a).With(second, b));

    private static Rational Exp(Rational v) => RationalMath.Exp(v, 40);
    private static Rational Sin(Rational v) => RationalMath.Sin(v, 40);
    private static Rational Cos(Rational v) => RationalMath.Cos(v, 40);
    private static Rational Sinh(Rational v) => (Exp(v) - Exp(-v)) / 2;

    private static void Close(Rational expected, Rational actual)
        => Assert.True(Rational.Abs(expected - actual) < Rational.Pow(10, -12), $"expected {expected.ToDouble()}, got {actual.ToDouble()}");

    private static void OnSquare(Expression source, Func<Rational, Rational, Rational> expected)
    {
        var u = BoundaryValueProblems.PoissonRectangle(source, 0, 0, 0, 0, x, y, Expression.Pi, 1, 3);
        foreach (var (a, b) in new (Rational, Rational)[] { (new(1, 3), new(1, 2)), (2, new(3, 4)), (1, 1), (1, 0) })
        {
            Close(expected(a, b), At(u.PartialSum, "x", a, "y", b));
        }
    }

    [Fact]
    public void Rectangle_modes_solve_the_forced_boundary_value_problem()
    {
        // q = sin x: Y'' - Y = 1, Y(0) = Y(1) = 0: Y = -1 + cosh y + (1 - cosh 1) sinh y / sinh 1
        OnSquare(Expression.Sin(x), (a, b) => (-1 + (Exp(b) + Exp(-b)) / 2 + (1 - (Exp(1) + Exp(-1)) / 2) * Sinh(b) / Sinh(1)) * Sin(a));
        // q = y sin 2x: Y'' - 4Y = y: Y = -y/4 + sinh 2y / (4 sinh 2)
        OnSquare(y * Expression.Sin(2 * x), (a, b) => (-b / 4 + Sinh(2 * b) / (4 * Sinh(2))) * Sin(2 * a));
        // resonance q = e^y sin x: Y = y e^y / 2 + c sinh y - y-free part; Y = (y e^y - e sinh y / sinh 1) / 2
        OnSquare(Expression.Exp(y) * Expression.Sin(x), (a, b) => (b * Exp(b) - Exp(1) * Sinh(b) / Sinh(1)) / 2 * Sin(a));
        // q = cos y sin x: Y'' - Y = cos y: Y = -cos y / 2 + (cosh y)/2 + (cos 1 - cosh 1) sinh y / (2 sinh 1)
        OnSquare(Expression.Cos(y) * Expression.Sin(x), (a, b)
            => (-Cos(b) + (Exp(b) + Exp(-b)) / 2 + (Cos(1) - (Exp(1) + Exp(-1)) / 2) * Sinh(b) / Sinh(1)) / 2 * Sin(a));
    }

    [Fact]
    public void Rectangle_adds_the_boundary_data()
    {
        // q = -2 sin x with bottom sin x: modes Y'' - Y = -2, Y = 2 - 2 (sinh y + sinh(1 - y)) / sinh 1, plus sinh(1 - y)/sinh 1
        var u = BoundaryValueProblems.PoissonRectangle(-2 * Expression.Sin(x), Expression.Sin(x), 0, 0, 0, x, y, Expression.Pi, 1, 3);
        Rational a = 1, b = new(1, 3);
        var expected = (2 - 2 * (Sinh(b) + Sinh(1 - b)) / Sinh(1) + Sinh(1 - b) / Sinh(1)) * Sin(a);
        Close(expected, At(u.PartialSum, "x", a, "y", b));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Disk_with_polynomial_source(int radius)
    {
        // Δu = 4, u(R) = 0: u = r² - R². Δu = r cos θ: r³ cos θ / 8 - R² r cos θ / 8 (from r^3/(9 - 1))
        var constant = BoundaryValueProblems.PoissonDisk(4, 0, theta, r, radius, 3);
        var first = BoundaryValueProblems.PoissonDisk(r * Expression.Cos(theta), 0, theta, r, radius, 3);
        // Δu = 1 · cos 2θ: the logarithmic case p + 2 = m, u = r² ln(r/R) cos 2θ / 4
        var log = BoundaryValueProblems.PoissonDisk(Expression.Cos(2 * theta), 0, theta, r, radius, 3);
        Rational a = new(1, 2), t = new(7, 10);
        Close(a * a - radius * radius, At(constant.PartialSum, "r", a, "θ", t));
        Close((a * a * a - radius * radius * a) * Cos(t) / 8, At(first.PartialSum, "r", a, "θ", t));
        Close(a * a * RationalMath.Ln(a / radius, 40) * Cos(2 * t) / 4, At(log.PartialSum, "r", a, "θ", t));
    }

    [Fact]
    public void Disk_adds_the_boundary_data_and_refuses_other_sources()
    {
        // Δu = 4, u(1, θ) = sin θ: u = r² - 1 + r sin θ
        var u = BoundaryValueProblems.PoissonDisk(4, Expression.Sin(theta), theta, r, 1, 3);
        Close(new Rational(1, 4) - 1 + Sin(1) / 2, At(u.PartialSum, "r", new Rational(1, 2), "θ", 1));
        Assert.Throws<NotSupportedException>(() => BoundaryValueProblems.PoissonDisk(Expression.Exp(r), 0, theta, r, 1));
        Assert.Throws<NotSupportedException>(() => BoundaryValueProblems.PoissonDisk(Expression.Cos(theta / 2), 0, theta, r, 1));
    }
}
