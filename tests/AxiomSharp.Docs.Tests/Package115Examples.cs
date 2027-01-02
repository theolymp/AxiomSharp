using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Docs.Tests;

public class Package115Examples
{
    [Fact]
    public void ShiftedSets()
    {
        #region shifted-sets
        var x = Var.New();
        var k = Var.New();
        var set = (Fn.Sin(x - k) > 0).Solve(x).Shifted!;      // (k + 2nπ, π + k + 2nπ)
        bool inside = set.At(k.Is(5)).Contains(6);
        var mixed = ((Fn.Sin(x) > 0 | x > 5) & x < 20).Solve(x);
        #endregion
        Assert.True(inside);
        Assert.True(mixed.Contains(10));
        Assert.False(mixed.Contains(new Rational(-1)));
    }

    [Fact]
    public void ExactLogarithmsAndGamma()
    {
        #region log-gamma
        var x = Var.New();
        var two = (Fn.Ln(16) / (2 * Fn.Ln(2))).Simplify();               // 2
        var roots = (Fn.Gamma(x).EqualTo(2) & x > 0).Solve(x);          // {≈ 0.4429} ∪ {3}
        #endregion
        Assert.Equal(Expression.Constant(2), two);
        Assert.True(roots.Contains(3));
    }

    [Fact]
    public void GammaBelowOneAndEqualSlopes()
    {
        #region gamma-below-one
        var x = Var.New();
        var k = Var.New();
        var pair = (Fn.Gamma(x).EqualTo(new Rational(9, 10)) & x > 0).Solve(x);   // {≈ 1.2842} ∪ {≈ 1.6492}
        var none = (Fn.Gamma(x).EqualTo(new Rational(1, 2)) & x > 0).Solve(x);    // ∅, proven
        var waves = new EquationSolver().Solve(Fn.Cos(x + k) - Fn.Cos(x - k), x); // nπ if sin(k) ≠ 0
        #endregion
        Assert.Equal(2, pair.Solution.Intervals.Length);
        Assert.True(none.Solution.IsEmpty);
        Assert.Single(waves.Solutions);
        Assert.Single(waves.Requirements);
    }

    [Fact]
    public void FactorisationOfHigherDegree()
    {
        #region factor-higher-degree
        var x = Var.New();
        var factors = PolynomialRoots.Factor(Expression.Pow(x, 30) - 1, x);       // the 8 cyclotomic factors
        #endregion
        Assert.Equal(8, factors.Factors.Count);
    }
}
