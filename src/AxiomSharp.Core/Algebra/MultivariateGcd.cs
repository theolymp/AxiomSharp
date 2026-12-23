using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Algebra;

/// <summary>
/// Size-limited gcd and exact division of <see cref="MultivariatePolynomial{T}"/> for the simplifier (cancellation of rational
/// functions): every method returns <c>null</c> instead of working on when an intermediate result exceeds
/// <see cref="MaxTerms"/> terms or a pseudo-division more than <see cref="MaxDegree"/> steps. The full gcd and factorisation
/// (Brown's modular gcd, Hensel lifting) are <c>MultivariatePolynomials</c> in AxiomSharp.AlgebraicStructures.
/// </summary>
/// <remarks>
/// The gcd is the recursive primitive remainder sequence: for the first variable $x_v$ that occurs in both arguments,
/// $\gcd(a, b) = \gcd(\operatorname{cont}_v a, \operatorname{cont}_v b) \cdot \gcd(\operatorname{pp}_v a, \operatorname{pp}_v b)$,
/// the contents (gcds of the coefficients in $x_v$) are polynomials in the later variables, and the primitive parts are
/// reduced by pseudo-remainders, each made primitive again.
/// </remarks>
internal static class MultivariateGcd
{
    internal const int MaxTerms = 4000;
    internal const int MaxDegree = 64;

    private sealed class SizeExceededException : Exception;

    /// <summary>The ring element of <paramref name="e"/> with powers up to <see cref="MaxDegree"/>; <c>null</c> if it is none.</summary>
    public static MultivariatePolynomial<Rational>? FromExpression(MultivariatePolynomialRing<Rational> ring, Expression e) =>
        ring.TryFromExpression(e, MaxDegree) is { } p && p.Terms.Count <= MaxTerms ? p : null;

    /// <summary>The monic gcd; <c>null</c> if the size limits are exceeded.</summary>
    public static MultivariatePolynomial<Rational>? Gcd(MultivariatePolynomial<Rational> a, MultivariatePolynomial<Rational> b)
    {
        try { return GcdFrom(a, b, 0).MakeMonic(); }
        catch (SizeExceededException) { return null; }
    }

    /// <summary>The exact quotient $a / b$; <c>null</c> if $b$ does not divide $a$ or the size limits are exceeded.</summary>
    public static MultivariatePolynomial<Rational>? DivideExact(MultivariatePolynomial<Rational> a, MultivariatePolynomial<Rational> b)
    {
        try { return Divide(a, b); }
        catch (SizeExceededException) { return null; }
    }

    // Division by leading terms: in any monomial order, b | a exactly when this reduction ends in 0.
    private static MultivariatePolynomial<Rational>? Divide(MultivariatePolynomial<Rational> a, MultivariatePolynomial<Rational> b)
    {
        if (b.IsZero)
        {
            return null;
        }

        var (lmB, lcB) = b.Terms[0];
        var quotient = new List<(Monomial, Rational)>();
        var r = a;
        while (!r.IsZero)
        {
            if (quotient.Count > 4 * MaxTerms || r.Terms.Count > MaxTerms)
            {
                throw new SizeExceededException();
            }

            var (lmR, lcR) = r.Terms[0];
            if (!lmB.Divides(lmR))
            {
                return null;
            }

            var t = a.Ring.Term(lcR / lcB, lmR.Divide(lmB));
            quotient.Add(t.Terms[0]);
            r -= t * b;
        }
        return a.Ring.Create(quotient);
    }

    private static MultivariatePolynomial<Rational> Exact(MultivariatePolynomial<Rational> a, MultivariatePolynomial<Rational> b) =>
        Divide(a, b) ?? throw new SizeExceededException();

    private static MultivariatePolynomial<Rational> GcdFrom(MultivariatePolynomial<Rational> a, MultivariatePolynomial<Rational> b, int v)
    {
        if (a.IsZero)
        {
            return b;
        }

        if (b.IsZero)
        {
            return a;
        }
        // invariant: a and b contain only x_v, ..., x_n; one that contains none of them is a non-zero rational (a unit)
        int n = a.Ring.Variables.Count;
        while (v < n && a.DegreeIn(v) == 0 && b.DegreeIn(v) == 0)
        {
            v++;
        }

        if (v == n || a.IsConstant || b.IsConstant)
        {
            return a.Ring.One;
        }

        var contA = Content(a, v);
        var contB = Content(b, v);
        var ppA = Exact(a, contA);
        var ppB = Exact(b, contB);
        var contGcd = GcdFrom(contA, contB, v + 1);

        if (ppA.DegreeIn(v) < ppB.DegreeIn(v))
        {
            (ppA, ppB) = (ppB, ppA);
        }

        while (!ppB.IsZero && ppB.DegreeIn(v) > 0)
        {
            var r = PseudoRemainder(ppA, ppB, v);
            ppA = ppB;
            ppB = r.IsZero ? r : Exact(r, Content(r, v));
        }
        // a non-zero remainder of degree 0 in x_v means the primitive parts are coprime
        return ppB.IsZero ? contGcd * ppA : contGcd;
    }

    /// <summary>The content in $x_v$: the monic gcd of the coefficients of $p$ as a polynomial in $x_v$.</summary>
    private static MultivariatePolynomial<Rational> Content(MultivariatePolynomial<Rational> p, int v)
    {
        MultivariatePolynomial<Rational>? g = null;
        foreach (var c in CoefficientsIn(p, v))
        {
            g = g is null ? c : GcdFrom(g, c, v + 1);
            if (g.IsConstant)
            {
                return p.Ring.One;
            }
        }
        return g?.MakeMonic() ?? p.Ring.One;
    }

    /// <summary>A pseudo-remainder of $a$ by $b$ in $x_v$: $\operatorname{lc}_v(b)^k a \bmod b$ for some $k$.</summary>
    private static MultivariatePolynomial<Rational> PseudoRemainder(MultivariatePolynomial<Rational> a, MultivariatePolynomial<Rational> b, int v)
    {
        int db = b.DegreeIn(v);
        var lcB = CoefficientIn(b, v, db);
        var r = a;
        int guard = 0;
        while (!r.IsZero && r.DegreeIn(v) >= db)
        {
            if (++guard > 4 * MaxDegree || r.Terms.Count > MaxTerms)
            {
                throw new SizeExceededException();
            }

            int dr = r.DegreeIn(v);
            r = lcB * r - CoefficientIn(r, v, dr) * VariablePower(r.Ring, v, dr - db) * b;
        }
        return r;
    }

    private static IEnumerable<MultivariatePolynomial<Rational>> CoefficientsIn(MultivariatePolynomial<Rational> p, int v) =>
        p.Terms.GroupBy(t => t.Monomial[v]).Select(g => p.Ring.Create(g.Select(t => (WithExponent(t.Monomial, v, 0), t.Coefficient))));

    private static MultivariatePolynomial<Rational> CoefficientIn(MultivariatePolynomial<Rational> p, int v, int k) =>
        p.Ring.Create(p.Terms.Where(t => t.Monomial[v] == k).Select(t => (WithExponent(t.Monomial, v, 0), t.Coefficient)));

    private static Monomial WithExponent(Monomial m, int v, int e)
    {
        var a = (int[])m.Exponents.Clone();
        a[v] = e;
        return new Monomial(a);
    }

    private static MultivariatePolynomial<Rational> VariablePower(MultivariatePolynomialRing<Rational> ring, int v, int k)
    {
        var e = new int[ring.Variables.Count];
        e[v] = k;
        return ring.Term(Rational.One, new Monomial(e));
    }
}
