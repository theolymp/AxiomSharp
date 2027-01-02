using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Tests;

/// <summary>
/// Gaps of the solvers. Gamma has its only positive minimum 0.885603194... at 1.4616321..., is at least 1 outside (1, 2) and
/// has no zero; the roots are checked against Stirling's series. The waves follow from the sum-to-product identities:
/// sin(x + k) - cos(x - k) = -2 sin(x - pi/4) sin(pi/4 - k), cos(x + k) - cos(x - k) = -2 sin x sin k.
/// </summary>
public class Package117Tests
{
    // ln Gamma(u) by Stirling's series at u + 10 and Gamma(u + 1) = u Gamma(u)
    private static double Gamma(double u)
    {
        double product = 1;
        for (int i = 0; i < 10; i++)
        {
            product *= u + i;
        }

        double z = u + 10;
        return Math.Exp((z - 0.5) * Math.Log(z) - z + 0.5 * Math.Log(2 * Math.PI)
            + 1 / (12 * z) - 1 / (360 * z * z * z) + 1 / (1260 * Math.Pow(z, 5))) / product;
    }

    [Theory]
    [InlineData(8857, 10000)]      // just above the minimum
    [InlineData(9, 10)]
    [InlineData(999999, 1000000)]  // just below 1
    public void GammaBelowOne_HasTwoRootsBetweenOneAndTwo(int numerator, int denominator)
    {
        var x = Var.New();
        var c = new Rational(numerator, denominator);

        var set = (Fn.Gamma(x).EqualTo(c) & (x > 0)).Solve(x).Solution;

        Assert.Equal(2, set.Intervals.Length);
        double low = set.Intervals[0].Lower!.Evaluate(20).ToDouble();
        double high = set.Intervals[1].Lower!.Evaluate(20).ToDouble();
        Assert.InRange(low, 1, 1.4616321);
        Assert.InRange(high, 1.4616321, 2);
        Assert.Equal((double)numerator / denominator, Gamma(low), 9);
        Assert.Equal((double)numerator / denominator, Gamma(high), 9);
    }

    [Theory]
    [InlineData(8855, 10000)]      // just below the minimum
    [InlineData(1, 2)]
    [InlineData(0, 1)]
    [InlineData(-3, 1)]
    public void GammaBelowItsMinimum_HasNoPositiveSolution(int numerator, int denominator)
    {
        var x = Var.New();

        var result = (Fn.Gamma(x).EqualTo(new Rational(numerator, denominator)) & (x > 0)).Solve(x);

        Assert.True(result.Solution.IsEmpty);
        Assert.True(result.IsExact);
    }

    [Fact]
    public void GammaIsNeverZero_AndOtherValuesStayOpenOnTheWholeLine()
    {
        var x = Var.New();

        var zero = new EquationSolver().Solve(Fn.Gamma(x), x);
        var half = new EquationSolver().Solve(Fn.Gamma(x) - new Rational(1, 2), x);

        Assert.True(zero.HasNoSolution);
        Assert.False(half.HasNoSolution);   // solutions on the negative axis
    }

    [Fact]
    public void TwoWavesWithTheSameSlope_ExcludeTheDegenerateShift()
    {
        var x = Var.New();
        var k = Var.New();

        var difference = new EquationSolver().Solve(Fn.Cos(x + k) - Fn.Cos(x - k), x);
        var mixed = new EquationSolver().Solve(Fn.Sin(x + k) - Fn.Cos(x - k), x);

        Assert.Equal("n * pi", Assert.Single(difference.Solutions).ToString().Replace("k", "n"));
        Assert.Contains("sin(k) ≠ 0", Assert.Single(difference.Requirements).ToString());
        Assert.Equal(Math.PI / 4, Assert.Single(mixed.Solutions).Evaluate(mixed.Parameters[0].Is(0)).ToDouble(), 12);
        Assert.Single(mixed.Requirements);
    }

    [Fact]
    public void LettersThatNoSingleSetCanHold_AreSolvedByCasesOrRefused()
    {
        var x = Var.New();
        var k = Var.New();
        var m = Var.New();

        var n = Var.New();

        // a half line, two shifts and a letter as factor are described by cases; three shifts and a factor next to a shift are not
        Assert.NotNull((Fn.Sin(x - k) > 0 & x > 0).Solve(x).Parametric);
        Assert.NotNull((Fn.Sin(x - k) > 0 & Fn.Sin(x - m) > 0).Solve(x).Parametric);
        Assert.NotNull((Fn.Sin(k * x) > 0).Solve(x).Parametric);
        var threeShifts = Assert.Throws<NotSupportedException>(() => (Fn.Sin(x - k) > 0 & Fn.Sin(x - m) > 0 & Fn.Sin(x - n) > 0).Solve(x));
        var factorAndShift = Assert.Throws<NotSupportedException>(() => (Fn.Sin(k * x) > 0 & Fn.Sin(x - m) > 0).Solve(x));
        Assert.NotNull((Fn.Sin((k * x) - m) > 0).Solve(x).Parametric);

        Assert.Contains("shift a periodic part", threeShifts.Message);
        Assert.Contains("k multiplies x inside", factorAndShift.Message);
    }

    [Fact]
    public void MixturesWithTheSameHalfLine_AreIntersected()
    {
        var x = Var.New();

        // (P or x > 10) and (Q or x > 20): x > 20, cos x > 0 on (10, 20], sin x > 0 and cos x > 0 up to 10
        var mixture = (((Fn.Sin(x) > 0) | (x > 10)) & ((Fn.Cos(x) > 0) | (x > 20))).Solve(x).Mixture!;

        Assert.True(mixture.Contains(new Rational(1)));        // first quadrant
        Assert.False(mixture.Contains(new Rational(2)));       // cos 2 < 0
        Assert.False(mixture.Contains(new Rational(11, 1) - 1 / new Rational(2)));  // 10.5: cos < 0
        Assert.True(mixture.Contains(new Rational(12)));       // cos 12 > 0
        Assert.False(mixture.Contains(new Rational(15)));      // cos 15 < 0
        Assert.True(mixture.Contains(new Rational(25)));
    }

    [Fact]
    public void FamiliesWithALetterSlope_AreWrittenWithoutDoubledSigns()
    {
        var x = Var.New();
        var k = Var.New();
        var m = Var.New();

        var sine = new EquationSolver().Solve(Fn.Sin(k * x + m), x);

        Assert.DoesNotContain("-(", string.Join(" ", sine.Solutions.Select(s => s.ToString())));
        foreach (var family in sine.Solutions)
        {
            double root = family.Evaluate(k.Is(3), m.Is(2), sine.Parameters[0].Is(1)).ToDouble();
            Assert.Equal(0, Math.Sin(3 * root + 2), 12);
        }
    }
}
