using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.LinearAlgebra.Tests;

/// <summary>Rank and solvability case analysis in one parameter, Berkowitz determinants, user-defined matrix functions.</summary>
public class ParametricAndSymbolicTests
{
    private static readonly Expression T = Expression.Variable("t");
    private static Expression C(int n) => Expression.Constant(new Rational(n));

    private static string Cond(RankCase c) => c.Condition is null ? "otherwise" : string.Join(",", c.Condition.Factor.Coefficients);

    [Fact]
    public void RankCases_TwoByTwo()
    {
        // det [[1, t], [t, 1]] = 1 - t^2: rank 1 for t = 1 and t = -1, rank 2 otherwise
        var cases = ParametricLinearSystems.RankCases(new Matrix(new[,] { { C(1), T }, { T, C(1) } }), T);
        Assert.Equal(3, cases.Length);
        Assert.Equal(2, cases[^1].Rank);
        Assert.Null(cases[^1].Condition);
        Assert.Equal(["-1,1", "1,1"], cases.Take(2).Select(Cond).Order());
        Assert.All(cases.Take(2), c => Assert.Equal(1, c.Rank));
    }

    [Fact]
    public void RankCases_ThreeByThree()
    {
        // det [[t,1,1],[1,t,1],[1,1,t]] = (t - 1)^2 (t + 2): t = 1 gives the all-ones matrix (rank 1), t = -2 rank 2
        var a = new Matrix(new[,] { { T, C(1), C(1) }, { C(1), T, C(1) }, { C(1), C(1), T } });
        var cases = ParametricLinearSystems.RankCases(a, T);
        Assert.Equal(1, cases.Single(c => Cond(c) == "-1,1").Rank);
        Assert.Equal(2, cases.Single(c => Cond(c) == "2,1").Rank);
        Assert.Equal(3, cases.Single(c => c.Condition is null).Rank);
        Assert.Equal(3, cases.Length);
    }

    [Fact]
    public void RankCases_IrrationalParameterValue()
    {
        // det [[t, 2], [1, t]] = t^2 - 2: at t = +-sqrt 2 the rank is 1 (decided over Q(sqrt 2))
        var cases = ParametricLinearSystems.RankCases(new Matrix(new[,] { { T, C(2) }, { C(1), T } }), T);
        Assert.Equal(2, cases.Length);
        Assert.Equal("-2,0,1", Cond(cases[0]));
        Assert.Equal(1, cases[0].Rank);
    }

    [Fact]
    public void SolveCases_KroneckerCapelli()
    {
        // x + y = 1, x + t y = c: det = t - 1. For t = 1: consistent iff c = 1
        var a = new Matrix(new[,] { { C(1), C(1) }, { C(1), T } });
        var same = ParametricLinearSystems.SolveCases(a, new Vector([C(1), C(1)]), T);
        Assert.Equal(LinearSystemKind.Infinite, same.Single(c => c.Condition is not null).Kind);
        Assert.Equal(LinearSystemKind.Unique, same.Single(c => c.Condition is null).Kind);
        var other = ParametricLinearSystems.SolveCases(a, new Vector([C(1), C(2)]), T);
        Assert.Equal(LinearSystemKind.Inconsistent, other.Single(c => c.Condition is not null).Kind);
        // a right-hand side depending on t: x + y = 1, x + t y = t^2 is consistent at t = 1 as well (t^2 = 1)
        var dep = ParametricLinearSystems.SolveCases(a, new Vector([C(1), T * T]), T);
        Assert.Equal(LinearSystemKind.Infinite, dep.Single(c => c.Condition is not null).Kind);
    }

    [Fact]
    public void RankCases_RejectsNonPolynomialEntries()
        => Assert.Throws<ArgumentException>(() => ParametricLinearSystems.RankCases(new Matrix(new[,] { { Expression.Sin(T) } }), T));

    [Fact]
    public void Berkowitz_CharacteristicPolynomial_OfSymbolicMatrix()
    {
        // [[a, b], [c, d]]: lambda^2 - (a + d) lambda + (a d - b c)
        Expression a = Expression.Variable("a"), b = Expression.Variable("b"), c = Expression.Variable("c"), d = Expression.Variable("d");
        var p = Berkowitz.CharacteristicCoefficients(new Matrix(new[,] { { a, b }, { c, d } }));
        var at = new Dictionary<string, Rational> { ["a"] = 2, ["b"] = 3, ["c"] = 5, ["d"] = 7 };
        Assert.Equal(new Rational(2 * 7 - 3 * 5), p[0].Evaluate(at));
        Assert.Equal(new Rational(-9), p[1].Evaluate(at));
        Assert.Equal(Rational.One, p[2].Evaluate(at));
        // a symbolic 3x3 now has a characteristic polynomial: [[x, 1, 0], [0, x, 1], [1, 0, x]] -> (lambda - x)^3 - 1
        var x = Expression.Variable("x");
        var chi = Decompositions.CharacteristicPolynomial(new Matrix(new[,] { { x, C(1), C(0) }, { C(0), x, C(1) }, { C(1), C(0), x } }));
        var v = chi.Evaluate(("lambda", 5), ("x", 2));
        Assert.Equal(new Rational(26), v);   // (5 - 2)^3 - 1
    }

    [Fact]
    public void Berkowitz_Determinant_OfVandermonde()
    {
        // det V(x_1..x_5) = prod_{i<j} (x_j - x_i)
        var xs = Enumerable.Range(1, 5).Select(i => Expression.Variable($"x{i}")).ToArray();
        var v = new Expression[5, 5];
        for (int i = 0; i < 5; i++)
        {
            for (int j = 0; j < 5; j++)
            {
                v[i, j] = j == 0 ? C(1) : j == 1 ? xs[i] : Expression.Pow(xs[i], C(j));
            }
        }

        var det = new Matrix(v).Determinant;   // 5 x 5: Berkowitz
        Rational[] values = [2, -1, new Rational(1, 2), 3, 5];
        var bind = Enumerable.Range(0, 5).ToDictionary(i => $"x{i + 1}", i => values[i]);
        var expected = Rational.One;
        for (int i = 0; i < 5; i++)
        {
            for (int j = i + 1; j < 5; j++)
            {
                expected *= values[j] - values[i];
            }
        }

        Assert.Equal(expected, det.Evaluate(bind));
    }

    [Fact]
    public void Berkowitz_SixBySix_MatchesRationalElimination()
    {
        // entries (i + 1) x + j y^(i mod 2) + [i == j]: compare with elimination on the evaluated rational matrix
        Expression x = Expression.Variable("x"), y = Expression.Variable("y");
        var e = new Expression[6, 6];
        var r = new Expression[6, 6];
        Rational xv = new(2, 3), yv = -5;
        for (int i = 0; i < 6; i++)
        {
            for (int j = 0; j < 6; j++)
            {
                e[i, j] = C(i + 1) * x + C(j) * Expression.Pow(y, C(i % 2)) + C(i == j ? 1 : 0) + C((i * j) % 4);
                r[i, j] = Expression.Constant((i + 1) * xv + j * (i % 2 == 1 ? yv : Rational.One) + (i == j ? 1 : 0) + (i * j) % 4);
            }
        }

        var det = Berkowitz.Determinant(new Matrix(e)).Evaluate(("x", xv), ("y", yv));
        Assert.Equal(LinearSystems.Determinant(new Matrix(r)).Evaluate(EvaluationContext.Empty), det);
    }

    [Fact]
    public void Apply_UserFunction_OnAJordanBlock()
    {
        // f(x) = 1/(1 + x) on [[2, 1], [0, 2]]: f(A) = [[f(2), f'(2)], [0, f(2)]] = [[1/3, -1/9], [0, 1/3]] = (I + A)^{-1}
        var a = new Matrix(new[,] { { C(2), C(1) }, { C(0), C(2) } });
        var fa = MatrixFunctions.Apply(a, (l, k) =>
        {
            // f^(k)(x) = (-1)^k k! / (1 + x)^(k+1)
            var kf = Enumerable.Range(1, k).Aggregate(1, (p, q) => p * q);
            return Expression.Constant(new Rational(k % 2 == 0 ? kf : -kf) / Rational.Pow(1 + l.A, k + 1));
        }, "(I + A)^{-1}");
        Assert.Equal(new Rational(1, 3), fa[0, 0].Evaluate(EvaluationContext.Empty));
        Assert.Equal(new Rational(-1, 9), fa[0, 1].Evaluate(EvaluationContext.Empty));
        Assert.Equal(Rational.Zero, fa[1, 0].Evaluate(EvaluationContext.Empty));
        Assert.Equal(new Rational(1, 3), fa[1, 1].Evaluate(EvaluationContext.Empty));
    }

    [Fact]
    public void ApplyComplex_ExponentialOfARotationGenerator()
    {
        // e^{[[0, -1], [1, 0]]} = [[cos 1, -sin 1], [sin 1, cos 1]]; e^{a + ib} = e^a (cos b + i sin b)
        var a = new Matrix(new[,] { { C(0), C(-1) }, { C(1), C(0) } });
        var fa = MatrixFunctions.ApplyComplex(a, (z, _) =>
        {
            var ea = Expression.Exp(z.RealExpression());
            return (ea * Expression.Cos(z.ImaginaryExpression()), ea * Expression.Sin(z.ImaginaryExpression()));
        }, "e^A");
        var tol = new Rational(1, BigInteger.Pow(10, 25));
        Assert.True(Rational.Abs(fa[0, 0].Evaluate(EvaluationContext.Empty) - RationalMath.Cos(1)) < tol);
        Assert.True(Rational.Abs(fa[1, 0].Evaluate(EvaluationContext.Empty) - RationalMath.Sin(1)) < tol);
        Assert.True(Rational.Abs(fa[0, 1].Evaluate(EvaluationContext.Empty) + RationalMath.Sin(1)) < tol);
        Assert.Throws<NotSupportedException>(() => MatrixFunctions.Apply(a, (_, _) => C(1)));
    }
}

/// <summary>Closed-form eigenvalues of symbolic 3x3 matrices (Cardano and trigonometric form).</summary>
public class SymbolicCubicEigenvalueTests
{
    private static readonly Expression A = Expression.Variable("a");
    private static readonly Expression B = Expression.Variable("b");
    private static Expression C(int n) => Expression.Constant(new Rational(n));
    private static readonly Rational Tol = Rational.Pow(10, -20);

    [Fact]
    public void SymmetricTridiagonalIsFactoredOverTheParameter()
    {
        // [[a,1,0],[1,a,1],[0,1,a]] = aI + T, T has eigenvalues 0, ±sqrt2 (char. polynomial mu^3 - 2 mu): a - sqrt2, a, a + sqrt2
        var m = new Matrix(new[,] { { A, C(1), C(0) }, { C(1), A, C(1) }, { C(0), C(1), A } });
        var cubic = Decompositions.SymbolicCubicEigenvalues(m);
        Assert.True(cubic.IsSymmetric);
        var at = new Dictionary<string, Rational> { ["a"] = 3 };
        Assert.Equal(new Rational(-2), cubic.P.Evaluate(at));   // p = -2, q = 0 for every a
        Assert.Equal(Rational.Zero, cubic.Q.Evaluate(at));
        var values = Decompositions.Eigenvalues(m).Eigenvalues;
        // lambda = a makes the characteristic polynomial vanish identically, so it is factored: a, a - sqrt2, a + sqrt2 without cosines
        Assert.Equal(3, cubic.Factored.Length);
        Assert.DoesNotContain("cos", string.Concat(values.Elements.Select(e => e.ToString())));
        var numeric = Enumerable.Range(0, 3).Select(k => values[k].Evaluate(at)).Order().ToList();
        var s2 = RationalMath.Sqrt(2, 40);
        Assert.True(Rational.Abs(numeric[0] - (3 - s2)) < Tol);
        Assert.True(Rational.Abs(numeric[1] - 3) < Tol);
        Assert.True(Rational.Abs(numeric[2] - (3 + s2)) < Tol);
    }

    [Fact]
    public void CardanoFormForOneRealEigenvalue()
    {
        // [[a, b, 0], [0, a, 1], [1, 0, a]]: det(lambda I - A) = (lambda - a)^3 - b, so the real eigenvalue is a + cbrt(b)
        var m = new Matrix(new[,] { { A, B, C(0) }, { C(0), A, C(1) }, { C(1), C(0), A } });
        var cubic = Decompositions.SymbolicCubicEigenvalues(m);
        Assert.False(cubic.IsSymmetric);
        var at = new Dictionary<string, Rational> { ["a"] = 1, ["b"] = 2 };
        Assert.Equal(new Rational(1), cubic.Discriminant.Evaluate(at));   // p = 0, q = -b: Delta = b^2/4 = 1
        var eig = Decompositions.Eigenvalues(m);
        var real = eig.Eigenvalues[0].Evaluate(at);
        var cbrt2 = RationalMath.Root(2, 3, 40);
        Assert.True(Rational.Abs(real - (1 + cbrt2)) < Tol);
        Assert.Contains("i", eig.Eigenvalues[1].GetVariables());
        // eigenvector of the real eigenvalue: (A - lambda I) v = 0 at the point
        var v = Enumerable.Range(0, 3).Select(r => eig.Eigenvectors[r, 0].Evaluate(at)).ToArray();
        Assert.Contains(v, x => Rational.Abs(x) > new Rational(1, 10));
        var mm = new Rational[,] { { 1, 2, 0 }, { 0, 1, 1 }, { 1, 0, 1 } };
        for (int r = 0; r < 3; r++)
        {
            var sum = Rational.Zero;
            for (int c = 0; c < 3; c++)
            {
                sum += (mm[r, c] - (r == c ? real : Rational.Zero)) * v[c];
            }

            Assert.True(Rational.Abs(sum) < Tol);
        }
        // the complex pair a - cbrt(b)/2 ± i (sqrt3/2) cbrt(b): real part at i = 0
        var sigma = eig.Eigenvalues[1].Substitute("i", C(0)).Evaluate(at);
        Assert.True(Rational.Abs(sigma - (1 - cbrt2 / 2)) < Tol);
    }
}
