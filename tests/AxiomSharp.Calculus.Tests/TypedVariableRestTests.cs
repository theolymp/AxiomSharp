using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;
using static AxiomSharp.Calculus.IntegralApplications.AreaCalculations;
using static AxiomSharp.Calculus.IntegralApplications.ArcLengthCalculations;
using static AxiomSharp.Calculus.IntegralApplications.EconomicApplications;
using static AxiomSharp.Calculus.TransformationRules;

namespace AxiomSharp.Calculus.Tests;

public class TypedVariableRestTests
{
    private static Expression C(long n) => Expression.Constant(new Rational(n));

    [Fact]
    public void IntegralApplicationsWithVariableObjectsMatchTheNamedForm()
    {
        var t = Var.New();
        var q = Expression.Variable("q");
        Expression f = t * t, g = q * q;
        Assert.Equal(PolarArea(g, "q", 0, 2), PolarArea(f, t, 0, 2));
        Assert.Equal(PolarArcLength(g, "q", 0, 1), PolarArcLength(f, t, 0, 1));
        Assert.Equal(ConsumerSurplus(C(9) - g, "q", 5, 2), ConsumerSurplus(C(9) - f, t, 5, 2));
        Assert.Equal(ProducerSurplus(g, "q", 4, 2), ProducerSurplus(f, t, 4, 2));
        // the integral of t^2 (rate 0) over [0, 3] is 9
        Assert.Equal(PresentValue(g, "q", 0, 3), PresentValue(f, t, 0, 3));
        Assert.Equal(PresentValue(g, "q", new Rational(1, 10), 3), PresentValue(f, t, new Rational(1, 10), 3));
        Assert.Equal(CapitalFormation(g, "q", 3), CapitalFormation(f, t, 3));
    }

    [Fact]
    public void TwoVariablesOfOneNameStayApart()
    {
        var x = Expression.Variable("x");
        var other = new VariableExpression(Symbol.Create("x"));
        Assert.Equal(CapitalFormation(x, "x", 2), CapitalFormation(other, other, 2));
        // x is not the integration variable here and has no value
        Assert.ThrowsAny<Exception>(() => CapitalFormation(x, other, 2));
    }

    [Fact]
    public void SubstitutionsContainTheCallersNewVariable()
    {
        var (x, u) = (Var.New(), Var.New());
        var expr = Expression.Sqrt(C(1) - (x * x));
        var (result, substitution) = TransformationRules.TrigonometricSubstitution(expr, x, TrigSubstitutionType.SineSubstitution, u);
        Assert.Contains(u.Symbol, result.GetSymbols());
        Assert.Contains(u.Symbol, substitution.GetSymbols());
        var (hyperbolic, _) = TransformationRules.HyperbolicSubstitution(Expression.Sqrt(C(1) + (x * x)), x, u);
        Assert.Contains(u.Symbol, hyperbolic.GetSymbols());
        var (weierstrass, _) = TransformationRules.WeierstrassSubstitution(Expression.Sin(x), x, u);
        Assert.Equal([u.Symbol], weierstrass.GetSymbols());
        var (euler, _) = EulerSubstitution(1 / Expression.Sqrt((x * x) + C(1)), x, 1, u);
        Assert.Equal([u.Symbol], euler.GetSymbols());
        Assert.Throws<ArgumentException>(() => TransformationRules.WeierstrassSubstitution(Expression.Sin(x), x, x));
    }

    [Fact]
    public void SubstitutionIntegrationWithObjects()
    {
        var (x, u) = (Var.New(), Var.New());
        // the integral of cos(x^2) 2x dx is sin(x^2)
        var result = IntegrationMethods.SubstitutionIntegration(Expression.Cos(u), x * x, x, u);
        Assert.Equal([x.Symbol], result.GetSymbols());
        Assert.Equal(Expression.Sin(x * x).Tidy().ToString(), result.ToString());
    }

    [Fact]
    public void HomogeneousEquationTakesTheSubstitutionVariable()
    {
        var (x, y, v) = (Var.New(), Var.New(), Var.New());
        // y' = v + v^2 with v = y/x leads to ln x + 1/v = C
        var solution = OrdinaryDifferentialEquations.SolveHomogeneous(v + (v * v), x, y, v);
        Assert.NotNull(solution.AnalyticalSolution);
        Assert.Contains(x.Symbol, solution.AnalyticalSolution!.GetSymbols());
        Assert.Contains(v.Symbol, solution.AnalyticalSolution!.GetSymbols());
    }

    [Fact]
    public void ComplexFunctionAndPoissonIntegralWithObjects()
    {
        var (z, x, y) = (Var.New(), Var.New(), Var.New());
        var f = ComplexAnalysis.ComplexFunction.FromExpression(z * z, z, x, y);
        Assert.Contains(x.Symbol, f.RealPart.GetSymbols());
        Assert.Contains(y.Symbol, f.ImaginaryPart.GetSymbols());
        Assert.True(f.IsAnalytic(x, y));
        // (1 + i)^2 = 2i
        var value = f.Evaluate(new ComplexOf<Rational>(1, 1));
        Assert.Equal((Rational.Zero, new Rational(2)), (value.Re, value.Im));
        var phi = Var.New();
        var name = Expression.Variable("phi");
        Assert.Equal(
            ComplexAnalysis.HarmonicFunctions.PoissonIntegral(Expression.Cos(name), "phi", new Rational(1, 2), 0, 32),
            ComplexAnalysis.HarmonicFunctions.PoissonIntegral(Expression.Cos(phi), phi, new Rational(1, 2), 0, 32));
    }
}
