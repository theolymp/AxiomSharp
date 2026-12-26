#nullable enable

using System.Numerics;
using AxiomSharp.Core.Solving;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Tests.Core.NumberSystems;

/// <summary>
/// Tests of <see cref="Real"/>. Reference values (decimal expansions of sqrt 2, pi, e, ln 2, sin 1, cbrt 2, the golden
/// ratio) are from published tables and by algebraic identities, not from the implementation.
/// </summary>
public class RealTests
{
    private static Real R(int n, int d = 1) => new Rational(n, d);
    private static Real S(int n) => Real.Sqrt(n);

    #region Exact algebra

    [Fact]
    public void SqrtTimesSqrt_IsExactlyTwo()
    {
        var p = S(2) * S(2);
        Assert.True(p.IsRational);
        Assert.True(p == 2);
        Assert.True(p.TryGetRational(out var q) && q == new Rational(2));
    }

    [Fact]
    public void Sqrt8_Is2Sqrt2_Exactly()
    {
        Assert.True(S(8) == 2 * S(2));
        Assert.True(S(8).IsExact);
        Assert.Equal((2 * S(2)).GetHashCode(), S(8).GetHashCode());
    }

    [Fact]
    public void SqrtOfRational_RationalisesDenominator()
    {
        Assert.True(Real.Sqrt(R(1, 2)) == S(2) / 2);   // 1/sqrt2 = sqrt2/2
        Assert.True(Real.Sqrt(R(9, 4)) == R(3, 2));
        Assert.True(Real.Sqrt(R(12, 25)) == 2 * S(3) / 5);
        Assert.True(Real.Sqrt(0) == 0);
    }

    [Fact]
    public void ConjugateProduct_IsRational()
    {
        // (1 + sqrt2)(1 - sqrt2) = 1 - 2 = -1
        Assert.True((1 + S(2)) * (1 - S(2)) == -1);
        // (sqrt3 + sqrt2)(sqrt3 - sqrt2) = 1
        Assert.True((S(3) + S(2)) * (S(3) - S(2)) == 1);
        // (sqrt2 + sqrt3)^2 = 5 + 2 sqrt6
        Assert.True((S(2) + S(3)) * (S(2) + S(3)) == 5 + 2 * S(6));
    }

    [Fact]
    public void Reciprocal_OfSurdSum_IsExact()
    {
        Assert.True(1 / (1 + S(2)) == S(2) - 1);
        Assert.True(1 / (S(2) + S(3)) == S(3) - S(2));
        Assert.True((1 / (1 + S(2))).IsExact);
        // three independent roots: (1 + sqrt2 + sqrt3) * (1 / (1 + sqrt2 + sqrt3)) = 1, still exact
        var x = 1 + S(2) + S(3);
        var inv = 1 / x;
        Assert.True(inv.IsExact);
        Assert.True(x * inv == 1);
        Assert.True((S(6) + S(10) + S(15)) * (1 / (S(6) + S(10) + S(15))) == 1);
    }

    [Fact]
    public void Division_ByExactZero_Throws()
    {
        Assert.Throws<DivideByZeroException>(() => Real.One / Real.Zero);
        Assert.Throws<DivideByZeroException>(() => S(2) / (S(2) - S(2)));
    }

    [Fact]
    public void SqrtOfNegative_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Real.Sqrt(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Real.Sqrt(1 - S(2)));
        Assert.Throws<ArgumentOutOfRangeException>(() => Real.Ln(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Real.Root(-16, 4));
    }

    [Fact]
    public void Sqrt_Denests()
    {
        Assert.True(Real.Sqrt(3 + 2 * S(2)) == 1 + S(2));      // (1 + sqrt2)^2
        Assert.True(Real.Sqrt(3 - 2 * S(2)) == S(2) - 1);
        Assert.True(Real.Sqrt(5 + 2 * S(6)) == S(2) + S(3));
        Assert.True(Real.Sqrt(3 + 2 * S(2)).IsExact);
    }

    [Fact]
    public void Roots_OfPerfectPowers_AreExact()
    {
        Assert.True(Real.Root(8, 3) == 2);
        Assert.True(Real.Root(-27, 3) == -3);
        Assert.True(Real.Root(R(16, 81), 4) == R(2, 3));
        Assert.True(Real.Cbrt(2).IsExact == false);
    }

    [Fact]
    public void Roots_of_higher_index_have_a_normal_form()
    {
        // ∛16 = 2∛2, ∜4 = √2, ∛(1/4) = ∛2/2 (∛(1·4²)/4 = ∛16/4), ⁶√8 = √2
        Assert.Equal((2 * Real.Cbrt(2)).ToString(), Real.Cbrt(16).ToString());
        Assert.Equal(Real.Sqrt(2).ToString(), Real.Root(4, 4).ToString());
        Assert.Equal((Real.Cbrt(2) / 2).ToString(), Real.Cbrt(R(1, 4)).ToString());
        Assert.Equal(Real.Sqrt(2).ToString(), Real.Root(8, 6).ToString());
        Assert.True(Real.Cbrt(2) * Real.Cbrt(4) == 2);
        // denesting: (1 + √2)³ = 7 + 5√2, (2 - √3)³ = 26 - 15√3, (1 + √2)⁴ = 17 + 12√2, (√5 - 1)/2 = ∛(√5 - 2)
        Assert.Equal("1 + sqrt(2)", Real.Cbrt(7 + 5 * Real.Sqrt(2)).ToString());
        Assert.Equal("2 - sqrt(3)", Real.Cbrt(26 - 15 * Real.Sqrt(3)).ToString());
        Assert.Equal("1 + sqrt(2)", Real.Root(17 + 12 * Real.Sqrt(2), 4).ToString());
        Assert.True(Real.Cbrt(Real.Sqrt(5) - 2) == (Real.Sqrt(5) - 1) / 2);
        Assert.Equal("-1 + sqrt(2)", Real.Cbrt(5 * Real.Sqrt(2) - 7).ToString());
        // several square roots: (√2 + √3 + √5)² = 10 + 2√6 + 2√10 + 2√15, (√2 + √3)³ = 11√2 + 9√3, (1 + √2 + √3)² = 6 + 2√2 + 2√3 + 2√6
        var s2 = Real.Sqrt(2); var s3 = Real.Sqrt(3); var s5 = Real.Sqrt(5);
        Assert.True(Real.Sqrt(10 + 2 * Real.Sqrt(6) + 2 * Real.Sqrt(10) + 2 * Real.Sqrt(15)) == s2 + s3 + s5);
        Assert.Equal((s2 + s3 + s5).ToString(), Real.Sqrt(10 + 2 * Real.Sqrt(6) + 2 * Real.Sqrt(10) + 2 * Real.Sqrt(15)).ToString());
        Assert.Equal((s2 + s3).ToString(), Real.Cbrt(11 * s2 + 9 * s3).ToString());
        Assert.Equal((1 + s2 + s3).ToString(), Real.Sqrt(6 + 2 * s2 + 2 * s3 + 2 * Real.Sqrt(6)).ToString());
        Assert.Equal((s3 - s2).ToString(), Real.Root(Real.Pow(s3 - s2, 4), 4).ToString());
        // four and five primes, one prime at a time: the squares are multiplied out exactly, their roots must give the sums back;
        // (√2 + √3 + √5 + √7)² = 17 + 2(√6 + √10 + √14 + √15 + √21 + √35), the second sum has a negative and a rational term
        var s7 = Real.Sqrt(7); var s11 = Real.Sqrt(11);
        foreach (var sum in new[] { s2 + s3 + s5 + s7, 1 + s2 - s3 + s5 + s7, s2 + s3 + s5 + s7 + s11, 2 * s3 + s5 * s7 - s11 + 3 })
        {
            var square = sum * sum;
            Assert.DoesNotContain("sqrt(" + square, Real.Sqrt(square).ToString());
            Assert.Equal(sum.ToString(), Real.Sqrt(square).ToString());
        }
        // higher roots over four and five primes by the conjugates: ∛ of the cube, the fourth root of the fourth power
        Assert.Equal((s2 + s3 + s5 + s7).ToString(), Real.Cbrt(Real.Pow(s2 + s3 + s5 + s7, 3)).ToString());
        Assert.Equal((s2 - s3 + s5 + s7 + s11).ToString(), Real.Cbrt(Real.Pow(s2 - s3 + s5 + s7 + s11, 3)).ToString());
        Assert.Equal((s2 + s3 + s5 + s7).ToString(), Real.Root(Real.Pow(s2 + s3 + s5 + s7, 4), 4).ToString());
        // one level deeper: (1 + √(1 + √2))² = 2 + √2 + 2√(1 + √2) and (√(1 + √2) - √2)² = 3 + √2 - 2√(2 + 2√2)
        var nested = Real.Sqrt(1 + s2);
        Assert.Equal("sqrt(1 + sqrt(2)) + 1", Real.Sqrt(2 + s2 + 2 * nested).ToString());
        Assert.True(Real.Sqrt(2 + s2 + 2 * nested) == 1 + nested);
        var inner = Real.Sqrt(2 + 2 * s2);
        Assert.True(Real.Sqrt(3 + s2 - 2 * inner) == Real.Abs(nested - s2));
        Assert.DoesNotContain("sqrt(3", Real.Sqrt(3 + s2 - 2 * inner).ToString());
        // two levels deeper: with n = √(1 + √2), (1 + √(1 + n))² = 2 + n + 2√(1 + n), where α² - β²γ = (2 + n)² - 4(1 + n) = n² is a square in Q(√2)(n)
        var deep = Real.Sqrt(1 + nested);
        Assert.Equal("sqrt(1 + sqrt(1 + sqrt(2))) + 1", Real.Sqrt(2 + nested + 2 * deep).ToString());
        Assert.True(Real.Sqrt(2 + nested + 2 * deep) == 1 + deep);
        // several inner roots: a = √(1 + √2) and b = √(1 + √3) span Q(√2, √3)(a, b), and (a + b)² = 2 + √2 + √3 + 2ab
        var other = Real.Sqrt(1 + s3);
        Assert.Equal("sqrt(1 + sqrt(2)) + sqrt(1 + sqrt(3))", Real.Sqrt(2 + s2 + s3 + 2 * nested * other).ToString());
        Assert.True(Real.Sqrt((nested - other) * (nested - other)) == other - nested);
        // roots of roots of different depth: c = √(2 + a), (1 + b + c)² lies in Q(√2, √3)(a, b, c)
        var c = Real.Sqrt(2 + nested);
        Assert.True(Real.Sqrt((1 + other + c) * (1 + other + c)) == 1 + other + c);
        Assert.DoesNotContain("sqrt((", Real.Sqrt((1 + other + c) * (1 + other + c)).ToString());
        // no square in the field: √(1 + a + b) stays a root
        Assert.StartsWith("sqrt(1 + sqrt(1 + sqrt(2)) + sqrt(1 + sqrt(3)))", Real.Sqrt(1 + nested + other).ToString());
        // a square kept as a product: √(a²) = |a|
        Assert.Equal((nested + s3).ToString(), Real.Sqrt(Real.Pow(nested + s3, 2)).ToString());
        // √(1 + √2) ≈ 1.554 < √3 ≈ 1.732, so the root of the square is √3 - √(1 + √2)
        Assert.True(Real.Sqrt(Real.Pow(nested - s3, 2)) == s3 - nested);
        // no denesting: ∛(1 + √2) stays a root
        Assert.Contains("root", Real.Cbrt(1 + Real.Sqrt(2)).ToString());
    }

    [Fact]
    public void Pow_IntegerAndRationalExponents_AreExact()
    {
        Assert.True(Real.Pow(8, R(2, 3)) == 4);
        Assert.True(Real.Pow(2, -3) == R(1, 8));
        Assert.True(Real.Pow(S(2), 4) == 4);
        Assert.True(Real.Pow(1 + S(2), 2) == 3 + 2 * S(2));
        Assert.True(Real.Pow(0, 0) == 1);
        Assert.True(Real.Pow(4, R(1, 2)) == 2);
        Assert.True(Real.Pow(3, R(1, 2)) == S(3));
        Assert.Throws<DivideByZeroException>(() => Real.Pow(0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => Real.Pow(-2, Real.Pi));
    }

    [Fact]
    public void SpecialValues_AreExact()
    {
        Assert.True(Real.Exp(0) == 1);
        Assert.True(Real.Exp(1) == Real.E);
        Assert.True(Real.Exp(Real.Ln(5)) == 5);
        Assert.True(Real.Ln(Real.Exp(R(7, 3))) == R(7, 3));
        Assert.True(Real.Ln(1) == 0);
        Assert.True(Real.Ln(Real.E) == 1);
        Assert.True(Real.Pi - Real.Pi == 0);
        Assert.True((Real.Pi - Real.Pi).IsRational);
        Assert.True(Real.Pi / Real.Pi == 1);
        Assert.True(2 * Real.Pi / 2 == Real.Pi);
        Assert.True(Real.Log(8, 2) == 3);
        Assert.True(Real.Log2(R(1, 4)) == -2);
        Assert.True(Real.Log10(1000) == 3);
    }

    [Fact]
    public void Trigonometry_AtExactAngles()
    {
        Assert.True(Real.Sin(Real.Pi / 6) == R(1, 2));
        Assert.True(Real.Sin(Real.Pi / 4) == S(2) / 2);
        Assert.True(Real.Sin(Real.Pi / 3) == S(3) / 2);
        Assert.True(Real.Sin(Real.Pi / 2) == 1);
        Assert.True(Real.Sin(Real.Pi) == 0);
        Assert.True(Real.Sin(7 * Real.Pi / 6) == R(-1, 2));
        Assert.True(Real.Sin(-Real.Pi / 6) == R(-1, 2));
        Assert.True(Real.Cos(Real.Pi) == -1);
        Assert.True(Real.Cos(Real.Pi / 3) == R(1, 2));
        Assert.True(Real.Cos(Real.Pi / 4) == S(2) / 2);
        Assert.True(Real.Cos(Real.Pi / 6) == S(3) / 2);
        Assert.True(Real.Cos(0) == 1);
        Assert.True(Real.Tan(Real.Pi / 4) == 1);
        Assert.True(Real.Tan(Real.Pi / 3) == S(3));
        Assert.True(Real.Sin(Real.Pi / 4).IsExact);
        Assert.Throws<DivideByZeroException>(() => Real.Tan(Real.Pi / 2));
    }

    [Fact]
    public void InverseTrigonometry_AtExactValues()
    {
        Assert.True(Real.Atan(1) == Real.Pi / 4);
        Assert.True(Real.Atan(-1) == -Real.Pi / 4);
        Assert.True(Real.Atan(S(3)) == Real.Pi / 3);
        Assert.True(Real.Atan(S(3) / 3) == Real.Pi / 6);
        Assert.True(Real.Asin(R(1, 2)) == Real.Pi / 6);
        Assert.True(Real.Asin(1) == Real.Pi / 2);
        Assert.True(Real.Acos(0) == Real.Pi / 2);
        Assert.True(Real.Acos(R(1, 2)) == Real.Pi / 3);
        Assert.Throws<ArgumentOutOfRangeException>(() => Real.Asin(2));
    }

    #endregion

    #region Approximation

    [Fact]
    public void Constants_MatchPublishedDigits()
    {
        Assert.Equal("3.14159265358979323846264338327950288419716939937511", Real.Pi.ToString(50));
        Assert.Equal("2.7182818284590452353602874713526624977572", Real.E.ToString(40));
        Assert.Equal("1.414213562373095048801688724210", S(2).ToString(30));
        Assert.Equal("1.732050807568877293527446341506", S(3).ToString(30));
        Assert.Equal("1.618033988749894848204586834366", ((1 + S(5)) / 2).ToString(30));
        Assert.Equal("0.693147180559945309417232121458", Real.Ln(2).ToString(30));
        Assert.Equal("0.841470984807896506652502321630", Real.Sin(1).ToString(30));
        Assert.Equal("1.259921049894873164767210607278", Real.Cbrt(2).ToString(30));
    }

    [Fact]
    public void ToString_RoundsExactRationalsExactly()
    {
        Assert.Equal("0.33333", R(1, 3).ToString(5));
        Assert.Equal("-0.667", R(-2, 3).ToString(3));
        Assert.Equal("3", R(5, 2).ToString(0));
        Assert.Equal("-3", R(-5, 2).ToString(0));
        Assert.Equal("0.05", R(1, 20).ToString(2));
        Assert.Equal("1.5000", R(3, 2).ToString("F4", null));
    }

    [Fact]
    public void CompositeExpressions_AreAccurateToTheRequestedDigits()
    {
        // pi*e = 8.5397342226735670654635508695465744950348885357651...
        Assert.Equal("8.5397342226735670654635508695", (Real.Pi * Real.E).ToString(28));
        // pi + e = 5.8598744820488384738229308546321653819544...
        Assert.Equal("5.859874482048838473822930854632", (Real.Pi + Real.E).ToString(30));
        // e^pi = 23.140692632779269005729086367948547380266...
        Assert.Equal("23.140692632779269005729086367949", Real.Exp(Real.Pi).ToString(30));
        // 1/pi = 0.31830988618379067153776752674502872406891929148...
        Assert.Equal("0.318309886183790671537767526745", (1 / Real.Pi).ToString(30));
        // sqrt(1 + sqrt2) = 1.5537739740300373073...
        Assert.Equal("1.5537739740300373073", Real.Sqrt(1 + S(2)).ToString(19));
    }

    [Fact]
    public void ToDouble_IsCorrectlyRounded()
    {
        Assert.Equal(Math.PI, (double)Real.Pi);
        Assert.Equal(Math.E, (double)Real.E);
        Assert.Equal(Math.Sqrt(2), (double)S(2));
        Assert.Equal(0.5, (double)R(1, 2));
        Assert.Equal(Math.Exp(1.5), (double)Real.Exp(R(3, 2)), 14);
    }


    [Fact]
    public void ToString_Symbolic()
    {
        Assert.Equal("1 + 3*sqrt(2)", (3 * S(2) + 1).ToString());
        Assert.Equal("-sqrt(2) + sqrt(3)", (S(3) - S(2)).ToString());
        Assert.Equal("2*pi/3", (2 * Real.Pi / 3).ToString());
        Assert.Equal("exp(sqrt(2))", Real.Exp(S(2)).ToString());
        Assert.Equal("-2/3", R(-2, 3).ToString());
    }

    [Fact]
    public void RandomExpressions_AgreeWithDouble()
    {
        var rnd = new Random(20261124);
        Real Leaf()
        {
            switch (rnd.Next(7))
            {
                case 0: return rnd.Next(-9, 10);
                case 1: return S(rnd.Next(2, 30));
                case 2: return Real.Pi;
                case 3: return Real.E;
                case 4: return R(rnd.Next(1, 9), rnd.Next(1, 9));
                case 5: return Real.Sin(rnd.Next(1, 9));
                default: return Real.Cbrt(rnd.Next(2, 30));
            }
        }
        double D(Real r) => (double)r;
        for (int i = 0; i < 300; i++)
        {
            var a = Leaf(); var b = Leaf(); var c = Leaf();
            double da = D(a), db = D(b), dc = D(c);
            var x = (a + b) * c - a / (b * b + 1) + Real.Exp(a / 10) - Real.Sqrt(b * b + c * c);
            double dx = (da + db) * dc - da / (db * db + 1) + Math.Exp(da / 10) - Math.Sqrt(db * db + dc * dc);
            Assert.Equal(dx, (double)x, Math.Max(1e-9, Math.Abs(dx) * 1e-12));
            var y = Real.Atan(a) * b + Real.Cos(c) + Real.Pow(Real.Abs(a) + 1, b);
            double dy = Math.Atan(da) * db + Math.Cos(dc) + Math.Pow(Math.Abs(da) + 1, db);
            Assert.Equal(dy, (double)y, Math.Max(1e-9, Math.Abs(dy) * 1e-11));
        }
    }

    #endregion

    #region Comparison

    [Fact]
    public void Comparison_OfIrrationals()
    {
        Assert.True(Real.Pi > R(314159, 100000));
        Assert.True(Real.Pi < R(31416, 10000));
        Assert.True(Real.E < Real.Pi);
        Assert.True(S(2) < S(3));
        Assert.True(Real.Pi > S(2) + S(3) - 1);      // 3.14159 vs 2.146
        Assert.True(S(2) + S(3) > R(3146, 1000));    // 3.14626...
        Assert.True(S(2) + S(3) < R(3147, 1000));
        Assert.True(Real.Exp(1) == Real.E);
        Assert.Equal(-1, Real.Sqrt(2).CompareTo(Real.Sqrt(3)));
        Assert.True(Real.Max(S(2), Real.E) == Real.E);
    }

    [Fact]
    public void Comparison_OfExactSurds_IsDecidedExactly()
    {
        // sqrt2 + sqrt3 = sqrt(5 + 2 sqrt6) exactly (denesting)
        Assert.True(S(2) + S(3) == Real.Sqrt(5 + 2 * S(6)));
        // a pair of surds that agree to 13 digits: 1.4142135623731 vs sqrt2 -> decided after a few doublings
        var near = new Rational(14142135623731, 10000000000000);
        Assert.True(S(2) < near);
        // |sqrt(10^40 + 1) - 10^20| ~ 5e-21, still decided exactly
        Assert.True(Real.Sqrt(BigInteger.Pow(10, 40) + 1) > Real.Of(new Rational(BigInteger.Pow(10, 20))));
    }

    [Fact]
    public void Sign_OfLazyValues()
    {
        Assert.Equal(1, Real.Pi.Sign);
        Assert.Equal(-1, (Real.E - Real.Pi).Sign);
        Assert.Equal(-1, Real.Cos(Real.Pi * 2 / 3 + Real.Pi / 10).Sign);   // cos 138 degrees < 0
        Assert.Equal(0, (Real.Pi - Real.Pi).Sign);
    }

    #endregion

    #region Limitations (pinning tests)

    [Fact]
    public void Limit_UndetectedEqualValues_AreTreatedAsEqualAtTheCutoff()
    {
        // sin^2 1 + cos^2 1 = 1 is true but not detected structurally: the comparison cannot prove it and says "equal".
        var one = Real.Sin(1) * Real.Sin(1) + Real.Cos(1) * Real.Cos(1);
        Assert.False(one.IsExact);
        Assert.True(one == 1);
        // TryCompare tells "undecided" at any finite precision; a difference of 1e-30 is detected at 40 digits
        Assert.False(Real.TryCompare(one, 1, 100, out var s0));
        Assert.Equal(0, s0);
        Assert.True(Real.TryCompare(one + new Rational(1, BigInteger.Pow(10, 30)), 1, 40, out var s1));
        Assert.Equal(1, s1);
    }

    [Fact]
    public void Limit_DistinctValuesCloserThanTheCutoff_CompareEqual()
    {
        var tiny = new Rational(BigInteger.One, BigInteger.Pow(10, 2000));
        var x = Real.Pi + tiny;
        Assert.True(x == Real.Pi);                                  // closer than 10^-1000: treated as equal
        Assert.True(Real.TryCompare(Real.Pi, x, 3000, out var sign)); // decided with more digits
        Assert.Equal(-1, sign);
    }

    [Fact]
    public void Limit_ComparisonDigits_CanBeChanged()
    {
        var old = Real.ComparisonDigits;
        try
        {
            Real.ComparisonDigits = 20;
            var x = Real.Pi + new Rational(BigInteger.One, BigInteger.Pow(10, 40));
            Assert.True(x == Real.Pi);
            Real.ComparisonDigits = 100;
            Assert.True(x > Real.Pi);
        }
        finally { Real.ComparisonDigits = old; }
        Assert.Throws<ArgumentOutOfRangeException>(() => Real.ComparisonDigits = 5);
    }

    [Fact]
    public void Limit_UncertifiedSquareFreePart_StaysLazy()
    {
        // 10^10+19 and 10^10+33 are primes above the trial-division limit and the product exceeds 10^15:
        // square-freeness cannot be certified cheaply, so the root stays a lazy node (still correct, no exact form).
        var n = BigInteger.Parse("10000000019") * BigInteger.Parse("10000000033");
        var s = Real.Sqrt(Real.Of(new Rational(n)));
        Assert.False(s.IsExact);
        Assert.True(s * s == Real.Of(new Rational(n)));            // same node: exact cancellation
        Assert.True(Real.Sqrt(Real.Of(new Rational(n))) * Real.Sqrt(Real.Of(new Rational(n))) == Real.Of(new Rational(n))); // two nodes: folded to the root of the square
        Assert.True(Real.Floor(s) == 10000000025);                   // sqrt(ab) = (a+b)/2 - 49/(2*10^10) ~ 10^10 + 26 - 2.5e-9
    }

    [Fact]
    public void Limit_ReciprocalOfManyIndependentRoots_StaysLazy()
    {
        // five independent square roots need 2^5 conjugates; the exact rationalisation is limited to four primes.
        var x = S(2) + S(3) + S(5) + S(7) + S(11);
        var inv = 1 / x;
        Assert.False(inv.IsExact);
        Assert.True(x * inv == 1);                                  // proven by the separation bound
        Assert.True((1 / (S(2) + S(3) + S(5) + S(7))).IsExact);     // four primes: still exact
    }

    [Fact]
    public void HashCode_DependsOnTheValueOnly()
    {
        Assert.NotEqual(Real.Pi.GetHashCode(), Real.E.GetHashCode());
        Assert.Equal(((Real)6).GetHashCode(), (S(2) * S(18)).GetHashCode());
    }

    [Fact]
    public void Limit_NoNaNOrInfinity()
    {
        Assert.False(Real.IsNaN(Real.Pi));
        Assert.False(Real.IsInfinity(Real.Pi));
        Assert.Throws<ArgumentException>(() => (Real)double.NaN);
        Assert.Throws<ArgumentException>(() => (Real)double.PositiveInfinity);
        Assert.False(Real.TryParse("abc", null, out _));
    }

    [Fact]
    public void Limit_ExplicitRationalConversion_OnlyForExactRationals()
    {
        Assert.Equal(new Rational(1, 2), (Rational)R(1, 2));
        Assert.Throws<InvalidCastException>(() => (Rational)S(2));
        Assert.Throws<InvalidCastException>(() => (Integer)R(1, 2));
        Assert.Equal((Integer)5, (Integer)R(5));
    }

    #endregion

    #region Conversions and tower

    [Fact]
    public void ImplicitTower_IntegerRationalReal()
    {
        Real a = 3;
        Real b = 4L;
        Real c = (Integer)5;
        Real d = new Rational(1, 3);
        Real e = new BigInteger(7);
        Real f = 0.25m;
        Assert.True(a + b + c + d + e + f == R(1, 3) + 19 + R(1, 4));
        Assert.True(2 * S(2) == S(8));
        Assert.True(S(2) * new Rational(1, 2) == S(2) / 2);
        Assert.True(1 + S(2) == S(2) + 1);
    }

    [Fact]
    public void FromDouble_IsTheExactBinaryValue()
    {
        Assert.True((Real)0.5 == R(1, 2));
        Assert.True((Real)0.1 != R(1, 10));
        Assert.True((Real)0.1 == new Rational(3602879701896397, 36028797018963968));
        Assert.True((Real)(-6.0) == -6);
        Assert.True((Real)double.Epsilon > 0);
    }

    [Fact]
    public void GenericMath_Works()
    {
        static T Hyp<T>(T a, T b) where T : IRootFunctions<T> => T.Sqrt(a * a + b * b);
        static T Poly<T>(T x) where T : INumber<T> => x * x + T.CreateChecked(3) * x + T.One;
        static T Make<T>(double d) where T : INumberBase<T> => T.CreateChecked(d);
        static T Ident<T>() where T : IAdditiveIdentity<T, T> => T.AdditiveIdentity;
        static T T1<T>() where T : IMultiplicativeIdentity<T, T> => T.MultiplicativeIdentity;
        Assert.True(Hyp<Real>(3, 4) == 5);
        Assert.True(Hyp<Real>(1, 1) == S(2));
        Assert.True(Poly<Real>(S(2)) == 3 + 3 * S(2));   // (sqrt2)^2 + 3 sqrt2 + 1
        Assert.True(Make<Real>(0.5) == R(1, 2));
        Assert.True(Make<Real>(7) == 7);
        Assert.Equal(7, int.CreateChecked(Real.Of(new Rational(7))));
        Assert.Equal(3, int.CreateTruncating(Real.Pi));
        Assert.Equal(-3, int.CreateTruncating(-Real.Pi));
        Assert.Equal(Math.PI, double.CreateChecked(Real.Pi));
        Assert.True(Real.Zero == Ident<Real>());
        Assert.True(Real.One == T1<Real>());
        Assert.True(Real.Clamp(Real.Pi, 0, 3) == 3);
        Assert.True(Real.Min(S(2), S(3)) == S(2));
        Assert.True(Real.CopySign(S(2), -1) == -S(2));
        Assert.True(Real.Abs(1 - S(2)) == S(2) - 1);
    }

    [Fact]
    public void Parse_AndFormat()
    {
        Assert.True(Real.Parse("1.25", null) == R(5, 4));
        Assert.True(Real.Parse("-3/4", null) == R(-3, 4));
        Assert.True(Real.Parse("1e-3", null) == R(1, 1000));
        Assert.True(Real.Parse("-0.5E2", null) == -50);
        Assert.True(Real.Parse(".5", null) == R(1, 2));
        Assert.True(Real.TryParse("12", null, out var r) && r == 12);
        Assert.Throws<FormatException>(() => Real.Parse("1.2.3", null));
        Assert.Equal("pi", Real.Pi.ToString());
        Assert.Throws<FormatException>(() => Real.Pi.ToString("X", null));
        Span<char> buf = stackalloc char[32];
        Assert.True(R(1, 4).TryFormat(buf, out var n, "F3", null));
        Assert.Equal("0.250", buf[..n].ToString());
    }

    #endregion

    #region Rounding and remainder

    [Fact]
    public void Floor_Ceiling_Truncate_Round()
    {
        Assert.True(Real.Floor(Real.Pi) == 3);
        Assert.True(Real.Ceiling(S(2)) == 2);
        Assert.True(Real.Floor(-S(2)) == -2);
        Assert.True(Real.Truncate(-Real.E) == -2);
        Assert.True(Real.Round(R(-5, 2)) == -3);
        Assert.True(Real.Round(R(5, 2)) == 3);
        Assert.True(Real.Floor(Real.Exp(Real.Ln(5))) == 5);
        Assert.True(Real.Floor(Real.Exp(10)) == 22026);              // e^10 = 22026.4657948...
        Assert.True(Real.Floor(Real.Pi * BigInteger.Pow(10, 30)) == BigInteger.Parse("3141592653589793238462643383279"));
    }

    [Fact]
    public void IsInteger_AndRemainder()
    {
        Assert.True(Real.Sqrt(16).IsInteger);
        Assert.False(S(2).IsInteger);
        Assert.True(Real.Exp(Real.Ln(5)).IsInteger);
        Assert.True(Real.IsEvenInteger(R(6)));
        Assert.True(Real.IsOddInteger(R(7)));
        Assert.False(Real.IsEvenInteger(R(7)));
        Assert.True(R(15, 2) % 2 == R(3, 2));
        Assert.True(R(-15, 2) % 2 == R(-3, 2));
        Assert.True(Real.Pi % 1 == Real.Pi - 3);
        Assert.True(S(2) % S(2) == 0);
    }

    #endregion

    #region Expression conversion

    [Fact]
    public void ExpressionToReal_EvaluatesClosedExpressionsExactly()
    {
        Assert.True(Expression.Sqrt(8).ToReal() == 2 * S(2));
        Assert.True((Expression.Sqrt(2) * Expression.Sqrt(2)).ToReal() == 2);
        Assert.True(Expression.Sin(Expression.Pi / 6).ToReal() == R(1, 2));
        Assert.True(Expression.Exp(Expression.Log(Expression.Constant(new Rational(5)))).ToReal() == 5);
        Assert.True(Expression.Log(Expression.Constant(new Rational(8)), Expression.Constant(new Rational(2))).ToReal() == 3);
        Assert.True((Expression.Constant(new Rational(1)) / (1 + Expression.Sqrt(2))).ToReal() == S(2) - 1);
        Assert.True(Expression.Pow(Expression.Constant(new Rational(8)), Expression.Constant(new Rational(2, 3))).ToReal() == 4);
        Assert.True(Expression.Function("arctan", Expression.Constant(new Rational(1))).ToReal() == Real.Pi / 4);
        Assert.Equal("1.4142135624", Expression.Sqrt(2).ToReal().ToString(10));
    }

    [Fact]
    public void ExpressionToReal_Rejects_VariablesAndUnknownFunctions()
    {
        Assert.Throws<InvalidOperationException>(() => Expression.Variable("x").ToReal());
        Assert.Throws<NotSupportedException>(() => Expression.Function("gamma", Expression.Constant(new Rational(3))).ToReal());
    }

    [Fact]
    public void ToExpression_RoundTrips()
    {
        foreach (var x in new[] { S(2), 3 * S(2) + 1, S(2) - S(3) / 2, Real.Pi * 2, Real.Exp(S(2)), Real.Sin(1) + Real.Cos(2), Real.Cbrt(5), R(-3, 7), Real.Atan(R(1, 3)) })
        {
            Assert.True(x.ToExpression().ToReal() == x);
        }

        Assert.Equal("\\pi", Real.Pi.ToLatex());
        Assert.Contains("\\sqrt{2}", (3 * S(2) + 1).ToLatex());
        Assert.Equal("1/3", R(1, 3).ToExpression().ToString());
    }

    [Fact]
    public void RootOf_IsAnExactRealNumber()
    {
        // t^5 - t - 1 is irreducible with the single real root 1.1673039782...; its value must be proven to be 0, not only small
        var root = new RootOfExpression([-1, -1, 0, 0, 0, 1], 0);
        var t = root.ToReal();
        Assert.True(Real.TryCompare(t * t * t * t * t - t, Real.One, 50, out int sign));
        Assert.Equal(0, sign);
        Assert.Equal(1, (t - R(11673, 10000)).Sign);
        Assert.Equal(-1, (t - R(11674, 10000)).Sign);

        // a difference far below 50 digits is not taken for 0
        var tiny = Real.Of(new Rational(BigInteger.One, BigInteger.Pow(10, 60)));
        Assert.Equal(1, (t * t * t * t * t - t - 1 + tiny).Sign);

        // rational coefficients: 2 t^2 = 1 has the root 1/sqrt 2, compared with the surd
        Assert.True(new RootOfExpression([-1, 0, 2], 1).ToReal() == Real.One / S(2));
        Assert.Equal(root, t.ToExpression());
    }

    #endregion
}
