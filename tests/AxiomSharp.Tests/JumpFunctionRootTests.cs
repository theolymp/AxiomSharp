using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;

namespace AxiomSharp.Tests;

/// <summary>Step functions and erf in the certified search: a jump is never taken for a root, and a jump inside a box never
/// hides one.</summary>
public class JumpFunctionRootTests
{
    [Fact]
    public void RootsBesideJumpsAreProved()
    {
        var x = Var.New();
        // floor x = 2 on [2, 3), so 4x - 4 floor x = 1 has one root per unit interval: x = 1/4 + n
        var found = CertifiedRoots.Find(Fn.Fraction(x) - Expression.Constant(new Rational(1, 4)), x, Rational.Zero, 3);
        Assert.Equal(3, found.Roots.Length);
        Assert.Equal([0.25, 1.25, 2.25], found.Roots.Select(r => Math.Round(r.Value.ToDouble(), 9)));
        // x + floor x = 7/2 would need x = 7/2 - floor x; floor x = 1 gives 5/2 and floor x = 2 gives 3/2, neither fits
        Assert.Empty(CertifiedRoots.Find(x + Fn.Floor(x) - Expression.Constant(new Rational(7, 2)), x, Rational.Zero, 4).Roots);
    }

    [Fact]
    public void AJumpAcrossZeroStaysOpen()
    {
        var x = Var.New();
        foreach (var f in new[] { Fn.Sign(x), Fn.Heaviside(x), Fn.Floor(x), new FunctionExpression(KnownFunctions.Ceiling, x), Fn.Round(x) })
        {
            var found = CertifiedRoots.Find(f - Expression.Constant(new Rational(1, 3)), x, -2, 2);
            Assert.Empty(found.Roots);
            Assert.False(found.IsComplete);
        }
    }

    [Fact]
    public void ZeroOnAWholePieceIsNotAListOfPoints()
    {
        var x = Var.New();
        var found = CertifiedRoots.Find(Fn.Floor(x) - Expression.Constant(2), x, Rational.Zero, 5);
        Assert.False(found.IsComplete);
        Assert.Empty(found.Roots);
    }

    [Fact]
    public void FunctionsWithoutSignChangeAreDecided()
    {
        var x = Var.New();
        // each sum is positive on [-2, 2] and a little beyond, where the outward-rounded search also looks
        foreach (var f in new[] { Fn.Sign(x) + 2, Fn.Heaviside(x) + 1, Fn.Floor(x) + 4, new FunctionExpression(KnownFunctions.Ceiling, x) + 3, Fn.Round(x) + 3, Fn.Fraction(x) + 1, Fn.Abs(x) + 1 })
        {
            var found = CertifiedRoots.Find(f, x, -2, 2);
            Assert.Empty(found.Roots);
            Assert.True(found.IsComplete, f.ToString());
        }
    }

    [Fact]
    public void ErfIsSolvedByItsMonotony()
    {
        var x = Var.New();
        var found = CertifiedRoots.Find(Fn.Erf(x) - Expression.Constant(new Rational(1, 2)), x);
        Assert.True(found.IsComplete);
        // erf^-1(1/2) = 0.476936276204469873...
        Assert.Equal(0.4769362762044699, Assert.Single(found.Roots).Value.ToDouble(), 12);
        var set = InequalitySolver.Solve(Fn.Erf(x), InequalityKind.Less, Expression.Constant(Rational.Zero), x);
        Assert.Equal("(-∞, 0)", set.Solution.ToString());
        // erf never leaves (-1, 1)
        Assert.Empty(CertifiedRoots.Find(Fn.Erf(x) - Expression.Constant(2), x).Roots);
    }

    [Theory]
    // reference values of erf to 20 places
    [InlineData(1, 10, "0.11246291601828489220")]
    [InlineData(1, 1, "0.84270079294971486934")]
    [InlineData(3, 1, "0.99997790950300141456")]
    [InlineData(-2, 1, "-0.99532226501895273416")]
    public void TheEnclosureOfErfIsNarrowAndCorrect(int numerator, int denominator, string value)
    {
        var x = Var.New();
        var found = IntervalJet.Of(Fn.Erf(x), x.Name, Bounds.Around(new Rational(numerator, denominator)), 0)!;
        var expected = new Rational(System.Numerics.BigInteger.Parse(value.Replace(".", ""), System.Globalization.CultureInfo.InvariantCulture), System.Numerics.BigInteger.Pow(10, 20));
        Assert.True(Bounds.Exact(found[0].Lo)!.Value <= expected && expected <= Bounds.Exact(found[0].Hi)!.Value);
        Assert.True(found[0].Width < 1e-13);
    }
}
