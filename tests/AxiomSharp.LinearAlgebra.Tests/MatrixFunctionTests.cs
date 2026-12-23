using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.LinearAlgebra.Tests;

/// <summary>
/// Primary matrix functions sin, cos, rational powers (square root) and logarithm through the Jordan form. Reference values
/// are hand-derived (comments) or truncated Taylor series computed independently in rational arithmetic.
/// </summary>
public class MatrixFunctionTests
{
    private static readonly Rational Tol = new(1, BigInteger.Pow(10, 20));
    private static readonly EvaluationContext Ctx = EvaluationContext.Empty.WithDigits(40);
    private static readonly BigInteger Scale = BigInteger.Pow(10, 45);

    private static Matrix M(int[,] a)
    {
        var e = new Expression[a.GetLength(0), a.GetLength(1)];
        for (int i = 0; i < e.GetLength(0); i++)
        {
            for (int j = 0; j < e.GetLength(1); j++)
            {
                e[i, j] = Expression.Constant(new Rational(a[i, j]));
            }
        }

        return new Matrix(e);
    }

    private static Rational Val(Expression e, EvaluationContext? ctx = null) => e.Evaluate(ctx ?? Ctx);

    private static Rational Round(Rational x) => new(Rational.Floor(x * Scale).Numerator, Scale);

    private static Rational[,] Mul(Rational[,] a, Rational[,] b)
    {
        int n = a.GetLength(0);
        var c = new Rational[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                var s = Rational.Zero;
                for (int k = 0; k < n; k++)
                {
                    s += a[i, k] * b[k, j];
                }

                c[i, j] = Round(s);
            }
        }

        return c;
    }

    /// <summary>Taylor series of sin(At) (odd terms) or cos(At) (even terms), 60 terms, rounded to 45 digits.</summary>
    private static Rational[,] TaylorTrig(int[,] a, Rational t, bool sine)
    {
        int n = a.GetLength(0);
        var at = new Rational[n, n];
        var sum = new Rational[n, n];
        var term = new Rational[n, n];   // (At)^k / k!
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                at[i, j] = a[i, j] * t;
                term[i, j] = i == j ? Rational.One : Rational.Zero;
                sum[i, j] = sine ? Rational.Zero : term[i, j];
            }
        }

        for (int k = 1; k <= 60; k++)
        {
            term = Mul(term, at);
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    term[i, j] = Round(term[i, j] / k);
                }
            }

            if ((k % 2 == 1) != sine)
            {
                continue;
            }

            int sign = (sine ? (k - 1) / 2 : k / 2) % 2 == 0 ? 1 : -1;
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    sum[i, j] += sign * term[i, j];
                }
            }
        }
        return sum;
    }

    private static void AssertClose(Rational[,] expected, Matrix actual, EvaluationContext? ctx = null)
    {
        for (int i = 0; i < actual.Rows; i++)
        {
            for (int j = 0; j < actual.Columns; j++)
            {
                var v = Val(actual[i, j], ctx);
                Assert.True(Rational.Abs(v - expected[i, j]) < Tol, $"({i},{j}): {v.ToDouble()} vs {expected[i, j].ToDouble()}");
            }
        }
    }

    private static Rational[,] Values(Matrix m, EvaluationContext? ctx = null)
    {
        var r = new Rational[m.Rows, m.Columns];
        for (int i = 0; i < m.Rows; i++)
        {
            for (int j = 0; j < m.Columns; j++)
            {
                r[i, j] = Val(m[i, j], ctx);
            }
        }

        return r;
    }

    private static Rational[,] R(int[,] a)
    {
        var r = new Rational[a.GetLength(0), a.GetLength(1)];
        for (int i = 0; i < a.GetLength(0); i++)
        {
            for (int j = 0; j < a.GetLength(1); j++)
            {
                r[i, j] = a[i, j];
            }
        }

        return r;
    }

    public static TheoryData<int[,]> TrigMatrices => new()
    {
        new[,] { { 1, 1 }, { 1, 0 } },                                                   // eigenvalues (1 +- sqrt5)/2
        new[,] { { 1, -2, 0 }, { 2, 1, 0 }, { 0, 0, 3 } },                               // 1 +- 2i, 3
        new[,] { { 0, -1, 1, 0 }, { 1, 0, 0, 1 }, { 0, 0, 0, -1 }, { 0, 0, 1, 0 } },     // J_2(+-i)
        new[,] { { 2, 1, 0 }, { 0, 2, 1 }, { 0, 0, 2 } },                                // J_3(2)
        new[,] { { 5, 4, 2, 1 }, { 0, 1, -1, -1 }, { -1, -1, 3, 0 }, { 1, 1, -1, 2 } },  // the 4 x 4 case of Exp_MatchesTaylorSeries
    };

    [Theory]
    [MemberData(nameof(TrigMatrices))]
    public void SinCos_MatchTaylorSeries(int[,] a)
    {
        var t = Expression.Variable("t");
        var half = new Rational(1, 2);
        var ctx = Ctx.With("t", half);
        AssertClose(TaylorTrig(a, half, sine: true), MatrixFunctions.Sin(M(a), t), ctx);
        AssertClose(TaylorTrig(a, half, sine: false), MatrixFunctions.Cos(M(a), t), ctx);
    }

    [Fact]
    public void SinCos_PythagoreanIdentity()
    {
        // sin^2 A + cos^2 A = I holds for matrices because sin A and cos A are power series in the same A.
        var a = new[,] { { 1, -2, 0 }, { 2, 1, 0 }, { 0, 0, 3 } };
        var s = Values(MatrixFunctions.Sin(M(a)));
        var c = Values(MatrixFunctions.Cos(M(a)));
        var s2 = Mul(s, s);
        var c2 = Mul(c, c);
        for (int i = 0; i < 3; i++)
        {
            for (int j = 0; j < 3; j++)
            {
                Assert.True(Rational.Abs(s2[i, j] + c2[i, j] - (i == j ? 1 : 0)) < Tol);
            }
        }
    }

    [Fact]
    public void Cos_OfRotationGenerator_IsCoshTimesIdentity()
    {
        // A = [[0, 1], [-1, 0]] has A^2 = -I, so cos(At) = sum (-1)^k (At)^(2k)/(2k)! = sum t^(2k)/(2k)! I = cosh(t) I,
        // and sin(At) = sinh(t) A.
        var t = Expression.Variable("t");
        var a = M(new[,] { { 0, 1 }, { -1, 0 } });
        var ctx = Ctx.With("t", new Rational(3, 4));
        var cosh = RationalMath.Cosh(new Rational(3, 4), 40);
        var sinh = RationalMath.Sinh(new Rational(3, 4), 40);
        AssertClose(new Rational[,] { { cosh, 0 }, { 0, cosh } }, MatrixFunctions.Cos(a, t), ctx);
        AssertClose(new Rational[,] { { 0, sinh }, { -sinh, 0 } }, MatrixFunctions.Sin(a, t), ctx);
    }

    [Fact]
    public void Sin_OfNilpotentMatrix_IsTheTruncatedSeries()
    {
        // N = [[0, 1], [0, 0]], N^2 = 0: sin(Nt) = Nt exactly, cos(Nt) = I.
        var t = Expression.Variable("t");
        var s = MatrixFunctions.Sin(M(new[,] { { 0, 1 }, { 0, 0 } }), t);
        Assert.Equal(new Rational(5), Val(s[0, 1], Ctx.With("t", 5)));
        Assert.Equal(Rational.Zero, Val(s[0, 0], Ctx.With("t", 5)));
        var c = MatrixFunctions.Cos(M(new[,] { { 0, 1 }, { 0, 0 } }), t);
        Assert.Equal(Rational.One, Val(c[1, 1], Ctx.With("t", 5)));
        Assert.Equal(Rational.Zero, Val(c[0, 1], Ctx.With("t", 5)));
    }

    [Fact]
    public void Sqrt_ExactCases()
    {
        // [[5,4],[4,5]] = [[2,1],[1,2]]^2 and [[2,1],[1,2]] has the positive eigenvalues 1, 3.
        Assert.Equal(R(new[,] { { 2, 1 }, { 1, 2 } }), Values(MatrixFunctions.Sqrt(M(new[,] { { 5, 4 }, { 4, 5 } }))));
        // [[4,1],[0,4]]: sqrt(4 + N) = 2 + N/4, since (2 + N/4)^2 = 4 + N (N^2 = 0).
        Assert.Equal(new Rational[,] { { 2, new Rational(1, 4) }, { 0, 2 } }, Values(MatrixFunctions.Sqrt(M(new[,] { { 4, 1 }, { 0, 4 } }))));
        // a semisimple eigenvalue 0 is allowed: sqrt(diag(0, 9)) = diag(0, 3)
        Assert.Equal(R(new[,] { { 0, 0 }, { 0, 3 } }), Values(MatrixFunctions.Sqrt(M(new[,] { { 0, 0 }, { 0, 9 } }))));
    }

    [Fact]
    public void Sqrt_SquaresBackToTheMatrix()
    {
        foreach (var a in new[]
                 {
                     new[,] { { 0, -1 }, { 1, 0 } },                         // +-i: sqrt = (I + A)/sqrt 2
                     new[,] { { 1, -2, 0 }, { 2, 1, 0 }, { 0, 0, 3 } },     // 1 +- 2i, 3
                     new[,] { { 2, 1 }, { 1, 1 } },                         // (3 +- sqrt5)/2
                     new[,] { { 3, 1, 0 }, { 0, 3, 1 }, { 0, 0, 3 } },      // J_3(3)
                 })
        {
            var s = Values(MatrixFunctions.Sqrt(M(a)));
            var s2 = Mul(s, s);
            for (int i = 0; i < a.GetLength(0); i++)
            {
                for (int j = 0; j < a.GetLength(0); j++)
                {
                    Assert.True(Rational.Abs(s2[i, j] - a[i, j]) < Tol, $"({i},{j}): {s2[i, j].ToDouble()} vs {a[i, j]}");
                }
            }
        }
        // principal root of the rotation by 90 degrees is the rotation by 45 degrees: entries +-1/sqrt 2
        var r = Values(MatrixFunctions.Sqrt(M(new[,] { { 0, -1 }, { 1, 0 } })));
        var invSqrt2 = RationalMath.Sqrt(new Rational(1, 2), 40);
        Assert.True(Rational.Abs(r[0, 0] - invSqrt2) < Tol);
        Assert.True(Rational.Abs(r[1, 0] - invSqrt2) < Tol);
        Assert.True(Rational.Abs(r[0, 1] + invSqrt2) < Tol);
    }

    [Fact]
    public void Sqrt_RejectsMatricesWithoutRealPrincipalRoot()
    {
        Assert.Throws<ArgumentException>(() => MatrixFunctions.Sqrt(M(new[,] { { -1, 0 }, { 0, 1 } })));   // negative eigenvalue
        Assert.Throws<ArgumentException>(() => MatrixFunctions.Sqrt(M(new[,] { { 0, 1 }, { 0, 0 } })));    // J_2(0) has no square root
    }

    [Fact]
    public void Power_IntegerAndFractionalExponents()
    {
        // integer exponents agree with repeated multiplication / the inverse: [[2,1],[1,1]]^-1 = [[1,-1],[-1,2]]
        Assert.Equal(R(new[,] { { 1, -1 }, { -1, 2 } }), Values(MatrixFunctions.Power(M(new[,] { { 2, 1 }, { 1, 1 } }), -1)));
        Assert.Equal(R(new[,] { { 8, 12 }, { 0, 8 } }), Values(MatrixFunctions.Power(M(new[,] { { 2, 1 }, { 0, 2 } }), 3)));
        // (A^(1/3))^3 = A for the complex-eigenvalue matrix [[1,-2],[2,1]] (principal cube root)
        var c = Values(MatrixFunctions.Power(M(new[,] { { 1, -2 }, { 2, 1 } }), new Rational(1, 3)));
        var c3 = Mul(Mul(c, c), c);
        Assert.True(Rational.Abs(c3[0, 0] - 1) < Tol && Rational.Abs(c3[0, 1] + 2) < Tol && Rational.Abs(c3[1, 0] - 2) < Tol);
        // J_2(0)^(3/2): f(0) = 0 and f'(0) = 0 are defined, so the result is 0
        Assert.Equal(R(new[,] { { 0, 0 }, { 0, 0 } }), Values(MatrixFunctions.Power(M(new[,] { { 0, 1 }, { 0, 0 } }), new Rational(3, 2))));
    }

    [Fact]
    public void Log_ExactAndClosedFormCases()
    {
        // log(I + N) = N - N^2/2 + ... = N for N^2 = 0
        Assert.Equal(R(new[,] { { 0, 1 }, { 0, 0 } }), Values(MatrixFunctions.Log(M(new[,] { { 1, 1 }, { 0, 1 } }))));

        // [[2,1],[1,2]] = P diag(1, 3) P^T with P = [[1,1],[-1,1]]/sqrt2, so log A = (ln 3 / 2) [[1,1],[1,1]]
        var ln3half = RationalMath.Ln(3, 40) / 2;
        AssertClose(new Rational[,] { { ln3half, ln3half }, { ln3half, ln3half } }, MatrixFunctions.Log(M(new[,] { { 2, 1 }, { 1, 2 } })));

        // the rotation by 90 degrees is e^{(pi/2) J} with J = [[0,-1],[1,0]]
        var halfPi = RationalMath.Pi(40) / 2;
        AssertClose(new Rational[,] { { 0, -halfPi }, { halfPi, 0 } }, MatrixFunctions.Log(M(new[,] { { 0, -1 }, { 1, 0 } })));

        Assert.Throws<ArgumentException>(() => MatrixFunctions.Log(M(new[,] { { -1, 0 }, { 0, 1 } })));
        Assert.Throws<ArgumentException>(() => MatrixFunctions.Log(M(new[,] { { 0, 0 }, { 0, 1 } })));
    }

    [Fact]
    public void Log_InvertsExp()
    {
        // exp(log A) = A: compare e^{log A} by its Taylor series (rounded rational arithmetic) for A with eigenvalues 1 +- i.
        var a = new[,] { { 1, -1 }, { 1, 1 } };
        var l = Values(MatrixFunctions.Log(M(a)));
        var sum = new Rational[,] { { 1, 0 }, { 0, 1 } };
        var term = new Rational[,] { { 1, 0 }, { 0, 1 } };
        for (int k = 1; k <= 60; k++)
        {
            term = Mul(term, l);
            for (int i = 0; i < 2; i++)
            {
                for (int j = 0; j < 2; j++) { term[i, j] = Round(term[i, j] / k); sum[i, j] += term[i, j]; }
            }
        }
        for (int i = 0; i < 2; i++)
        {
            for (int j = 0; j < 2; j++)
            {
                Assert.True(Rational.Abs(sum[i, j] - a[i, j]) < Tol);
            }
        }
    }

    [Fact]
    public void ApproximateEigenvalues_MatchTaylorSeries()
    {
        // lambda^3 = 2 has no root in a field Q(sqrt d, i): the spectral coefficients are exact over Q(2^(1/3)) and evaluated
        // at the approximate roots
        var a = new[,] { { 0, 0, 2 }, { 1, 0, 0 }, { 0, 1, 0 } };
        var t = Expression.Variable("t");
        var half = new Rational(1, 2);
        AssertClose(TaylorTrig(a, half, sine: true), MatrixFunctions.Sin(M(a), t), Ctx.With("t", half));
        AssertClose(TaylorTrig(a, half, sine: false), MatrixFunctions.Cos(M(a), t), Ctx.With("t", half));
        // a defective block with approximate eigenvalue: companion matrix of (lambda^3 - 2)^2 = lambda^6 - 4 lambda^3 + 4
        var d = Companion(-4, 0, 0, 4, 0, 0);
        AssertClose(TaylorTrig(d, new Rational(1, 4), sine: true), MatrixFunctions.Sin(M(d), t), Ctx.With("t", new Rational(1, 4)));
    }

    /// <summary>Companion matrix of $\lambda^n + c_{n-1}\lambda^{n-1} + \dots + c_0$ (arguments $c_0, \dots, c_{n-1}$): ones below the diagonal, last column $-c$.</summary>
    private static int[,] Companion(params int[] c)
    {
        int n = c.Length;
        var a = new int[n, n];
        for (int i = 1; i < n; i++)
        {
            a[i, i - 1] = 1;
        }

        for (int i = 0; i < n; i++)
        {
            a[i, n - 1] = -c[i];
        }

        return a;
    }

    [Fact]
    public void Steps_ReportTaylorCoefficients()
    {
        var solution = Steps.Capture(() => MatrixFunctions.Sqrt(M(new[,] { { 4, 1 }, { 0, 4 } })));
        Assert.NotEmpty(solution.Steps);
    }
}
