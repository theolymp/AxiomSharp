using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Tests.NumberSystems;

/// <summary>Proven equality of algebraic numbers. <c>Real.TryCompare</c> returns true only with a proof, never because of the cut-off.</summary>
public class RealAlgebraicTests
{
    private static Real Q(long n, long d = 1) => Real.Of(new Rational(n, d));
    private static Real Root(Real x, int k) => Real.Root(x, k);

    private static void Proven(Real a, Real b)
    {
        Assert.True(Real.TryCompare(a, b, 50, out int sign));
        Assert.Equal(0, sign);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void RadicalIdentities()
    {
        Assert.True((Root(2, 3) * Root(2, 3) * Root(2, 3)).IsRational);                 // folds to 2
        Proven(Root(7 + 5 * Real.Sqrt(2), 3), 1 + Real.Sqrt(2));                        // (1 + √2)³ = 7 + 5√2
        Proven(Root(2 + Real.Sqrt(5), 3) + Root(2 - Real.Sqrt(5), 3), 1);               // Cardano's form of the root 1 of x³ + 3x - 4
        Proven(Real.Sqrt(Root(5, 3) - Root(4, 3)) * 3, Root(2, 3) + Root(20, 3) - Root(25, 3));        // Ramanujan
        Proven(Root(Root(2, 3) - 1, 3), Root(Q(1, 9), 3) - Root(Q(2, 9), 3) + Root(Q(4, 9), 3));       // Ramanujan
        Proven(Root(Root(2, 3), 2), Root(2, 6));
        // five independent square roots: the reciprocal stays lazy, the product with it is 1
        var s = Real.Sqrt(2) + Real.Sqrt(3) + Real.Sqrt(5) + Real.Sqrt(7) + Real.Sqrt(11);
        Proven(s * (Q(3) / s), 3);
        Proven(1 / (Root(2, 3) - 1), 1 + Root(2, 3) + Root(4, 3));                      // x³ - 1 = (x - 1)(x² + x + 1)
        // a radicand whose square-free part is not certified: √n √n = n
        var n = new Rational(10000000019) * new Rational(10000000033);
        Proven(Real.Sqrt(Real.Of(n)) * Real.Sqrt(Real.Of(n)), Real.Of(n));
    }

    [Fact]
    public void CosinesOfRationalAngles()
    {
        Real Cos(long p, long q) => Real.Cos(Real.Pi * Q(p, q));
        Proven(Cos(1, 7) - Cos(2, 7) + Cos(3, 7), Q(1, 2));
        Proven(Cos(1, 5), (1 + Real.Sqrt(5)) / 4);
        Proven(Real.Sin(Real.Pi * Q(1, 7)).Pow(2) + Cos(1, 7).Pow(2), 1);
        Proven(Real.Tan(Real.Pi * Q(1, 8)), Real.Sqrt(2) - 1);
        Proven(Real.Sin(Real.Pi * Q(1, 18)) * Real.Sin(Real.Pi * Q(5, 18)) * Real.Sin(Real.Pi * Q(7, 18)), Q(1, 8));   // sin 10° sin 50° sin 70°
    }

    [Fact]
    public void CloseButDifferentNumbersAreSeparated()
    {
        // √(n+1) - √n - 1/(2√n) is about -1/(8 n^(3/2)): 75 digits for n = 10^50
        var n = Real.Of(Rational.Pow(10, 50));
        Assert.True(Real.Sqrt(n + 1) - Real.Sqrt(n) < 1 / (2 * Real.Sqrt(n)));
        // the cube root of 2 against a rational that agrees with it to about 2000 digits, beyond the cut-off of 1000
        var scale = Rational.Pow(10, 2000);
        var below = Rational.Floor(RationalMath.Root(new Rational(2), 3, 2010) * scale) / scale;
        Assert.True(Root(2, 3) > Real.Of(below));
        Assert.True(Root(2, 3) < Real.Of(below + scale.Reciprocal()));
    }

    [Fact]
    public void RationalValuesAreRecognised()
    {
        // ∛(7 + 5√2) denests to 1 + √2, so the difference is exact
        var x = Root(7 + 5 * Real.Sqrt(2), 3) - Real.Sqrt(2);
        Assert.True(x.IsExact);
        Assert.True(x.TryGetRational(out var q));
        Assert.Equal(Rational.One, q);
        Assert.True(x.IsInteger);
        Assert.False((Root(2, 3) + 1).TryGetRational(out _));
        Assert.False(Real.Pi.TryGetRational(out _));
        Assert.Equal(Real.Zero, Real.Sqrt(x - 1));
        Assert.Throws<DivideByZeroException>(() => (1 / (x - 1)).ToDouble());
        Assert.Contains(x, new HashSet<Real> { 1 });
    }

    [Fact]
    public void TranscendentalValuesStayUndecided()
    {
        var one = Real.Sin(1).Pow(2) + Real.Cos(1).Pow(2);
        Assert.False(Real.TryCompare(one, 1, 200, out _));
        Assert.True(one == 1);
        Assert.Equal(((Real)1).GetHashCode(), one.GetHashCode());
    }
}
