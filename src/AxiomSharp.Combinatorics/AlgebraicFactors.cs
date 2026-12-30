using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Poly = AxiomSharp.Core.Algebra.Polynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Combinatorics;

/// <summary>
/// Products over an irreducible factor $p$ of degree at least 2 whose roots $\alpha$ have no elementary form:
/// $\prod_{k=m}^{n}\lvert p(k)\rvert = \exp\sum_{p(\alpha)=0}\bigl(\ln\Gamma(n+1-\alpha)-\ln\Gamma(m-\alpha)\bigr)$ for monic $p$.
/// The roots are irrational, so no gamma value has a pole.
/// </summary>
internal static class AlgebraicFactors
{
    internal const int LargestDegree = 16;
    private const int MaxSignRange = 100_000;

    /// <summary>
    /// The sign of $\prod p(k)$ over all $k \ge$ <paramref name="from"/> and the last $k$ with $p(k) \lt 0$
    /// (<paramref name="from"/> - 1 if there is none); <c>false</c> if the root bound is too far away.
    /// </summary>
    internal static bool TrySign(Poly p, int from, out int sign, out int last)
    {
        (sign, last) = (1, from - 1);
        // Cauchy: every root has |α| < 1 + max |a_i / a_d|
        var bound = Rational.One;
        for (int i = 0; i < p.Degree; i++)
        {
            var size = Rational.One + Rational.Abs(p[i] / p[p.Degree]);
            bound = size > bound ? size : bound;
        }

        if (p.Degree > LargestDegree || bound - from > MaxSignRange)
        {
            return false;
        }

        for (var k = from; k <= bound; k++)
        {
            if ((p.Evaluate(k) / p[p.Degree]).IsNegative)
            {
                (sign, last) = (-sign, k);
            }
        }

        return true;
    }

    /// <summary>$\sum_{p(\alpha)=0}\ln\Gamma(x - \alpha)$.</summary>
    internal static Expression LogGammaSum(Poly p, Expression x) =>
        new RootSumExpression(p.Coefficients, root => new FunctionExpression(KnownFunctions.LnGamma, (x - root).Simplify()));
}
