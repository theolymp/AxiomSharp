using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

/// <summary>A root $z_0$ of a polynomial with its multiplicity.</summary>
internal sealed record AlgebraicRoot(AlgebraicNumber Value, int Multiplicity);

/// <summary>
/// Exact roots of polynomials with rational coefficients for partial fractions, inverse transforms and residues. The roots
/// themselves come from <see cref="PolynomialRoots.TryExactRoots"/> (Core): factorisation over $\mathbb{Q}$, then the roots of
/// factors of degree 1, 2 and of quartics that split over a field $\mathbb{Q}(\sqrt d, i)$ (for example $x^4 + 1$).
/// </summary>
internal static class AlgebraicRoots
{
    /// <summary>All roots of <paramref name="q"/> with multiplicity, or <c>null</c> if an irreducible factor is not supported.</summary>
    public static List<AlgebraicRoot>? Of(Polynomial<Rational> q)
    {
        if (q.Degree < 1)
        {
            return [];
        }

        if (!PolynomialRoots.TryExactRoots(q.Coefficients, out var roots))
        {
            return null;
        }

        return [.. roots.Select(r => new AlgebraicRoot(r.Root, r.Multiplicity))];
    }

    /// <summary>Yun's square-free decomposition $q = c\prod_i a_i^{\,i}$ with square-free, pairwise coprime $a_i$.</summary>
    public static List<(Polynomial<Rational> Factor, int Multiplicity)> SquareFree(Polynomial<Rational> q)
    {
        var list = new List<(Polynomial<Rational>, int)>();
        var f = q.MakeMonic();
        var df = f.Derivative();
        var b = PolyMath.Gcd(f, df);
        var c = f.DivRem(b).Quotient;
        var d = df.DivRem(b).Quotient - c.Derivative();
        int i = 1;
        while (c.Degree >= 1)
        {
            var a = PolyMath.Gcd(c, d);
            if (a.Degree >= 1)
            {
                list.Add((a, i));
            }

            c = c.DivRem(a).Quotient;
            d = d.DivRem(a).Quotient - c.Derivative();
            i++;
        }
        return list;
    }

    /// <summary>True if <paramref name="q"/> is the square of a rational.</summary>
    internal static bool IsSquare(Rational q, out Rational root) => PolynomialRoots.IsSquare(q, out root);

    #region Arithmetic with polynomials at algebraic points

    /// <summary>$p(z)$ evaluated exactly (Horner).</summary>
    public static AlgebraicNumber Evaluate(Polynomial<Rational> p, AlgebraicNumber z)
    {
        var r = AlgebraicNumber.Zero with { D = z.D };
        for (int k = p.Degree; k >= 0; k--)
        {
            r = r * z + AlgebraicNumber.Of(p[k]);
        }

        return r;
    }

    /// <summary>Taylor coefficients $t_0, \dots, t_{n-1}$ of the polynomial $p$ at $z_0$ (successive synthetic division by $z - z_0$).</summary>
    private static AlgebraicNumber[] TaylorCoefficients(AlgebraicNumber[] p, AlgebraicNumber z0, int count, out AlgebraicNumber[] quotientAfter)
    {
        var result = new AlgebraicNumber[count];
        var cur = p;
        for (int k = 0; k < count; k++)
        {
            var (q, r) = SyntheticDivision(cur, z0);
            result[k] = r;
            cur = q;
        }
        quotientAfter = cur;
        return result;
    }

    private static (AlgebraicNumber[] Quotient, AlgebraicNumber Remainder) SyntheticDivision(AlgebraicNumber[] p, AlgebraicNumber z0)
    {
        int n = p.Length - 1;
        if (n < 1)
        {
            return ([], n == 0 ? p[0] : AlgebraicNumber.Zero);
        }

        var q = new AlgebraicNumber[n];
        q[n - 1] = p[n];
        for (int k = n - 1; k >= 1; k--)
        {
            q[k - 1] = p[k] + z0 * q[k];
        }

        return (q, p[0] + z0 * q[0]);
    }

    /// <summary>
    /// The Taylor coefficients $g_0, \dots, g_{m-1}$ of $g(z) = (z - z_0)^m\,P(z)/Q(z)$ at a root $z_0$ of $Q$ of multiplicity $m$;
    /// $g_{m-1}$ is the residue of $P/Q$ at $z_0$ and $g_{m-j}$ the coefficient of $1/(z - z_0)^{j}$ in the partial fractions.
    /// </summary>
    public static AlgebraicNumber[] PrincipalPart(Polynomial<Rational> num, Polynomial<Rational> den, AlgebraicNumber z0, int m)
        => PrincipalPart([.. num.Coefficients.Select(AlgebraicNumber.Of)], [.. den.Coefficients.Select(AlgebraicNumber.Of)], z0, m);

    /// <summary>The same for coefficients (lowest first) in the field of $z_0$.</summary>
    public static AlgebraicNumber[] PrincipalPart(AlgebraicNumber[] num, AlgebraicNumber[] den, AlgebraicNumber z0, int m)
    {
        var Q = den;
        // H = Q / (z - z0)^m
        var h = Q;
        for (int k = 0; k < m; k++)
        {
            var (q, r) = SyntheticDivision(h, z0);
            if (!r.IsZero)
            {
                throw new ArgumentException("The point is not a root of the denominator of the given multiplicity.");
            }

            h = q;
        }
        AlgebraicNumber[] P = num.Length == 0 ? [AlgebraicNumber.Zero] : num;
        var pt = TaylorCoefficients(P, z0, m, out _);
        var ht = TaylorCoefficients(h, z0, m, out _);
        if (ht[0].IsZero)
        {
            throw new ArgumentException("The multiplicity of the root is larger than given.");
        }

        var g = new AlgebraicNumber[m];
        for (int k = 0; k < m; k++)
        {
            var acc = pt[k];
            for (int i = 1; i <= k; i++)
            {
                acc -= ht[i] * g[k - i];
            }

            g[k] = acc / ht[0];
        }
        return g;
    }

    #endregion
}

/// <summary>Reading an expression as a quotient of two polynomials with rational coefficients.</summary>
internal static class RationalFunctions
{
    /// <summary>Typed-variable form of the overload that takes the variable by name.</summary>
    public static bool TryParse(Expression e, VariableExpression x, out Polynomial<Rational> numerator, out Polynomial<Rational> denominator)
        => TryParse(e, x.Name, out numerator, out denominator);

    /// <summary>
    /// Writes <paramref name="e"/> as $P/Q$ in the variable <paramref name="x"/> (sums, products, quotients and integer powers of
    /// polynomials with rational coefficients), reduced to lowest terms with a monic $Q$.
    /// </summary>
    public static bool TryParse(Expression e, string x, out Polynomial<Rational> numerator, out Polynomial<Rational> denominator)
    {
        var r = Parse(e, x);
        numerator = Polynomial.Of();
        denominator = Polynomial.Of(1);
        if (r is null || r.Value.Den.IsZero)
        {
            return false;
        }

        var (n, d) = Reduce(r.Value.Num, r.Value.Den);
        numerator = n;
        denominator = d;
        return true;
    }

    /// <summary>Cancels the greatest common divisor and makes the denominator monic.</summary>
    public static (Polynomial<Rational> Num, Polynomial<Rational> Den) Reduce(Polynomial<Rational> n, Polynomial<Rational> d)
    {
        if (n.IsZero)
        {
            return (Polynomial.Of(), Polynomial.Of(1));
        }

        Polynomial<Rational> g;
        using (Steps.Suppress())    // cancelling is bookkeeping, not a step of the caller's solution
        {
            g = PolyMath.Gcd(n, d);
        }

        if (g.Degree >= 1)
        {
            n = n.DivRem(g).Quotient;
            d = d.DivRem(g).Quotient;
        }
        var lc = d.LeadingCoefficient;
        return ((1 / lc) * n, (1 / lc) * d);
    }

    /// <summary>$P/Q$ as an expression with $Q$ factored into its square-free parts and rational linear factors.</summary>
    public static Expression ToExpression(Polynomial<Rational> num, Polynomial<Rational> den, Expression x)
    {
        (num, den) = Reduce(num, den);
        var factors = new List<Expression>();
        foreach (var (a, m) in AlgebraicRoots.SquareFree(den))
        {
            var (roots, rest) = a.RationalRootsWithMultiplicity();
            foreach (var (r, _) in roots)
            {
                var lin = r.IsZero ? x : (x - Expression.Constant(r)).Tidy();
                factors.Add(m == 1 ? lin : Expression.Pow(lin, Expression.Constant(m)));
            }
            if (rest.Degree >= 1)
            {
                var q = rest.MakeMonic().ToExpression(x);
                factors.Add(m == 1 ? q : Expression.Pow(q, Expression.Constant(m)));
            }
        }
        var n = num.ToExpression(x);
        if (factors.Count == 0)
        {
            return n;
        }

        var d = factors.Aggregate((p, q) => p * q);
        return n / d;
    }

    private static (Polynomial<Rational> Num, Polynomial<Rational> Den)? Parse(Expression e, string x)
    {
        switch (e)
        {
            case ConstantExpression c: return (Polynomial.Of(c.Value), Polynomial.Of(1));
            case VariableExpression v: return v.Name == x ? (Polynomial.X, Polynomial.Of(1)) : null;
            case NegateExpression n: return Parse(n.Operand, x) is { } o ? (-o.Num, o.Den) : null;
            case AddExpression a when Parse(a.Left, x) is { } l && Parse(a.Right, x) is { } r:
                return (l.Num * r.Den + r.Num * l.Den, l.Den * r.Den);
            case SubtractExpression s when Parse(s.Left, x) is { } l && Parse(s.Right, x) is { } r:
                return (l.Num * r.Den - r.Num * l.Den, l.Den * r.Den);
            case MultiplyExpression m when Parse(m.Left, x) is { } l && Parse(m.Right, x) is { } r:
                return Reduce(l.Num * r.Num, l.Den * r.Den);
            case DivideExpression d when Parse(d.Left, x) is { } l && Parse(d.Right, x) is { } r:
                if (r.Num.IsZero)
                {
                    return null;
                }

                return Reduce(l.Num * r.Den, l.Den * r.Num);
            case PowerExpression { Right: ConstantExpression { Value: var k } } p when k.IsInteger && BigInteger.Abs(k.Numerator) <= 64:
                {
                    if (Parse(p.Left, x) is not { } b)
                    {
                        return null;
                    }

                    int n = (int)k.Numerator;
                    if (n >= 0)
                    {
                        return (b.Num.Pow(n), b.Den.Pow(n));
                    }

                    if (b.Num.IsZero)
                    {
                        return null;
                    }

                    return (b.Den.Pow(-n), b.Num.Pow(-n));
                }
            case FunctionExpression f when !f.GetVariables().Contains(x):
                return null;
            default: return null;
        }
    }
}
