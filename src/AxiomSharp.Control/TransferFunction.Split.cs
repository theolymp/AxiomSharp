using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Control;

public sealed partial class TransferFunction
{
    /// <summary>
    /// Splits $G = G_s + G_r$ exactly (partial fractions): $G_s$ has all poles in the open left half-plane and keeps the direct feedthrough,
    /// $G_r$ is strictly proper and has the other poles (integrators, unstable poles). The denominator is factored over $\mathbb{Q}$;
    /// an irreducible factor with any root outside the open left half-plane goes to $G_r$ as a whole.
    /// </summary>
    /// <returns>The two parts; <c>NotStable</c> is zero for a stable model.</returns>
    /// <exception cref="InvalidOperationException">The transfer function is improper.</exception>
    public (TransferFunction Stable, TransferFunction NotStable) AdditiveDecomposition()
    {
        RequireProper();
        var parts = Split(this, static f => new TransferFunction(Polynomial.Of(Rational.One), f).IsStable);
        if (!parts.NotStable.Numerator.IsZero)
        {
            Steps.AddFormula("Part with all poles in the open left half-plane", parts.Stable.ToLatex());
            Steps.AddFormula("Part with the other poles, kept exactly", parts.NotStable.ToLatex());
        }

        return parts;
    }

    // g proper; the part whose denominator factors pass the test keeps the feedthrough
    internal static (TransferFunction Stable, TransferFunction NotStable) Split(TransferFunction g, Func<Polynomial<Rational>, bool> stable)
    {
        var (good, bad) = FactorSplit(g.Denominator, stable);
        if (bad.Degree == 0)
        {
            return (g, Gain(Rational.Zero));
        }

        // N - c D = A bad + B good with deg B < deg bad
        var feedthrough = g.Numerator.Degree == g.Order ? g.Numerator[g.Order] : Rational.Zero;
        var rest = g.Numerator - g.Denominator.Scale(feedthrough);
        var (_, x, y) = Euclid.ExtendedGcd(bad, good);
        var a = rest * x % good;
        var b = rest * y % bad;
        return (Gain(feedthrough) + new TransferFunction(a, good), new TransferFunction(b, bad));
    }

    // p = good * bad for a monic p, good collecting the irreducible factors that pass the test
    internal static (Polynomial<Rational> Good, Polynomial<Rational> Bad) FactorSplit(Polynomial<Rational> p, Func<Polynomial<Rational>, bool> stable)
    {
        var good = Polynomial.Of(Rational.One);
        var bad = Polynomial.Of(Rational.One);
        if (p.Degree > 0)
        {
            foreach (var f in PolynomialRoots.Factor(p.Coefficients).Factors)
            {
                var factor = f.Factor.MakeMonic();
                if (stable(factor))
                {
                    good *= factor.Pow(f.Multiplicity);
                }
                else
                {
                    bad *= factor.Pow(f.Multiplicity);
                }
            }
        }

        return (good, bad);
    }
}
