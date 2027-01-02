using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;
using System.Numerics;

namespace AxiomSharp.AlgebraicStructures;

/// <summary>Factorisation over $\mathbb{Z}$ by modular factorisation, Hensel lifting and factor recombination.</summary>
public static partial class RationalPolynomials
{
    // Integer polynomials are BigInteger arrays, constant term first, without trailing zeros.

    /// <summary>
    /// Berlekamp–Zassenhaus–Hensel factorisation of a monic square-free polynomial $f \in \mathbb{Q}[x]$ of degree $\ge 2$
    /// into monic irreducible factors over $\mathbb{Q}$.
    /// </summary>
    /// <param name="ring">$\mathbb{Q}[x]$.</param>
    /// <param name="f">Monic, square-free, degree $\ge 2$.</param>
    /// <param name="maxCandidates">Maximal number of recombination candidates (products of modular factors) tested.</param>
    /// <param name="complete">Set to <c>false</c> if the candidate limit was reached.</param>
    private static List<Polynomial<Rational>> Zassenhaus(PolynomialRing<Rational> ring, Polynomial<Rational> f, int maxCandidates, ref bool complete)
    {
        // f -> primitive integer F0 with leading coefficient c > 0 -> monic F(x) = c^(n-1) F0(x / c)
        var f0 = PrimitiveIntegerCoefficients(f);
        int n = f0.Length - 1;
        var c = f0[^1];
        var monic = new BigInteger[n + 1];
        for (int i = 0; i <= n; i++)
        {
            monic[i] = i == n ? BigInteger.One : f0[i] * BigInteger.Pow(c, n - 1 - i);
        }

        if (Steps.IsRecording && !c.IsOne)
        {
            Steps.AddFormula("Make the polynomial monic by the substitution x -> x / c",
                $@"F(x) = {c}^{{{n - 1}}} f({{x}}/{{{c}}}) = {IntegerFactorization.Format(monic)}", "monic transformation");
        }

        var irreducible = IntegerFactorization.FactorMonic(monic, maxCandidates, out var proven);
        complete &= proven;

        // map every monic factor G(x) of F back: the primitive part of G(c x) divides F0
        var result = new List<Polynomial<Rational>>();
        foreach (var g in irreducible)
        {
            var back = new Rational[g.Length];
            for (int i = 0; i < g.Length; i++)
            {
                back[i] = new Rational(g[i] * BigInteger.Pow(c, i));
            }

            result.Add(ring.MakeMonic(ring.Create(back)));
        }
        return result;
    }
}
