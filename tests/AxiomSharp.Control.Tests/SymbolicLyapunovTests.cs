using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control.Tests;

public class SymbolicLyapunovTests
{
    private static readonly Dictionary<string, Rational> Values = new() { ["a"] = new Rational(1, 3), ["b"] = new Rational(2, 7), ["k"] = new Rational(5, 4) };

    // "a, 1; 0, b"
    private static Matrix M(string text)
    {
        var rows = text.Split(';').Select(r => r.Split(',').Select(v => Expression.Parse(v)).ToArray()).ToArray();
        var e = new Expression[rows.Length, rows[0].Length];
        for (int i = 0; i < rows.Length; i++)
        {
            for (int j = 0; j < rows[0].Length; j++)
            {
                e[i, j] = rows[i][j];
            }
        }

        return new Matrix(e);
    }

    private static Matrix At(Matrix m)
    {
        var e = new Expression[m.Rows, m.Columns];
        for (int i = 0; i < m.Rows; i++)
        {
            for (int j = 0; j < m.Columns; j++)
            {
                e[i, j] = Expression.Constant(m[i, j].Evaluate(Values));
            }
        }

        return new Matrix(e);
    }

    [Theory]
    [InlineData("0, 1; -k, -a", "0, 0; 0, 1", false)]
    [InlineData("-1, a, 0; 0, -2, b; k, 0, -3", "1, 0, 0; 0, b, 0; 0, 0, 1", false)]
    [InlineData("a, 1; 0, b", "1, 0; 0, 1", true)]
    [InlineData("0, 1, 0; 0, 0, 1; a, b, 0", "0, 0, 0; 0, 0, 0; 0, 0, k", true)]
    public void TheSymbolicSolutionAgreesWithTheRationalOne(string a, string q, bool discrete)
    {
        Matrix am = M(a), qm = M(q);
        var result = discrete ? Lyapunov.DiscreteSymbolic(am, qm) : Lyapunov.ContinuousSymbolic(am, qm);
        var expected = discrete ? Lyapunov.Discrete(At(am), At(qm)) : Lyapunov.Continuous(At(am), At(qm));
        Assert.Equal(expected, At(result.Solution));
        Assert.True(result.Uniqueness.Holds(Values));
    }

    [Fact]
    public void TheSecondOrderNormAndItsConditions()
    {
        // 1/(s^2 + a s + k): squared norm 1/(2 a k), stable for a > 0 and k > 0
        var system = new StateSpace(M("0, 1; -k, -a"), M("0; 1"), M("1, 0"));
        var result = system.H2NormSquaredSymbolic();
        Assert.Equal(1 / (2 * Values["a"] * Values["k"]), result.Value.Evaluate(Values));
        Assert.True(result.Stability.Holds(Values));
        Assert.False(result.Stability.Holds(new Dictionary<string, Rational> { ["a"] = -1, ["k"] = -1 }));
    }

    [Fact]
    public void TheDiscreteNormUsesTheJuryCondition()
    {
        var system = new DiscreteStateSpace(M("a"), M("1"), M("1"), M("2"), 1);
        var result = system.H2NormSquaredSymbolic();
        Assert.Equal(1 / (1 - Values["a"] * Values["a"]) + 4, result.Value.Evaluate(Values));
        foreach (var (value, stable) in new[] { (new Rational(1, 2), true), (new Rational(-9, 10), true), (new Rational(1), false), (new Rational(-1), false), (new Rational(3), false), (new Rational(-3), false) })
        {
            Assert.Equal(stable, result.Stability.Holds(new Dictionary<string, Rational> { ["a"] = value }));
        }
    }

    [Fact]
    public void AnIdenticallySingularEquationIsRejected() =>
        Assert.Throws<InvalidOperationException>(() => Lyapunov.ContinuousSymbolic(M("0, a; 0, 0"), Matrix.Identity(2)));
}
