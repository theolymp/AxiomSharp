using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.AlgebraicStructures.Tests;

public class MatrixFunctionTests
{
    private static readonly EvaluationContext D20 = EvaluationContext.Empty.WithDigits(20);
    private static readonly Rational Tiny = Rational.Pow(10, -20);

    private static Matrix<Rational> M(Rational a, Rational b, Rational c, Rational d) =>
        new(new Rational[,] { { a, b }, { c, d } });

    // S diag(x, y) S^(-1) with S = [[1,1],[1,2]], S^(-1) = [[2,-1],[-1,1]]
    private static Matrix<Rational> Similar(Rational x, Rational y) => M(2 * x - y, y - x, 2 * x - 2 * y, 2 * y - x);

    private static void Within(Matrix<Rational> expected, MatrixSeriesResult actual, Rational slack = default)
    {
        Assert.True(actual.ErrorBound < Tiny);
        for (int i = 0; i < expected.Rows; i++)
        {
            for (int j = 0; j < expected.Columns; j++)
            {
                Assert.True(Rational.Abs(expected[i, j] - actual.Value[i, j]) <= actual.ErrorBound + slack,
                    $"entry {i},{j}: {(expected[i, j] - actual.Value[i, j]).ToDouble()} > {actual.ErrorBound.ToDouble()}");
            }
        }
    }

    private static Rational Slack => Rational.Pow(10, -40);

    // checked against the inverse operations, which are computed independently: the exact cube of the root, and the
    // exponential series of the logarithm; ||A|| < 30, so the amplification of the errors stays far below 10^10
    [Fact]
    public void NineByNineLogarithmAndThirdRootInvert()
    {
        var entries = new Rational[9, 9];
        for (int i = 0; i < 9; i++)
        {
            for (int j = 0; j < 9; j++)
            {
                entries[i, j] = (((i * 5) + (j * 3) + (i * j)) % 7) - 3 + (i == j ? 14 : 0);
            }
        }

        var a = new Matrix<Rational>(entries);
        var log = MatrixSeries.Log(a, D20);
        var root = MatrixSeries.Pow(a, new Rational(1, 3), D20);
        Assert.True(log.ErrorBound < Tiny && root.ErrorBound < Tiny);

        var cube = MatrixSeries.Pow(root.Value, 3).Value;
        Assert.True(MatrixSeries.RowSumNorm(cube.Subtract(a)) < Rational.Pow(10, -15));
        var back = MatrixSeries.Exp(log.Value, EvaluationContext.Empty.WithDigits(30)).Value;
        Assert.True(MatrixSeries.RowSumNorm(back.Subtract(a)) < Rational.Pow(10, -10));
    }

    public static TheoryData<string> Names => new() { "sin", "cos", "sinh", "cosh" };

    private static (Func<Matrix<Rational>, EvaluationContext, MatrixSeriesResult> Matrix, Func<Rational, Rational> Scalar) Function(string name) =>
        name switch
        {
            "sin" => ((a, c) => MatrixSeries.Sin(a, c), x => RationalMath.Sin(x, 60)),
            "cos" => ((a, c) => MatrixSeries.Cos(a, c), x => RationalMath.Cos(x, 60)),
            "sinh" => ((a, c) => MatrixSeries.Sinh(a, c), x => (RationalMath.Exp(x, 60) - RationalMath.Exp(-x, 60)) / 2),
            _ => ((a, c) => MatrixSeries.Cosh(a, c), x => (RationalMath.Exp(x, 60) + RationalMath.Exp(-x, 60)) / 2),
        };

    [Theory]
    [MemberData(nameof(Names))]
    public void DiagonalAndSimilarMatricesMatchTheScalarFunction(string name)
    {
        // f(S diag(x, y) S^(-1)) = S diag(f x, f y) S^(-1), scalar values from RationalMath at 60 digits
        var (f, scalar) = Function(name);
        foreach (var (x, y) in new (Rational, Rational)[] { (1, -2), (new Rational(1, 3), new Rational(7, 2)), (50, -3) })
        {
            Within(M(scalar(x), 0, 0, scalar(y)), f(M(x, 0, 0, y), D20), Slack);
            Within(Similar(scalar(x), scalar(y)), f(Similar(x, y), D20), Slack);
        }
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void NonDiagonalisableMatrices(string name)
    {
        // Jordan block [[l,1],[0,l]]: f = [[f l, f' l],[0, f l]]
        var (f, scalar) = Function(name);
        var derivative = Function(name switch { "sin" => "cos", "cos" => "sin", "sinh" => "cosh", _ => "sinh" }).Scalar;
        var sign = name == "cos" ? -1 : 1;
        Rational l = new(5, 2);
        Within(M(scalar(l), sign * derivative(l), 0, scalar(l)), f(M(l, 1, 0, l), D20), Slack);
    }

    [Fact]
    public void RotationGenerator()
    {
        // A = [[0,-t],[t,0]] has A^2 = -t^2 I, so cos A = cosh(t) I and sin A = sinh(t)/t A
        Rational t = 3;
        var a = M(0, -t, t, 0);
        var cosh = (RationalMath.Exp(t, 60) + RationalMath.Exp(-t, 60)) / 2;
        var sinh = (RationalMath.Exp(t, 60) - RationalMath.Exp(-t, 60)) / 2;
        Within(M(cosh, 0, 0, cosh), MatrixSeries.Cos(a, D20), Slack);
        Within(M(0, -sinh, sinh, 0), MatrixSeries.Sin(a, D20), Slack);
    }

    [Fact]
    public void PythagoreanIdentities()
    {
        Matrix<Rational> a = M(1, 2, new Rational(1, 3), -1);
        var (s, c) = (MatrixSeries.Sin(a, D20).Value, MatrixSeries.Cos(a, D20).Value);
        var (sh, ch) = (MatrixSeries.Sinh(a, D20).Value, MatrixSeries.Cosh(a, D20).Value);
        var one = s.Multiply(s).Add(c.Multiply(c));
        var hyperbolic = ch.Multiply(ch).Subtract(sh.Multiply(sh));
        var identity = Matrix<Rational>.Identity(2);
        Assert.True(MatrixSeries.RowSumNorm(one.Subtract(identity)) < 100 * Tiny);
        Assert.True(MatrixSeries.RowSumNorm(hyperbolic.Subtract(identity)) < 100 * Tiny);
    }

    [Fact]
    public void NilpotentArgumentsAreExact()
    {
        // N^3 = 0: sin N = N, cos N = I - N^2/2, sinh N = N, cosh N = I + N^2/2
        Matrix<Rational> n = new(new Rational[,] { { 0, 2, 5 }, { 0, 0, 3 }, { 0, 0, 0 } });
        var half = n.Multiply(n).ScalarMultiply(new Rational(1, 2));
        var identity = Matrix<Rational>.Identity(3);
        foreach (var (result, expected) in new[]
        {
            (MatrixSeries.Sin(n), n), (MatrixSeries.Sinh(n), n),
            (MatrixSeries.Cos(n), identity.Subtract(half)), (MatrixSeries.Cosh(n), identity.Add(half)),
        })
        {
            Assert.True(result.IsExact);
            Assert.Equal(expected, result.Value);
        }
    }

    [Fact]
    public void SquareRootOfEntriesBeyondTheRangeOfDouble()
    {
        // sqrt(10^400 A) = 10^200 sqrt A
        var (big, root) = (Rational.Pow(10, 400), Rational.Pow(10, 200));
        Within(Similar(root * RationalMath.Sqrt(2, 300), root * RationalMath.Sqrt(3, 300)), MatrixSeries.Sqrt(Similar(2 * big, 3 * big), D20), Slack);
    }

    [Fact]
    public void SquareRootOfDiagonalSimilarAndJordanMatrices()
    {
        var (r2, r3) = (RationalMath.Sqrt(2, 60), RationalMath.Sqrt(3, 60));
        Within(M(r2, 0, 0, r3), MatrixSeries.Sqrt(M(2, 0, 0, 3), D20), Slack);
        Within(Similar(r2, r3), MatrixSeries.Sqrt(Similar(2, 3), D20), Slack);
        var r50 = RationalMath.Sqrt(50, 60);
        Within(Similar(r50, r2), MatrixSeries.Sqrt(Similar(50, 2), D20), Slack);
        // sqrt [[2,1],[0,2]] = [[sqrt 2, 1/(2 sqrt 2)],[0, sqrt 2]]
        Within(M(r2, 1 / (2 * r2), 0, r2), MatrixSeries.Sqrt(M(2, 1, 0, 2), D20), Slack);
        // rotation by 90 degrees: the principal root is the rotation by 45 degrees
        Within(M(r2 / 2, -r2 / 2, r2 / 2, r2 / 2), MatrixSeries.Sqrt(M(0, -1, 1, 0), D20), Slack);
    }

    [Fact]
    public void SquareRootNextToTheBranchCutAndWithALargeNorm()
    {
        // [[a,-b],[b,a]] acts like a + bi; the root of -1 + 2e i is e' + i/e' with e'^2 = (sqrt(1 + 4 e^2) - 1)/2
        var e = new Rational(1, 1000000);
        var re = RationalMath.Sqrt((RationalMath.Sqrt(1 + 4 * e * e, 80) - 1) / 2, 60);
        var im = e / re;
        Within(M(re, -im, im, re), MatrixSeries.Sqrt(M(-1, -2 * e, 2 * e, -1), D20), Slack);
        var (big, small) = (RationalMath.Sqrt(1000003, 60), RationalMath.Sqrt(new Rational(1, 1000003), 60));
        Within(Similar(big, small), MatrixSeries.Sqrt(Similar(1000003, new Rational(1, 1000003)), D20), Slack);
    }

    [Fact]
    public void RationalSquareRootsAreExact()
    {
        foreach (var root in new[] { M(3, 1, 0, 2), Similar(new Rational(1, 3), 7), M(1, -2, 2, 1), M(1, 1, 0, 1) })
        {
            var result = MatrixSeries.Sqrt(root.Multiply(root), D20);
            Assert.True(result.IsExact);
            Assert.Equal(root, result.Value);
        }
    }

    [Theory]
    [InlineData(-1, 0, 0, -1)]     // eigenvalue -1 twice
    [InlineData(-4, 0, 0, 1)]
    [InlineData(1, 0, 0, 0)]       // singular
    [InlineData(0, 1, 0, 0)]       // nilpotent: no square root at all
    public void SquareRootAndFractionalPowerNeedASpectrumOffTheNegativeAxis(int a, int b, int c, int d)
    {
        Assert.Throws<ArgumentException>(() => MatrixSeries.Sqrt(M(a, b, c, d)));
        Assert.Throws<ArgumentException>(() => MatrixSeries.Pow(M(a, b, c, d), new Rational(1, 3)));
    }

    [Fact]
    public void NonSquareAndSingularNegativePowersThrow()
    {
        Matrix<Rational> wide = new(new Rational[,] { { 1, 2 } });
        Assert.Throws<ArgumentException>(() => MatrixSeries.Sin(wide));
        Assert.Throws<ArgumentException>(() => MatrixSeries.Sqrt(wide));
        Assert.Throws<ArgumentException>(() => MatrixSeries.Pow(wide, 2));
        Assert.Throws<ArgumentException>(() => MatrixSeries.Pow(M(1, 0, 0, 0), -1));
    }

    [Fact]
    public void IntegerPowersAreExact()
    {
        var a = M(1, 1, 1, 0);
        Assert.Equal(M(89, 55, 55, 34), MatrixSeries.Pow(a, 10).Value);    // Fibonacci numbers
        Assert.Equal(M(0, 1, 1, -1), MatrixSeries.Pow(a, -1).Value);
        Assert.Equal(Matrix<Rational>.Identity(2), MatrixSeries.Pow(a, 0).Value);
        Assert.True(MatrixSeries.Pow(a, -3).IsExact);
    }

    [Fact]
    public void FractionalPowers()
    {
        // 8^(2/3) = 4, 27^(2/3) = 9, carried through the similarity
        Within(Similar(4, 9), MatrixSeries.Pow(Similar(8, 27), new Rational(2, 3), D20));
        var r = RationalMath.Root(50, 3, 60);
        Within(M(1 / r, 0, 0, 1), MatrixSeries.Pow(M(50, 0, 0, 1), new Rational(-1, 3), D20), Slack);
        Assert.Equal(MatrixSeries.Sqrt(M(2, 1, 1, 2), D20), MatrixSeries.Pow(M(2, 1, 1, 2), new Rational(1, 2), D20));
        // unipotent: (I + N)^(1/3) = I + N/3
        var unipotent = MatrixSeries.Pow(M(1, 1, 0, 1), new Rational(1, 3));
        Assert.True(unipotent.IsExact);
        Assert.Equal(M(1, new Rational(1, 3), 0, 1), unipotent.Value);
    }

    private static Matrix<Rational> Power(Matrix<Rational> x, int k) => MatrixSeries.Pow(x, k).Value;

    private static void Exact(Matrix<Rational> expected, MatrixSeriesResult actual)
    {
        Assert.True(actual.IsExact, $"bound {actual.ErrorBound.ToDouble()}");
        Assert.Equal(expected, actual.Value);
    }

    [Fact]
    public void RationalRootsOfDiagonalisableMatricesAreExact()
    {
        var third = new Rational(1, 3);
        // diag(8, 27) = diag(2, 3)^3, and the same carried through the similarity; 2 and 3 are positive, hence principal
        Exact(M(2, 0, 0, 3), MatrixSeries.Pow(M(8, 0, 0, 27), third));
        Exact(Similar(2, 3), MatrixSeries.Pow(Similar(8, 27), third, D20));
        // p/q gives X^p: (A^(1/3))^2 and (A^(1/3))^(-2)
        Exact(Similar(4, 9), MatrixSeries.Pow(Similar(8, 27), new Rational(2, 3)));
        Exact(Similar(new Rational(1, 4), new Rational(1, 9)), MatrixSeries.Pow(Similar(8, 27), new Rational(-2, 3)));
        // 2^5 = 32 and 3^5 = 243
        Exact(Similar(8, 27), MatrixSeries.Pow(Similar(32, 243), new Rational(3, 5)));
        // 1x1: (1/16)^(1/4) = 1/2
        Exact(new(new Rational[,] { { new Rational(1, 2) } }),
            MatrixSeries.Pow(new(new Rational[,] { { new Rational(1, 16) } }), new Rational(1, 4)));
    }

    [Fact]
    public void RationalRootsWithJordanBlocksAndFractionalEntriesAreExact()
    {
        var third = new Rational(1, 3);
        // [[2,1],[0,2]]^3 = [[8, 3*4],[0, 8]]
        Exact(M(2, 1, 0, 2), MatrixSeries.Pow(M(8, 12, 0, 8), third));
        Exact(M(4, 4, 0, 4), MatrixSeries.Pow(M(8, 12, 0, 8), new Rational(2, 3)));
        // fractional entries, powers formed by multiplication
        var x = M(new Rational(3, 7), new Rational(1, 5), new Rational(-1, 11), new Rational(5, 4));
        Exact(x, MatrixSeries.Pow(Power(x, 3), third));
        // the root has the denominator 7, its cube [[1, 1],[0, 8]] has none: (2^3 - 1)/7 = 1
        Exact(M(1, new Rational(1, 7), 0, 2), MatrixSeries.Pow(M(1, 1, 0, 8), third));
    }

    [Fact]
    public void RationalRootsWithComplexEigenvaluesAreExact()
    {
        // [[2,-1],[1,2]] has the eigenvalues 2 +- i with |arg| = atan(1/2), about 26.6 degrees < 180/q for q = 3 to 6
        var x = M(2, -1, 1, 2);
        for (int q = 3; q <= 6; q++)
        {
            Exact(x, MatrixSeries.Pow(Power(x, q), new Rational(1, q), D20));
        }

        // eigenvalues 4 +- 7i, arg = atan(7/4), about 60.3 degrees: just outside the sector of q = 3, inside that of q = 2
        var steep = M(4, -7, 7, 4);
        Exact(Power(steep, 3), MatrixSeries.Pow(Power(steep, 2), new Rational(3, 2), D20));
        // eigenvalues 4 +- 6.9i: tan of the argument is 69/40 = 1.725, just below tan 60 deg = 1.732...
        var near = M(4, new Rational(-69, 10), new Rational(69, 10), 4);
        Exact(near, MatrixSeries.Pow(Power(near, 3), new Rational(1, 3), D20));
    }

    [Fact]
    public void ARationalRootThatIsNotPrincipalIsNotReturned()
    {
        // X = [[-1,-1],[1,-1]] has the eigenvalues -1 +- i = sqrt 2 e^(+-135 i deg), so X^3 = [[2,-2],[2,2]] has
        // 2 sqrt 2 e^(+-45 i deg); its principal cube root has sqrt 2 e^(+-15 i deg): irrational
        var x = M(-1, -1, 1, -1);
        var a = M(2, -2, 2, 2);
        Assert.Equal(a, Power(x, 3));
        var result = MatrixSeries.Pow(a, new Rational(1, 3), D20);
        Assert.False(result.IsExact);
        var (re, im) = (RationalMath.Sqrt(2, 60) * RationalMath.Cos(RationalMath.Pi(60) / 12, 60),
            RationalMath.Sqrt(2, 60) * RationalMath.Sin(RationalMath.Pi(60) / 12, 60));
        Within(M(re, -im, im, re), result, Slack);
        // 4 + 8i has arg atan 2 > 60 degrees: its cube has the principal root (4 + 8i) e^(-120 i deg), which is irrational
        var y = M(4, -8, 8, 4);
        Assert.False(MatrixSeries.Pow(Power(y, 3), new Rational(1, 3), D20).IsExact);
    }

    [Fact]
    public void HalfIntegerPowersUseTheExactSquareRoot()
    {
        // [[2,1],[0,3]]^2 = [[4,5],[0,9]]
        var x = M(2, 1, 0, 3);
        var a = M(4, 5, 0, 9);
        Exact(Power(x, 3), MatrixSeries.Pow(a, new Rational(3, 2)));
        Exact(MatrixSeries.Pow(x, -1).Value, MatrixSeries.Pow(a, new Rational(-1, 2)));
        Exact(Power(x, 5), MatrixSeries.Pow(a, new Rational(5, 2)));
    }

    [Fact]
    public void IrrationalPowersStayApproximate()
    {
        // det [[2,1],[1,1]] = 1 is a cube, but the eigenvalues (3 +- sqrt 5)/2 have irrational cube roots
        var result = MatrixSeries.Pow(M(2, 1, 1, 1), new Rational(1, 3), D20);
        Assert.False(result.IsExact);
        Assert.True(result.ErrorBound < Tiny);
        // det diag(2, 4) = 8 is a cube, the roots are not rational
        Within(M(RationalMath.Root(2, 3, 60), 0, 0, RationalMath.Root(4, 3, 60)),
            MatrixSeries.Pow(M(2, 0, 0, 4), new Rational(1, 3), D20), Slack);
        // det diag(2, 8) = 16 is a square, the root of 2 is not rational: 2^(3/2) = 2 sqrt 2, 8^(3/2) = 16 sqrt 2
        var r = RationalMath.Sqrt(2, 60);
        Within(M(2 * r, 0, 0, 16 * r), MatrixSeries.Pow(M(2, 0, 0, 8), new Rational(3, 2), D20), 16 * Slack);
    }

    [Fact]
    public void RootsReproduceTheMatrix()
    {
        var a = M(5, 4, 1, 2);
        var square = MatrixSeries.Sqrt(a, D20);
        var cube = MatrixSeries.Pow(a, new Rational(1, 3), D20);
        Assert.True(square.ErrorBound < Tiny && cube.ErrorBound < Tiny);
        var x = square.Value;
        var y = cube.Value;
        Assert.True(MatrixSeries.RowSumNorm(x.Multiply(x).Subtract(a)) < 100 * Tiny);
        Assert.True(MatrixSeries.RowSumNorm(y.Multiply(y).Multiply(y).Subtract(a)) < 100 * Tiny);
    }

    [Fact]
    public void BoundsHoldAgainstAMorePreciseRun()
    {
        // the true value lies within the bound of the 45-digit run, far below the 12-digit bound
        var random = new Random(20261227);
        var low = EvaluationContext.Empty.WithDigits(12);
        var high = EvaluationContext.Empty.WithDigits(45);
        var functions = new Func<Matrix<Rational>, EvaluationContext, MatrixSeriesResult>[]
        {
            MatrixSeries.Sin, MatrixSeries.Cos, MatrixSeries.Sinh, MatrixSeries.Cosh, MatrixSeries.Sqrt,
            (a, c) => MatrixSeries.Pow(a, new Rational(2, 3), c), (a, c) => MatrixSeries.Pow(a, new Rational(-5, 2), c),
        };
        for (int trial = 0; trial < 6; trial++)
        {
            int n = 2 + trial % 3;
            // diagonally dominant: every eigenvalue lies in the right half-plane
            var a = Matrix<Rational>.FromFunction(n, n,
                (i, j) => new Rational(random.Next(-9, 10), random.Next(1, 5)) + (i == j ? 9 * n : 0));
            foreach (var f in functions.Skip(trial < 3 ? 0 : 4))
            {
                var rough = f(a, low);
                var fine = f(a, high);
                Assert.True(rough.ErrorBound < Rational.Pow(10, -12));
                Assert.True(MatrixSeries.RowSumNorm(rough.Value.Subtract(fine.Value)) <= n * (rough.ErrorBound + fine.ErrorBound));
                for (int i = 0; i < n; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        Assert.True(Rational.Abs(rough.Value[i, j] - fine.Value[i, j]) <= rough.ErrorBound + fine.ErrorBound);
                    }
                }
            }
        }
    }
}
