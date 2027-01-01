using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control.Tests;

public class ExactSteadyStateTests
{
    private static readonly Rational Tolerance = Rational.Pow(new Rational(1, 10), 25);

    private static Rational Value(Expression e) => e.Evaluate(EvaluationContext.Empty.WithDigits(60));

    private static Matrix Numeric(Expression[,] e)
    {
        var result = new Expression[e.GetLength(0), e.GetLength(1)];
        for (int i = 0; i < e.GetLength(0); i++)
        {
            for (int j = 0; j < e.GetLength(1); j++)
            {
                result[i, j] = Expression.Constant(Value(e[i, j]));
            }
        }

        return new Matrix(result);
    }

    private static Matrix Numeric(Matrix m) => Numeric(Entries(m));

    private static Expression[,] Entries(Matrix m)
    {
        var e = new Expression[m.Rows, m.Columns];
        for (int i = 0; i < m.Rows; i++)
        {
            for (int j = 0; j < m.Columns; j++)
            {
                e[i, j] = m[i, j];
            }
        }

        return e;
    }

    private static Matrix Column(Expression[] v)
    {
        var e = new Expression[v.Length, 1];
        for (int i = 0; i < v.Length; i++)
        {
            e[i, 0] = v[i];
        }

        return Numeric(e);
    }

    // Gaussian elimination on rational entries
    private static Rational Det(Matrix m)
    {
        var a = new Rational[m.Rows, m.Rows];
        for (int i = 0; i < m.Rows; i++)
        {
            for (int j = 0; j < m.Rows; j++)
            {
                a[i, j] = Value(m[i, j]);
            }
        }

        Rational det = 1;
        for (int c = 0; c < m.Rows; c++)
        {
            int p = c;
            while (p < m.Rows && a[p, c].IsZero)
            {
                p++;
            }

            if (p == m.Rows)
            {
                return 0;
            }

            for (int j = 0; j < m.Rows; j++)
            {
                (a[c, j], a[p, j]) = (a[p, j], a[c, j]);
            }

            det *= p == c ? a[c, c] : -a[c, c];
            for (int i = c + 1; i < m.Rows; i++)
            {
                var f = a[i, c] / a[c, c];
                for (int j = c; j < m.Rows; j++)
                {
                    a[i, j] -= f * a[c, j];
                }
            }
        }

        return det;
    }

    private static void Zero(Matrix m)
    {
        for (int i = 0; i < m.Rows; i++)
        {
            for (int j = 0; j < m.Columns; j++)
            {
                Assert.True(Rational.Abs(Value(m[i, j])) < Tolerance, $"residual ({i},{j}) = {Value(m[i, j])}");
            }
        }
    }

    // the discrete Riccati residual A^T P A - A^T P b (r + b^T P b)^-1 b^T P A + Q - P, the gain equation and stability by Jury
    private static void CheckDiscrete(string a, string b, string q, Rational r)
    {
        Matrix am = Matrix.Parse(a), bm = Matrix.Parse(b), qm = Matrix.Parse(q);
        var c = Matrix.Zero(1, am.Rows);
        var system = new StateSpace(am, bm, c);
        var result = Lqr.Discrete(system, qm, r);
        var p = Numeric(result.RiccatiMatrix!);
        var at = am.T;
        var bt = bm.T;
        var rho = r + Value((bt * p * bm)[0, 0]);
        var k = Numeric(new Matrix(new[,] { { result.K[0] } }));
        if (result.K.Length > 1)
        {
            k = Column([.. result.K]).T;
        }

        var btpa = bt * p * am;
        for (int j = 0; j < am.Rows; j++)
        {
            Assert.True(Rational.Abs(rho * Value(k[0, j]) - Value(btpa[0, j])) < Tolerance);
        }

        Zero(at * p * am - at * p * bm * k + qm - p);
        var phi = AxiomSharp.Core.Algebra.Polynomial.Of([.. result.ClosedLoopPolynomial.Reverse().Select(Value)]);
        Assert.True(SignalProcessing.Jury.Analyze(phi).IsStable);
        // phi is the characteristic polynomial of A - bK
        var closed = am - bm * k;
        var z = new Rational(7, 3);
        Assert.True(Rational.Abs((Det(Matrix.Identity(am.Rows) * Expression.Constant(z) - closed)) - phi.Evaluate(z)) < Tolerance);

        // the numeric digits solver agrees
        var digits = Lqr.Discrete(system, qm, new Matrix(new Expression[,] { { Expression.Constant(r) } }), 40);
        Zero(p - digits.P);
    }

    [Theory]
    [InlineData("[[1]]", "[[1]]", "[[1]]", 1)]
    [InlineData("[[1, 1], [0, 1]]", "[[0], [1]]", "[[1, 0], [0, 1]]", 1)]     // double integrator, A has eigenvalue 1
    [InlineData("[[0, 1], [-1, 0]]", "[[0], [1]]", "[[1, 0], [0, 0]]", 2)]    // poles on the circle
    [InlineData("[[2, 1], [0, 3]]", "[[0], [1]]", "[[1, 0], [0, 1]]", 1)]
    [InlineData("[[0, 1], [0, 0]]", "[[0], [1]]", "[[0, 0], [0, 0]]", 1)]     // deadbeat with Q = 0
    [InlineData("[[1, 1, 0], [0, 1, 1], [0, 0, 1]]", "[[0], [0], [1]]", "[[1, 0, 0], [0, 0, 0], [0, 0, 0]]", 1)]
    [InlineData("[[0, 1, 0, 0], [0, 0, 1, 0], [0, 0, 0, 1], [0, 0, 0, 2]]", "[[0], [0], [0], [1]]", "[[1, 0, 0, 0], [0, 0, 0, 0], [0, 0, 0, 0], [0, 0, 0, 0]]", 1)]
    public void TheDiscreteClosedFormSolvesTheRiccatiEquation(string a, string b, string q, int r) => CheckDiscrete(a, b, q, r);

    [Fact]
    public void TheScalarDiscreteSolutionIsTheGoldenRatio()
    {
        var result = Lqr.Discrete(new StateSpace(Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]")), Matrix.Parse("[[1]]"), 1);
        // p^2 - p - 1 = 0
        Assert.True(Rational.Abs(Value(result.RiccatiMatrix![0, 0]) - (1 + RationalMath.Sqrt(5, 60)) / 2) < Tolerance);
    }

    [Fact]
    public void ARootOnTheUnitCircleHasNoSolution()
    {
        var system = new StateSpace(Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]"), Matrix.Parse("[[1]]"));
        Assert.Throws<InvalidOperationException>(() => Lqr.Discrete(system, Matrix.Parse("[[0]]"), 1));
    }

    [Fact]
    public void TheContinuousFilterOfTheDoubleIntegrator()
    {
        Matrix a = Matrix.Parse("[[0, 1], [0, 0]]"), c = Matrix.Parse("[[1, 0]]"), q = Matrix.Parse("[[0, 0], [0, 1]]");
        var filter = KalmanFilter.Continuous(new StateSpace(a, Matrix.Parse("[[0], [1]]"), c), q, 1);
        // position measurement, acceleration noise: L = (sqrt 2, 1)
        Assert.True(Rational.Abs(Value(filter.Gain[0]) - RationalMath.Sqrt(2, 60)) < Tolerance);
        Assert.True(Rational.Abs(Value(filter.Gain[1]) - 1) < Tolerance);
        var p = Numeric(filter.Covariance);
        Zero(a * p + p * a.T - p * c.T * c * p + q);
        var error = a - Column([.. filter.Gain]) * c;
        Assert.True(Value(error[0, 0] + error[1, 1]) < 0);
        Assert.True(Det(error) > 0);
    }

    [Fact]
    public void TheDiscreteFilterSolvesTheDualEquationAndAgreesWithTheDigitsFilter()
    {
        Matrix a = Matrix.Parse("[[1, 1], [0, 1]]"), c = Matrix.Parse("[[1, 0]]"), q = Matrix.Parse("[[1, 0], [0, 1]]");
        var filter = KalmanFilter.Discrete(new StateSpace(a, Matrix.Parse("[[0], [1]]"), c), q, 2);
        var p = Numeric(filter.Covariance);
        var s = 2 + Value(p[0, 0]);
        var pct = p * c.T;
        Zero(a * p * a.T - a * pct * pct.T * a.T * Expression.Constant(1 / s) + q - p);
        var gain = Column([.. filter.Gain]);
        for (int i = 0; i < 2; i++)
        {
            Assert.True(Rational.Abs(Value(gain[i, 0]) * s - Value(pct[i, 0])) < Tolerance);
        }

        var (m, prior) = RationalKalmanFilter.SteadyState(
            new Rational[,] { { 1, 1 }, { 0, 1 } }, new Rational[,] { { 1, 0 } }, new Rational[,] { { 1, 0 }, { 0, 1 } }, new Rational[,] { { 2 } }, 30);
        Assert.True(Rational.Abs(m[1, 0] - Value(gain[1, 0])) < Tolerance);
        Assert.True(Rational.Abs(prior[1, 1] - Value(p[1, 1])) < Tolerance);
    }

    [Fact]
    public void TheRationalContinuousFilterIsExact()
    {
        // two decoupled states, each 2 a p - p^2 + q = 0 with a = 0, q = 1: P = I, L = I
        var system = new StateSpace(Matrix.Zero(2, 2), Matrix.Identity(2), Matrix.Identity(2));
        var filter = KalmanFilter.ContinuousRational(system, Matrix.Identity(2), Matrix.Identity(2))!;
        Assert.Equal(Matrix.Identity(2), filter.Covariance);
        Assert.Equal(Matrix.Identity(2), filter.Gain);
    }

    [Fact]
    public void AnUnobservableModelIsRejected() =>
        Assert.Throws<InvalidOperationException>(() => KalmanFilter.Continuous(
            new StateSpace(Matrix.Identity(2), Matrix.Parse("[[1], [1]]"), Matrix.Parse("[[1, 0]]")), Matrix.Identity(2), 1));
}
