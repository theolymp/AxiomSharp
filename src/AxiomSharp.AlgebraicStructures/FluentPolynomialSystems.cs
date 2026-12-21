using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.AlgebraicStructures;

/// <summary>
/// Polynomial systems written with ordinary expressions: <c>(x * x + y * y - 5, x * y - 2).Solve(x, y)</c> solves
/// $x^2 + y^2 - 5 = 0$, $xy - 2 = 0$. Short form of <see cref="PolynomialIdeal.Solve"/>.
/// </summary>
public static class FluentPolynomialSystems
{
    extension((Expression, Expression) system)
    {
        /// <summary>All complex solutions of the two equations $f_i = 0$ (see <see cref="PolynomialIdeal.Solve"/>).</summary>
        /// <exception cref="ArgumentException">An equation is not a polynomial with rational coefficients in the variables.</exception>
        /// <exception cref="InvalidOperationException">There are infinitely many solutions.</exception>
        public PolynomialSystemSolution Solve(params VariableList variables)
            => new[] { system.Item1, system.Item2 }.Solve(variables);
    }

    extension((Expression, Expression, Expression) system)
    {
        /// <summary>All complex solutions of the three equations $f_i = 0$ (see <see cref="PolynomialIdeal.Solve"/>).</summary>
        /// <exception cref="ArgumentException">An equation is not a polynomial with rational coefficients in the variables.</exception>
        /// <exception cref="InvalidOperationException">There are infinitely many solutions.</exception>
        public PolynomialSystemSolution Solve(params VariableList variables)
            => new[] { system.Item1, system.Item2, system.Item3 }.Solve(variables);
    }

    extension(Expression[] system)
    {
        /// <summary>All complex solutions of the equations $f_i = 0$ (see <see cref="PolynomialIdeal.Solve"/>).</summary>
        /// <exception cref="ArgumentException">An equation is not a polynomial with rational coefficients in the variables.</exception>
        /// <exception cref="InvalidOperationException">There are infinitely many solutions.</exception>
        public PolynomialSystemSolution Solve(params VariableList variables)
        {
            var ring = new MultivariatePolynomialRing(variables);
            return new PolynomialIdeal(ring, [.. system.Select(f => ring.FromExpression(f))]).Solve();
        }
    }
}
