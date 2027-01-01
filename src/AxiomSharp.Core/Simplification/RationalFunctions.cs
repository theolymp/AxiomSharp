using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Core.Simplification;

/// <summary>
/// Cancellation of common polynomial factors in a quotient $P/Q$ of polynomials with rational coefficients (one or several
/// variables), used by <see cref="Expression.Simplify"/>.
/// </summary>
/// <remarks>
/// With $g = \gcd(P, Q)$ (Euclidean algorithm over $\mathbb{Q}$, monic) the quotient becomes
/// $\frac{P/g}{Q/g}$, normalised so that the new denominator is monic; a constant denominator is divided into the
/// numerator. Example: $\frac{x^2-1}{x^2+2x+1} = \frac{(x-1)(x+1)}{(x+1)^2} = \frac{x-1}{x+1}$. As in every computer algebra
/// system the cancelled form agrees with the original wherever $g(x) \ne 0$ (the removable points $g(x) = 0$ are dropped).
/// Quotients in several variables use the recursive gcd of <see cref="MultivariatePolynomial{T}"/>, e.g.
/// $\frac{x^2-y^2}{x-y} = x + y$.
/// </remarks>
internal static class RationalFunctions
{
    private const int MaxDegree = 64;

    [ThreadStatic] private static int t_suppressed;

    /// <summary>True inside <see cref="Suppress"/>: <see cref="Expression.Simplify"/> then keeps quotients uncancelled (and bypasses its cache).</summary>
    public static bool IsSuppressed => t_suppressed > 0;

    /// <summary>
    /// Switches cancellation off for the current thread until the scope is disposed, for callers that need the exact domain
    /// of the original expression (the inequality solver must keep the pole of $(x^2-1)/(x-1)$ at $x = 1$).
    /// </summary>
    public static IDisposable Suppress()
    {
        t_suppressed++;
        return new Scope();
    }

    private sealed class Scope : IDisposable
    {
        private bool _disposed;
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            t_suppressed--;
        }
    }

    /// <summary>Returns the cancelled quotient, or <c>null</c> if the gcd is constant or the quotient is not a rational function.</summary>
    public static Expression? TryCancel(Expression numerator, Expression denominator)
    {
        if (IsSuppressed)
        {
            return null;
        }

        if (!Symbol.HasUnshared)
        {
            return CancelByName(numerator, denominator);
        }
        // polynomials know names only: symbols with one name get names of their own, and the result gets the original symbols back
        var symbols = numerator.GetSymbols().Union(denominator.GetSymbols()).ToList();
        if (symbols.Select(s => new VariableExpression(s).Name).Distinct().Count() < symbols.Count)
        {
            return SymbolIsolation.Distinct<Expression?>([numerator, denominator], [], static (e, _) => TryCancel(e[0], e[1]),
                static (cancelled, back) => cancelled is null ? null : back(cancelled));
        }

        var result = CancelByName(numerator, denominator);
        if (result is null)
        {
            return null;
        }

        foreach (var s in symbols)
        {
            if (!s.IsShared && new VariableExpression(s) is var v)
            {
                result = result.Substitute(v.Name, v);
            }
        }

        return result;
    }

    private static Expression? CancelByName(Expression numerator, Expression denominator)
    {
        var variables = numerator.GetVariables().Union(denominator.GetVariables());
        if (variables.Count == 0 || denominator.IsConstant)
        {
            return null;
        }

        if (!IsPolynomialShape(numerator) || !IsPolynomialShape(denominator))
        {
            return null;
        }

        if (variables.Count > 1)
        {
            return TryCancelMultivariate(numerator, denominator, variables);
        }

        var name = variables.First();

        Polynomial<Rational> p, q;
        try
        {
            p = Polynomial.Of(PolynomialRoots.CoefficientsOf(numerator, name));
            q = Polynomial.Of(PolynomialRoots.CoefficientsOf(denominator, name));
        }
        catch (ArgumentException) { return null; }
        if (q.IsZero || q.Degree < 1 || p.Degree > MaxDegree || q.Degree > MaxDegree)
        {
            return null;
        }

        if (p.IsZero)
        {
            return Expression.Constant(Rational.Zero);
        }

        Polynomial<Rational> g;
        using (Steps.Suppress())
        {
            g = PolyMath.Gcd(p, q);       // the worked solution names the common factor, not its computation
        }

        if (g.Degree < 1)
        {
            return null;
        }

        var x = Expression.Variable(name);
        var pn = p / g;
        var qn = q / g;
        Expression result;
        if (qn.Degree == 0)
        {
            result = pn.Scale(Rational.One / qn[0]).ToExpression(x);
        }
        else
        {
            var lc = qn.LeadingCoefficient;
            result = new DivideExpression(pn.Scale(Rational.One / lc).ToExpression(x), qn.MakeMonic().ToExpression(x));
        }
        Steps.Add($"Cancel the common factor {g.MakeMonic().ToExpression(x)}", result, rule: "cancel common factor");
        return result;
    }

    private static Expression? TryCancelMultivariate(Expression numerator, Expression denominator, ISet<string> variables)
    {
        var names = variables.Order(StringComparer.Ordinal).ToArray();
        var ring = new MultivariatePolynomialRing(MonomialOrder.Lex, names);
        if (MultivariateGcd.FromExpression(ring, numerator) is not { } p ||
            MultivariateGcd.FromExpression(ring, denominator) is not { } q || q.IsZero || q.IsConstant)
        {
            return null;
        }

        if (p.IsZero)
        {
            return Expression.Constant(Rational.Zero);
        }

        if (MultivariateGcd.Gcd(p, q) is not { } g || g.IsConstant)
        {
            return null;
        }

        if (MultivariateGcd.DivideExact(p, g) is not { } pn || MultivariateGcd.DivideExact(q, g) is not { } qn)
        {
            return null;
        }

        // normalise: the denominator gets leading coefficient 1 (lexicographic order of the variables)
        var lc = qn.LeadingCoefficient;
        Expression result = qn.IsConstant
            ? (pn * (1 / lc)).ToExpression()
            : new DivideExpression((pn * (1 / lc)).ToExpression(), qn.MakeMonic().ToExpression());
        Steps.Add($"Cancel the common factor {g.ToExpression()}", result, rule: "cancel common factor");
        return result;
    }

    /// <summary>Only sums, products, quotients by constants and non-negative integer powers can be polynomials.</summary>
    private static bool IsPolynomialShape(Expression e) => e switch
    {
        ConstantExpression or VariableExpression => true,
        AddExpression or SubtractExpression or MultiplyExpression or NegateExpression => e.GetChildren().All(IsPolynomialShape),
        DivideExpression d => d.Right.IsConstant && IsPolynomialShape(d.Left),
        PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } k } } p => k.Numerator.Sign >= 0 && IsPolynomialShape(p.Base),
        _ => false
    };
}
