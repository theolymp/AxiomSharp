#nullable enable

using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Core.Solving;

/// <summary>A root of an irreducible cubic in closed form (radicals or trigonometric form) with a rational approximation.</summary>
/// <param name="Value">The root as an expression; a non-real root is $\operatorname{Re} + \operatorname{Im}\cdot i$ with the variable <c>i</c>.</param>
/// <param name="RealPart">$\operatorname{Re}\rho$ as a real expression.</param>
/// <param name="ImaginaryPart">$\operatorname{Im}\rho$ as a real expression (the constant $0$ for a real root).</param>
/// <param name="Approximation">
/// $\rho$ rounded to the requested number of decimals; a part below about $10^{-5}$ keeps that many digits relative to its size.
/// </param>
public sealed record CubicRoot(Expression Value, Expression RealPart, Expression ImaginaryPart, ComplexOf<Rational> Approximation)
{
    /// <summary><c>true</c> for a real root.</summary>
    public bool IsReal => ImaginaryPart is ConstantExpression { Value.IsZero: true };
}

/// <summary>
/// Closed forms of the roots of an irreducible cubic $a_3x^3 + a_2x^2 + a_1x + a_0$ with rational coefficients.
/// </summary>
/// <remarks>
/// <para>With $x = y - \frac{a_2}{3a_3}$ the cubic becomes $y^3 + py + q$ with
/// $p = \frac{3a_3a_1 - a_2^2}{3a_3^2}$, $q = \frac{2a_2^3 - 9a_3a_2a_1 + 27a_3^2a_0}{27a_3^3}$; let $\Delta = \frac{q^2}{4} + \frac{p^3}{27}$.</para>
/// <para>For $\Delta \gt 0$ (one real root and a complex pair) Cardano's formula gives, with the real cube roots
/// $u = \sqrt[3]{-q/2 + \sqrt\Delta}$ and $v = \sqrt[3]{-q/2 - \sqrt\Delta}$,</para>
/// $$ y_0 = u + v, \qquad y_{1,2} = -\frac{u + v}{2} \pm i\,\frac{\sqrt3}{2}(u - v) . $$
/// <para>For $\Delta \lt 0$ (three real roots, the <i>casus irreducibilis</i>, where Cardano's formula needs cube roots of
/// non-real numbers) the trigonometric form is used:</para>
/// $$ y_k = 2\sqrt{-\tfrac p3}\,\cos\left(\tfrac13\arccos\left(\tfrac{3q}{2p}\sqrt{-\tfrac3p}\right) - \tfrac{2\pi k}{3}\right), \qquad k = 0, 1, 2 . $$
/// <para>$\Delta = 0$ means a repeated root, which is then rational, so it does not occur for an irreducible cubic.</para>
/// </remarks>
public static class CubicFormula
{
    private static Expression C(Rational r) => Expression.Constant(r);

    /// <summary>$\sqrt[3]{r}$ for a rational $r$: a constant if the cube root is rational, otherwise <c>cbrt(r)</c>.</summary>
    private static Expression CubeRoot(Rational r)
    {
        if (r.IsZero)
        {
            return C(Rational.Zero);
        }

        var root = RationalMath.Root(r, 3, 20);
        return root * root * root == r ? C(root) : Expression.Function("cbrt", C(r));
    }

    /// <summary>
    /// The three roots of the irreducible cubic $\sum_{k=0}^{3} c_kx^k$ (coefficients ascending) in closed form: the real root(s) first
    /// (ascending), then the complex pair with positive imaginary part first.
    /// </summary>
    /// <exception cref="ArgumentException">The polynomial is not a cubic or has a rational root.</exception>
    public static ImmutableArray<CubicRoot> Roots(IReadOnlyList<Rational> coefficients, int digits = 30)
    {
        ArgumentNullException.ThrowIfNull(coefficients);
        var poly = Polynomial.Of(coefficients);
        if (poly.Degree != 3)
        {
            throw new ArgumentException("The polynomial must have degree 3.", nameof(coefficients));
        }

        Rational a3 = poly[3], a2 = poly[2], a1 = poly[1], a0 = poly[0];
        var p = (3 * a3 * a1 - a2 * a2) / (3 * a3 * a3);
        var q = (2 * a2 * a2 * a2 - 9 * a3 * a2 * a1 + 27 * a3 * a3 * a0) / (27 * a3 * a3 * a3);
        var delta = q * q / 4 + p * p * p / 27;
        if (PolynomialRoots.Factor(coefficients).Factors.Any(f => f.Degree == 1))
        {
            throw new ArgumentException("The cubic has a rational root and is not irreducible.", nameof(coefficients));
        }

        if (delta.IsZero)
        {
            throw new ArgumentException("The cubic has a repeated (hence rational) root.", nameof(coefficients));
        }

        var shift = -a2 / (3 * a3);
        Expression Shift(Expression y) => (shift.IsZero ? y : y + C(shift)).Simplify();
        var result = new List<CubicRoot>();
        if (delta.IsPositive)
        {
            var (k, d) = PolynomialRoots.SqrtParts(delta);
            Expression sqrtDelta = d.IsOne ? C(k) : k.IsOne ? Expression.Sqrt(C(d)) : C(k) * Expression.Sqrt(C(d));
            var uExpr = d.IsOne ? CubeRoot(-q / 2 + k) : Expression.Function("cbrt", (C(-q / 2) + sqrtDelta).Simplify());
            var vExpr = d.IsOne ? CubeRoot(-q / 2 - k) : Expression.Function("cbrt", (C(-q / 2) - sqrtDelta).Simplify());
            var real = Shift(uExpr + vExpr);
            var sigma = Shift(-(uExpr + vExpr) / C(2));
            var omega = (Expression.Sqrt(C(3)) / C(2) * (uExpr - vExpr)).Simplify();
            var (r0, re, im) = CardanoValues(poly, delta, q, shift, digits);
            var i = Expression.Variable("i");
            result.Add(new CubicRoot(real, real, C(Rational.Zero), new ComplexOf<Rational>(r0)));
            result.Add(new CubicRoot(sigma + omega * i, sigma, omega, new ComplexOf<Rational>(re, im)));
            result.Add(new CubicRoot(sigma - omega * i, sigma, (-omega).Simplify(), new ComplexOf<Rational>(re, -im)));
            Steps.Add("Irreducible cubic with Δ = q²/4 + p³/27 > 0: one real root and a complex pair (Cardano's formula)", null, "Cardano's formula");
            return [.. result];
        }
        var radius = C(2) * Expression.Sqrt(C(-p / 3));
        var phiExpr = Expression.Function("arccos", (C(3 * q / (2 * p)) * Expression.Sqrt(C(-3 / p))).Simplify()) / C(3);
        var values = TrigonometricValues(poly, p, q, shift, digits);
        for (int k = 0; k < 3; k++)
        {
            var expr = Shift(radius * (k == 0 ? Expression.Cos(phiExpr) : Expression.Cos(phiExpr - C(new Rational(2 * k, 3)) * Expression.Pi)));
            result.Add(new CubicRoot(expr, expr, C(Rational.Zero), new ComplexOf<Rational>(values[k])));
        }
        result.Sort((x, y) => x.Approximation.Re.CompareTo(y.Approximation.Re));
        Steps.Add("Irreducible cubic with Δ = q²/4 + p³/27 < 0: three real roots (trigonometric form)", null, "trigonometric method");
        return [.. result];
    }

    /// <summary>The real root and the real and imaginary part of the complex pair ($\Delta \gt 0$), at a precision that resolves tiny values.</summary>
    private static (Rational Real, Rational Re, Rational Im) CardanoValues(
        Polynomial<Rational> poly, Rational delta, Rational q, Rational shift, int digits)
    {
        // the cancellation in u + v + shift can swallow a tiny root: double the precision until the residual confirms all digits
        for (int w = Math.Max(digits, 0) + 10; ; w = checked(2 * w))
        {
            var s = RationalMath.Sqrt(delta, w);
            var u = RationalMath.Root(-q / 2 + s, 3, w);
            var v = RationalMath.Root(-q / 2 - s, 3, w);
            var real = u + v + shift;
            var re = -(u + v) / 2 + shift;
            var im = RationalMath.Sqrt(3, w) / 2 * (u - v);
            if (IsAccurate(poly, new ComplexOf<Rational>(real), digits)
                && !im.IsZero && IsAccurate(poly, new ComplexOf<Rational>(re, im), digits))
            {
                return (RationalMath.RoundRelative(real, digits), RationalMath.RoundRelative(re, digits), RationalMath.RoundRelative(im, digits));
            }
        }
    }

    /// <summary>The three real roots ($\Delta \lt 0$) in the order $k = 0, 1, 2$, at a precision that resolves tiny values.</summary>
    private static Rational[] TrigonometricValues(Polynomial<Rational> poly, Rational p, Rational q, Rational shift, int digits)
    {
        for (int w = Math.Max(digits, 0) + 10; ; w = checked(2 * w))
        {
            var argument = 3 * q / (2 * p) * RationalMath.Sqrt(-3 / p, w);
            if (Rational.Abs(argument) > Rational.One)
            {
                argument = argument.IsNegative ? Rational.NegativeOne : Rational.One;     // rounding next to a double root
            }

            var radius = 2 * RationalMath.Sqrt(-p / 3, w);
            var phi = RationalMath.Acos(argument, w) / 3;
            var pi = RationalMath.Pi(w);
            var values = Enumerable.Range(0, 3)
                .Select(k => radius * RationalMath.Cos(phi - new Rational(2 * k, 3) * pi, w) + shift)
                .ToArray();
            if (values.All(x => IsAccurate(poly, new ComplexOf<Rational>(x), digits)))
            {
                return [.. values.Select(x => RationalMath.RoundRelative(x, digits))];
            }
        }
    }

    /// <summary>
    /// Some root lies within $3|f(z)/f'(z)|$ of $z$ (since $f'/f = \sum 1/(z - \rho_i)$); requires this distance to be below
    /// $10^{-\text{digits}}$, and below that fraction of each non-zero part of $z$ that is smaller than 1.
    /// </summary>
    private static bool IsAccurate(Polynomial<Rational> poly, ComplexOf<Rational> z, int digits)
    {
        if (z.Re.IsZero)
        {
            return false;       // neither a root nor the real part of a root of an irreducible cubic is 0
        }

        var size = Rational.Abs(z.Re) < Rational.One ? Rational.Abs(z.Re) : Rational.One;
        if (!z.Im.IsZero)
        {
            size = Rational.Abs(z.Im) < size ? Rational.Abs(z.Im) : size;
        }

        ComplexOf<Rational> T(Rational c) => new(c);
        var f = ((T(poly[3]) * z + T(poly[2])) * z + T(poly[1])) * z + T(poly[0]);
        var d = (T(3 * poly[3]) * z + T(2 * poly[2])) * z + T(poly[1]);
        var bound = size / Rational.Pow(10, Math.Max(digits, 0) + 1);
        return 9 * (f.Re * f.Re + f.Im * f.Im) <= bound * bound * (d.Re * d.Re + d.Im * d.Im);
    }
}
