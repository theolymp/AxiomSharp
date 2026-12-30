using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

internal static partial class LimitAlgebra
{
    /// <summary>
    /// Growth of a positive expression for $x \to +\infty$: $e \sim K\,e^{A x \ln x + B x}\,x^{C}$.
    /// $A$ and $C$ are exact, $B$ is a 40-digit number (it contains $\ln c$ for a base $c^x$), $K$ is the exact constant factor.
    /// </summary>
    private readonly record struct Growth(Rational A, Rational B, Rational C, Expression K)
    {
        public static Growth Times(Growth g, Growth h) => new(g.A + h.A, g.B + h.B, g.C + h.C, (g.K * h.K).Tidy());
        public static Growth Over(Growth g, Growth h) => new(g.A - h.A, g.B - h.B, g.C - h.C, (g.K / h.K).Tidy());
        public static Growth Scale(Growth g, Rational r) => new(g.A * r, g.B * r, g.C * r, Expression.Pow(g.K, Expression.Constant(r)).Tidy());
    }

    private static bool HasGrowthFunction(Expression e)
        => e is FunctionExpression { FunctionName: KnownFunctions.Factorial or KnownFunctions.Gamma } || e.GetChildren().Any(HasGrowthFunction);

    // ln of a positive rational constant as a number
    private static Rational? LnOf(Rational c) => Approximate(Expression.Function("ln", Expression.Constant(c)));

    /// <summary>
    /// Products, quotients and powers of polynomials, $c^{ax+b}$, $e^{ax+b}$, $u^{ax+b}$, $\Gamma(kx+a)$ and $(kx+b)!$, via Stirling's formula
    /// $\Gamma(z+a) \sim \sqrt{2\pi}\,z^{z+a-1/2}e^{-z}$ (valid for real $x$ and for integers alike). <c>null</c> if the expression has another form.
    /// </summary>
    private static Growth? Analyse(Expression e, string x)
    {
        if (!e.GetVariables().Contains(x))
        {
            return Approximate(e) is { IsPositive: true } ? new Growth(Rational.Zero, Rational.Zero, Rational.Zero, e) : null;
        }

        if (Polynomial.TryFrom(e, x, out var p))
        {
            return p.LeadingCoefficient.IsPositive ? new Growth(Rational.Zero, Rational.Zero, new Rational(p.Degree), C(p.LeadingCoefficient)) : null;
        }

        switch (e)
        {
            case MultiplyExpression m when m.GetType() == typeof(MultiplyExpression):
                return Analyse(m.Left, x) is { } a && Analyse(m.Right, x) is { } b ? Growth.Times(a, b) : null;
            case DivideExpression d when d.GetType() == typeof(DivideExpression):
                return Analyse(d.Left, x) is { } n && Analyse(d.Right, x) is { } q ? Growth.Over(n, q) : null;
            case PowerExpression pw when pw.GetType() == typeof(PowerExpression):
                {
                    if (!pw.Exponent.GetVariables().Contains(x))
                    {
                        return pw.Exponent is ConstantExpression { Value: var r } && Analyse(pw.Base, x) is { } g ? Growth.Scale(g, r) : null;
                    }

                    if (!Polynomial.TryFrom(pw.Exponent, x, out var v) || v.Degree > 1)
                    {
                        return null;
                    }

                    Rational slope = v[1], shift = v[0];
                    if (!pw.Base.GetVariables().Contains(x))
                    {
                        if (Approximate(pw.Base) is not { IsPositive: true } || LnOf(Approximate(pw.Base)!.Value) is not { } lnc)
                        {
                            return null;
                        }

                        return new Growth(Rational.Zero, slope * lnc, Rational.Zero, Expression.Pow(pw.Base, Expression.Constant(shift)).Tidy());
                    }
                    // u^(ax+b) with u = c0 x^p + c1 x^(p-1) + ...: ln u = ln c0 + p ln x + c1/(c0 x) + O(x^-2)
                    if (!Polynomial.TryFrom(pw.Base, x, out var u) || u.Degree < 1 || !u.LeadingCoefficient.IsPositive)
                    {
                        return null;
                    }

                    var c0 = u.LeadingCoefficient;
                    if (LnOf(c0) is not { } ln0)
                    {
                        return null;
                    }

                    var k = Expression.Pow(C(c0), Expression.Constant(shift)) * Expression.Exp(C(slope * u[u.Degree - 1] / c0));
                    return new Growth(slope * u.Degree, slope * ln0, shift * u.Degree, k.Tidy());
                }
            case FunctionExpression { FunctionName: KnownFunctions.Sqrt } s:
                return Analyse(s.Argument, x) is { } gs ? Growth.Scale(gs, new Rational(1, 2)) : null;
            case FunctionExpression { FunctionName: KnownFunctions.Exp } f:
                {
                    if (!Polynomial.TryFrom(f.Argument, x, out var w) || w.Degree > 1)
                    {
                        return null;
                    }

                    return new Growth(Rational.Zero, w[1], Rational.Zero, Expression.Exp(C(w[0])).Tidy());
                }
            case FunctionExpression { FunctionName: KnownFunctions.Factorial or KnownFunctions.Gamma } f:
                {
                    if (!Polynomial.TryFrom(f.Argument, x, out var w) || w.Degree != 1 || !w[1].IsPositive)
                    {
                        return null;
                    }
                    // (z)! = Gamma(z + 1); Gamma(kx + a) ~ sqrt(2 pi) (kx)^(kx + a - 1/2) e^(-kx)
                    Rational k = w[1], off = w[0] + (f.FunctionName == KnownFunctions.Factorial ? Rational.One : Rational.Zero);
                    if (LnOf(k) is not { } lnk)
                    {
                        return null;
                    }

                    var c = Expression.Sqrt(C(new Rational(2)) * Expression.Pi) * Expression.Pow(C(k), Expression.Constant(off - new Rational(1, 2)));
                    return new Growth(k, k * lnk - k, off - new Rational(1, 2), c.Tidy());
                }
        }
        return null;
    }

    /// <summary>The growth form $K\,e^{A x \ln x + B x}\,x^{C}$ of a positive expression for $x \to +\infty$, or <c>null</c>.</summary>
    internal static (Rational A, Rational B, Rational C, Expression K)? GrowthForm(Expression e, string x)
        => Analyse(e, x) is { } g ? (g.A, g.B, g.C, g.K) : null;

    /// <summary>Limit of an expression with factorials or gamma functions for $x \to +\infty$ by comparing the growth orders (Stirling).</summary>
    private static Lim? Stirling(Expression e, string x)
    {
        if (!HasGrowthFunction(e) || Analyse(e, x) is not { } g)
        {
            return null;
        }

        Steps.Add("Growth orders by Stirling's formula: ln Γ(z + a) ~ (z + a − 1/2) ln z − z + ½ ln 2π", null, "Stirling formula");
        if (!g.A.IsZero)
        {
            return g.A.IsPositive ? Lim.Infinity(1) : Zero(1);
        }

        if (Rational.Abs(g.B) >= ZeroTolerance)
        {
            return g.B.IsPositive ? Lim.Infinity(1) : Zero(1);
        }

        if (!g.C.IsZero)
        {
            return g.C.IsPositive ? Lim.Infinity(1) : Zero(1);
        }

        return Fin(g.K);
    }
}
