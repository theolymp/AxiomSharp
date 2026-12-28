using AxiomSharp.AlgebraicStructures;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

public sealed partial class StateSpace
{
    /// <summary>
    /// $\|G\|_2^2 = \operatorname{tr}(CPC^T)$ with $AP + PA^T + BB^T = 0$ for matrices with letters, up to 4 states, with the Hurwitz condition of
    /// $\det(sI-A)$. For $\dot x = -kx + u$, $y = x$: $1/(2k)$ where $k &gt; 0$.
    /// </summary>
    /// <exception cref="ArgumentException">More than 4 states or an entry that is not a polynomial.</exception>
    /// <exception cref="InvalidOperationException">$D$ is not zero (the norm is infinite), or $A$ is singular in the Lyapunov sense for all values.</exception>
    /// <exception cref="NotSupportedException">An entry of the elimination exceeds 1000 terms (too many independent letters).</exception>
    public SymbolicH2Result H2NormSquaredSymbolic() => Lyapunov.H2NormSquared(A, B, C, D, discrete: false);
}

public sealed partial class DiscreteStateSpace
{
    /// <summary>
    /// $\|G\|_2^2 = \operatorname{tr}(CPC^T + DD^T)$ with $APA^T - P + BB^T = 0$ for matrices with letters, up to 4 states, with the Jury condition
    /// (all eigenvalues in the unit circle). For $x_{k+1} = ax_k + u_k$, $y = x$: $1/(1-a^2)$ where $|a| &lt; 1$.
    /// </summary>
    /// <exception cref="ArgumentException">More than 4 states or an entry that is not a polynomial.</exception>
    /// <exception cref="InvalidOperationException">The Lyapunov equation has no unique solution for any values.</exception>
    /// <exception cref="NotSupportedException">An entry of the elimination exceeds 1000 terms (too many independent letters).</exception>
    public SymbolicH2Result H2NormSquaredSymbolic() => Lyapunov.H2NormSquared(A, B, C, D, discrete: true);
}

public static partial class Lyapunov
{
    internal static SymbolicH2Result H2NormSquared(Matrix a, Matrix b, Matrix c, Matrix d, bool discrete)
    {
        int n = a.Rows;
        if (n > SymbolicLimit)
        {
            throw new ArgumentException($"The symbolic norm is for up to {SymbolicLimit} states.");
        }

        var ring = Ring(a, b, c, d);
        var am = Polynomials(ring, a, "A");
        var bm = Polynomials(ring, b, "B");
        var cm = Polynomials(ring, c, "C");
        var dm = Polynomials(ring, d, "D");
        if (!discrete && dm.Cast<MultivariatePolynomial<Rational>>().Any(p => !p.IsZero))
        {
            throw new InvalidOperationException("D is not zero: the H2 norm is infinite wherever D does not vanish.");
        }

        var zero = ring.One - ring.One;
        var w = new MultivariatePolynomial<Rational>[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                w[i, j] = zero;
                for (int k = 0; k < bm.GetLength(1); k++)
                {
                    w[i, j] += bm[i, k] * bm[j, k];
                }
            }
        }

        var (p, det) = Solve(ring, am, w, discrete);
        var value = zero;
        for (int o = 0; o < cm.GetLength(0); o++)
        {
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    value += cm[o, i] * p[i, j] * cm[o, j];
                }
            }

            for (int k = 0; discrete && k < dm.GetLength(1); k++)
            {
                value += dm[o, k] * dm[o, k] * det;
            }
        }

        return new SymbolicH2Result(Fraction(value, det), Stability(ring, CharacteristicPolynomial(ring, am), discrete));
    }

    private static Condition Stability(MultivariatePolynomialRing ring, MultivariatePolynomial<Rational>[] phi, bool discrete)
    {
        int n = phi.Length - 1;
        var coefficients = phi;
        if (discrete)
        {
            // p_s(s) = (1-s)^n p((1+s)/(1-s)) maps the unit disk to the left half plane
            var zero = ring.One - ring.One;
            coefficients = new MultivariatePolynomial<Rational>[n + 1];
            Array.Fill(coefficients, zero);
            for (int k = 0; k <= n; k++)
            {
                Rational[] term = [1];
                for (int i = 0; i < n; i++)
                {
                    var sign = i < k ? Rational.One : Rational.NegativeOne;
                    var next = new Rational[term.Length + 1];
                    for (int j = 0; j < term.Length; j++)
                    {
                        next[j] += term[j];
                        next[j + 1] += sign * term[j];
                    }

                    term = next;
                }

                for (int j = 0; j <= n; j++)
                {
                    coefficients[j] += phi[k] * term[j];
                }
            }

            // the leading coefficient is (-1)^n p(-1): when it vanishes identically, -1 is always a root
            if (coefficients[n].IsZero)
            {
                return Condition.False;
            }
        }

        var names = ring.Variables;
        var variable = "s";
        while (names.Contains(variable))
        {
            variable += "_";
        }

        var s = Expression.Variable(variable);
        Expression polynomial = Expression.Constant(Rational.Zero);
        for (int k = 0; k <= n; k++)
        {
            if (!coefficients[k].IsZero)
            {
                polynomial += coefficients[k].ToExpression() * Expression.Pow(s, Expression.Constant(new Rational(k)));
            }
        }

        return Routh.StabilityConditions(polynomial, s).Condition;
    }
}
