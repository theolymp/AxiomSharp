using System.Numerics;
using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

/// <summary>
/// Algebraic integrands of genus 0: $R(x, \sqrt{ax^2+bx+c})$ and $R\bigl(x, \sqrt[n]{\tfrac{ax+b}{cx+d}}\bigr)$ with rational $R$. The integral is always elementary.
/// </summary>
/// <remarks>
/// <para>Both curves are rational: $y^n = \frac{ax+b}{cx+d}$ gives $x$ as a rational function of $y$, and a conic $y^2 = q(x)$ with a rational point is
/// parametrised by a pencil of lines through that point. Substituting turns $f\,dx$ into a rational differential $g(t)\,dt$; the transcendental Risch algorithm integrates it and the
/// parameter is mapped back.</para>
/// <para>Order of attack: (1) the substitutions and the exact reduction of <c>Rationalization</c> with the Risch algorithm as the solver for the transformed integral;
/// (2) the Euler substitution for a single quadratic radicand, with the line through a rational point of the conic: $y = t - \alpha x$ if $a = \alpha^2$,
/// $y = tx + \gamma$ if $c = \gamma^2$, $y = t(x - r)$ if $q$ has a rational root $r$ (the coefficients may be letters when $a$ or $c$ is a rational square);
/// (3) the rule engine. Every candidate is checked by differentiation at rational sample points inside the real domain of the integrand; at least three points must be evaluable.</para>
/// <para><b>Not covered</b> (stays <c>Undecided</c>): a conic without rational point ($y^2 = 2x^2 + 3$ with a pole on an irreducible quadratic), several different radicals, radicals mixed with
/// transcendental functions, letters that are not covered by the sign assumptions.</para>
/// </remarks>
internal static class AlgebraicGenusZero
{
    [ThreadStatic] private static int _depth;

    public static RischResult? Decide(Expression f, string x)
    {
        if (_depth > 0 || !Rationalization.Nodes(f).Any(e => Rationalization.IsRoot(e, x, out _, out _)))
        {
            return null;
        }

        _depth++;
        try
        {
            var F = (Antiderivatives.Quiet(() => Rationalization.TryIntegrate(f, x, SolveWithRisch)) is { } a && Verified(a, f, x) ? a : null)
                    ?? Euler(f, x)
                    ?? (Antiderivatives.Quiet(() => Antiderivatives.TryIntegrate(f, Expression.Variable(x))) is { } b && Verified(b, f, x) ? b : null);
            if (F is null)
            {
                return null;
            }

            Steps.AddFormula("Elementary antiderivative (algebraic function of genus 0)", $"\\int {f.ToLatex()}\\,d{x} = {F.ToLatex()} + C");
            return new RischResult(RischOutcome.Elementary, F, "Elementary (rational parametrisation of a curve of genus 0).");
        }
        catch (Exception e) when (e is ArithmeticException or NotSupportedException or InvalidOperationException) { return null; }
        finally { _depth--; }
    }

    private static Expression? SolveWithRisch(Expression g, string u)
        => RischIntegration.Integrate(g, u) is { Outcome: RischOutcome.Elementary } r ? r.Antiderivative : null;

    // y^2 = q(x) with one radicand q of degree 2 and only square roots (odd or even powers)
    private static Expression? Euler(Expression f, string x)
    {
        var roots = Rationalization.Nodes(f).Select(e => (Is: Rationalization.IsRoot(e, x, out var b, out var q), Base: b, Exponent: q)).Where(r => r.Is).ToList();
        if (roots.Count == 0 || roots.Any(r => !r.Base.Equals(roots[0].Base) || r.Exponent.Denominator != 2))
        {
            return null;
        }

        var radicand = roots[0].Base;
        var X = Expression.Variable(x);
        var (a, b, c) = (Free(radicand.Differentiate(x).Differentiate(x) / 2, x), Free(radicand.Differentiate(x).Substitute(x, Zero), x), Free(radicand.Substitute(x, Zero), x));
        if (a is null || b is null || c is null || (a.Tidy() is ConstantExpression { Value.IsZero: true }))
        {
            return null;
        }

        if (!(radicand - (a * X * X + b * X + c)).Tidy().Equals(Zero) && (radicand - (a * X * X + b * X + c)).Differentiate(x).Tidy() is not ConstantExpression { Value.IsZero: true })
        {
            return null;
        }

        string name = "t__g";
        while (f.GetVariables().Contains(name))
        {
            name += "_";
        }

        var t = Expression.Variable(name);
        Expression xt, yt, back;
        if (a.Tidy() is ConstantExpression { Value: var av } && SquareRoot(av) is { } alpha)
        {
            // y = t - alpha x, so t^2 - 2 alpha t x = b x + c: x = (t^2 - c)/(2 alpha t + b)
            xt = (t * t - c) / (2 * alpha * t + b);
            yt = t - alpha * xt;
            back = Expression.Sqrt(radicand) + alpha * X;
        }
        else if (c.Tidy() is ConstantExpression { Value: var cv } && SquareRoot(cv) is { } gamma)
        {
            // y = t x + gamma, so t^2 x + 2 gamma t = a x + b: x = (b - 2 gamma t)/(t^2 - a)
            xt = (b - 2 * gamma * t) / (t * t - a);
            yt = t * xt + gamma;
            back = (Expression.Sqrt(radicand) - gamma) / X;
        }
        else if (a.Tidy() is ConstantExpression { Value: var ar } && b.Tidy() is ConstantExpression { Value: var br } && c.Tidy() is ConstantExpression { Value: var cr }
                 && SquareRoot(br * br - 4 * ar * cr) is { } root && !root.IsZero)
        {
            // y = t (x - r), q = a (x - r)(x - s): t^2 (x - r) = a (x - s), x = (a s - t^2 r)/(a - t^2)
            var (r, s) = ((-br + root) / (2 * ar), (-br - root) / (2 * ar));
            xt = (C(ar * s) - C(r) * t * t) / (C(ar) - t * t);
            yt = t * (xt - C(r));
            back = Expression.Sqrt(radicand) / (X - C(r));
        }
        else
        {
            return null;
        }

        var g = Rationalization.Replace(f, e => Rationalization.IsRoot(e, x, out var bs, out var q) && bs.Equals(radicand) ? Expression.Pow(yt, C(q * 2)) : e is VariableExpression w && w.Name == x ? xt : null);
        var integrand = (g * xt.Differentiate(name)).Tidy();
        if (RationalFunctions.TryParse(integrand, name, out var top, out var bottom))
        {
            var (p, d) = RationalFunctions.Reduce(top, bottom);
            integrand = (p.ToExpression(t) / d.ToExpression(t)).Tidy();
        }
        Steps.AddFormula("Euler substitution", $"{name} = {back.ToLatex()}");
        if (SolveWithRisch(integrand, name) is not { } G)
        {
            return null;
        }

        var F = G.Substitute(name, back).Tidy();
        return Verified(F, f, x) ? F : null;
    }

    private static readonly Expression Zero = Expression.Constant(Rational.Zero);
    private static Expression C(Rational v) => Expression.Constant(v);

    private static Expression? Free(Expression e, string x) => e.Tidy() is var v && !v.DependsOn(x) ? v : null;

    private static Rational? SquareRoot(Rational r)
    {
        if (r.IsNegative)
        {
            return null;
        }

        BigInteger Isqrt(BigInteger n)
        {
            if (n < 2)
            {
                return n;
            }

            var s = (BigInteger)Math.Sqrt((double)n);
            while (s * s > n)
            {
                s--;
            }

            while ((s + 1) * (s + 1) <= n)
            {
                s++;
            }

            return s;
        }
        var (n, d) = (Isqrt(r.Numerator), Isqrt(r.Denominator));
        return n * n == r.Numerator && d * d == r.Denominator ? new Rational(n, d) : null;
    }

    private static readonly Rational[] Probes = [new(1, 3), new(2), new(-3, 2), new(5, 2), new(-1, 5), new(4), new(-4), new(7, 3), new(1, 7), new(-2, 3), new(3), new(-3), new(6), new(-6), new(9, 2), new(3, 4), new(-9, 2), new(10)];

    /// <summary>$F' = f$ within $10^{-10}$ at three or more rational points of the real domain (letters take positive values, negative ones if declared negative).</summary>
    internal static bool Verified(Expression F, Expression f, string x)
    {
        Expression dF;
        try { dF = Antiderivatives.Quiet(() => F.Differentiate(x)); }
        catch (Exception) { return false; }
        var others = f.GetVariables().Union(F.GetVariables()).Remove(x).Order(StringComparer.Ordinal).ToList();
        int good = 0;
        foreach (var p in Probes)
        {
            var (l, r) = (Eval(dF, x, p, others), Eval(f, x, p, others));
            if (l is null || r is null)
            {
                continue;
            }

            if (Math.Abs(l.Value - r.Value) > 1e-10 * (1 + Math.Abs(r.Value)))
            {
                return false;
            }

            if (++good >= 4)
            {
                return true;
            }
        }
        return good >= 3;
    }

    private static double? Eval(Expression e, string x, Rational at, IReadOnlyList<string> others)
    {
        try
        {
            var ctx = EvaluationContext.Empty.WithDigits(30).With(x, at);
            for (int i = 0; i < others.Count; i++)
            {
                var v = new Rational(3 + 2 * i, 2);
                ctx = ctx.With(others[i], Assumptions.IsNegative(Expression.Variable(others[i])) ? -v : v);
            }
            var d = e.Evaluate(ctx).ToDouble();
            return double.IsFinite(d) ? d : null;
        }
        catch (Exception) { return null; }
    }
}
