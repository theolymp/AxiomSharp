using System.Globalization;

namespace AxiomSharp.Core.Expressions;

/// <summary>
/// Short form for the standard functions: <c>Fn.Sin(x) * Fn.Exp(x)</c> instead of
/// <c>Expression.Sin(x) * Expression.Exp(x)</c>.
/// </summary>
/// <remarks>
/// Every member delegates to the <see cref="Expression"/> factory of the same name and builds the same tree;
/// <c>int</c> and <c>Rational</c> arguments convert implicitly (<c>Fn.Sqrt(2)</c>, <c>Fn.Exp(Rational.One)</c>).
/// Names match the function names of <c>FunctionRegistry</c> (constants in <see cref="KnownFunctions"/>). Members for
/// special functions build the node in Core; evaluating them needs the package that computes them
/// (<c>AxiomSharp.AdvancedFunctions</c>, for the step and impulse functions <c>AxiomSharp.Calculus</c>). The natural logarithm is
/// <see cref="Ln"/> (alias <see cref="Log(Expression)"/>), canonical function name <c>ln</c>.
/// Functions of several arguments build a <see cref="MultiArgFunctionExpression"/>; Min and Max are members of
/// <c>Expression</c> in the Calculus module.
/// There is no complex unit in Core; use the complex-analysis types of the Calculus module.
/// </remarks>
public static class Fn
{
    /// <summary>The constant $\pi$.</summary>
    public static Expression Pi => Expression.Pi;

    /// <summary>Euler's number $e$.</summary>
    public static Expression E => Expression.E;

    /// <summary>$\sin x$.</summary>
    public static Expression Sin(Expression x) => Expression.Sin(x);

    /// <summary>$\cos x$.</summary>
    public static Expression Cos(Expression x) => Expression.Cos(x);

    /// <summary>$\tan x$.</summary>
    public static Expression Tan(Expression x) => Expression.Tan(x);

    /// <summary>$\arcsin x$.</summary>
    public static Expression Asin(Expression x) => Expression.Asin(x);

    /// <summary>$\arccos x$.</summary>
    public static Expression Acos(Expression x) => Expression.Acos(x);

    /// <summary>$\arctan x$.</summary>
    public static Expression Atan(Expression x) => Expression.Atan(x);

    /// <summary>Lambert $W_0(x)$, the principal branch of $w e^w = x$.</summary>
    public static Expression LambertW(Expression x) => Expression.LambertW(x);

    /// <summary>Lambert $W_{-1}(x)$, the lower real branch of $w e^w = x$.</summary>
    public static Expression LambertWm1(Expression x) => Expression.LambertWm1(x);

    /// <summary>The polylogarithm $\operatorname{Li}_s(x)$ of integer order, see <see cref="Expression.PolyLog"/>.</summary>
    public static Expression PolyLog(int order, Expression x) => Expression.PolyLog(order, x);

    /// <summary>$\sinh x$.</summary>
    public static Expression Sinh(Expression x) => Expression.Sinh(x);

    /// <summary>$\cosh x$.</summary>
    public static Expression Cosh(Expression x) => Expression.Cosh(x);

    /// <summary>$\tanh x$.</summary>
    public static Expression Tanh(Expression x) => Expression.Tanh(x);

    /// <summary>$e^x$.</summary>
    public static Expression Exp(Expression x) => Expression.Exp(x);

    /// <summary>Natural logarithm $\ln x$.</summary>
    public static Expression Ln(Expression x) => Expression.Log(x);

    /// <summary>Natural logarithm, same as <see cref="Ln"/>.</summary>
    public static Expression Log(Expression x) => Expression.Log(x);

    /// <summary>Logarithm to base <paramref name="base"/>, $\log_b x = \ln x / \ln b$.</summary>
    public static Expression Log(Expression x, Expression @base) => Expression.Log(x, @base);

    /// <summary>$\sqrt{x}$.</summary>
    public static Expression Sqrt(Expression x) => Expression.Sqrt(x);

    /// <summary>The $n$-th root $x^{1/n}$.</summary>
    public static Expression Root(Expression x, Expression n) => Expression.Root(x, n);

    /// <summary>$x^y$.</summary>
    public static Expression Pow(Expression x, Expression y) => Expression.Pow(x, y);

    /// <summary>$|x|$.</summary>
    public static Expression Abs(Expression x) => Expression.Abs(x);

    /// <summary>$\lfloor x \rfloor$.</summary>
    public static Expression Floor(Expression x) => Expression.Floor(x);

    /// <summary>$\lceil x \rceil$.</summary>
    public static Expression Ceiling(Expression x) => Expression.Ceiling(x);

    /// <summary>$\operatorname{sgn} x$.</summary>
    public static Expression Sign(Expression x) => Expression.Sign(x);

    /// <summary>$\cot x = \cos x/\sin x$.</summary>
    public static Expression Cot(Expression x) => new FunctionExpression(KnownFunctions.Cot, x);

    /// <summary>$\sec x = 1/\cos x$.</summary>
    public static Expression Sec(Expression x) => new FunctionExpression(KnownFunctions.Sec, x);

    /// <summary>$\csc x = 1/\sin x$.</summary>
    public static Expression Csc(Expression x) => new FunctionExpression(KnownFunctions.Csc, x);

    /// <summary>$\operatorname{arccot} x$ with values in $(0, \pi)$.</summary>
    public static Expression Acot(Expression x) => new FunctionExpression(KnownFunctions.Acot, x);

    /// <summary>$\operatorname{arcsec} x = \arccos(1/x)$, $|x| \ge 1$.</summary>
    public static Expression Asec(Expression x) => new FunctionExpression(KnownFunctions.Asec, x);

    /// <summary>$\operatorname{arccsc} x = \arcsin(1/x)$, $|x| \ge 1$.</summary>
    public static Expression Acsc(Expression x) => new FunctionExpression(KnownFunctions.Acsc, x);

    /// <summary>$\coth x$, $x \ne 0$.</summary>
    public static Expression Coth(Expression x) => new FunctionExpression(KnownFunctions.Coth, x);

    /// <summary>$\operatorname{sech} x = 1/\cosh x$.</summary>
    public static Expression Sech(Expression x) => new FunctionExpression(KnownFunctions.Sech, x);

    /// <summary>$\operatorname{csch} x = 1/\sinh x$, $x \ne 0$.</summary>
    public static Expression Csch(Expression x) => new FunctionExpression(KnownFunctions.Csch, x);

    /// <summary>$\operatorname{arsinh} x$.</summary>
    public static Expression Asinh(Expression x) => new FunctionExpression(KnownFunctions.Asinh, x);

    /// <summary>$\operatorname{arcosh} x$, $x \ge 1$.</summary>
    public static Expression Acosh(Expression x) => new FunctionExpression(KnownFunctions.Acosh, x);

    /// <summary>$\operatorname{artanh} x$, $|x| \lt 1$.</summary>
    public static Expression Atanh(Expression x) => new FunctionExpression(KnownFunctions.Atanh, x);

    /// <summary>$\operatorname{arcoth} x = \operatorname{artanh}(1/x)$, $|x| \gt 1$.</summary>
    public static Expression Acoth(Expression x) => new FunctionExpression(KnownFunctions.Acoth, x);

    /// <summary>$\operatorname{arsech} x = \operatorname{arcosh}(1/x)$, $0 \lt x \le 1$.</summary>
    public static Expression Asech(Expression x) => new FunctionExpression(KnownFunctions.Asech, x);

    /// <summary>$\operatorname{arcsch} x = \operatorname{arsinh}(1/x)$, $x \ne 0$.</summary>
    public static Expression Acsch(Expression x) => new FunctionExpression(KnownFunctions.Acsch, x);

    /// <summary>The real cube root $\sqrt[3]{x}$.</summary>
    public static Expression Cbrt(Expression x) => new FunctionExpression(KnownFunctions.Cbrt, x);

    /// <summary>$\log_{10} x$, $x \gt 0$.</summary>
    public static Expression Log10(Expression x) => new FunctionExpression(KnownFunctions.Log10, x);

    /// <summary>$\log_2 x$, $x \gt 0$.</summary>
    public static Expression Log2(Expression x) => new FunctionExpression(KnownFunctions.Log2, x);

    /// <summary>The nearest integer; a half goes to the even neighbour.</summary>
    public static Expression Round(Expression x) => new FunctionExpression(KnownFunctions.Round, x);

    /// <summary>The fractional part $x - \lfloor x \rfloor$.</summary>
    public static Expression Fraction(Expression x) => new FunctionExpression(KnownFunctions.Fraction, x);

    /// <summary>The step $u(x)$: 0 for $x \lt 0$, else 1.</summary>
    public static Expression Heaviside(Expression x) => new FunctionExpression(KnownFunctions.Heaviside, x);

    /// <summary>The Dirac delta $\delta(x)$.</summary>
    public static Expression Delta(Expression x) => new FunctionExpression(KnownFunctions.Delta, x);

    /// <summary>The rectangle $\operatorname{rect} x$ of width 1 around 0.</summary>
    public static Expression Rect(Expression x) => new FunctionExpression(KnownFunctions.Rect, x);

    /// <summary>$\delta[x]$: 1 for $x = 0$, else 0.</summary>
    public static Expression Kronecker(Expression x) => new FunctionExpression(KnownFunctions.Kronecker, x);

    /// <summary>$\Gamma(x)$, poles at $0, -1, -2, \dots$</summary>
    public static Expression Gamma(Expression x) => new FunctionExpression(KnownFunctions.Gamma, x);

    /// <summary>$\ln\Gamma(x)$, $x \gt 0$.</summary>
    public static Expression LnGamma(Expression x) => new FunctionExpression(KnownFunctions.LnGamma, x);

    /// <summary>$\psi(x) = \Gamma\'(x)/\Gamma(x)$.</summary>
    public static Expression Digamma(Expression x) => new FunctionExpression(KnownFunctions.Digamma, x);

    /// <summary>$x! = \Gamma(x + 1)$.</summary>
    public static Expression Factorial(Expression x) => new FunctionExpression(KnownFunctions.Factorial, x);

    /// <summary>The Riemann zeta function $\zeta(x)$, pole at 1.</summary>
    public static Expression Zeta(Expression x) => new FunctionExpression(KnownFunctions.Zeta, x);

    /// <summary>The error function $\operatorname{erf} x$.</summary>
    public static Expression Erf(Expression x) => new FunctionExpression(KnownFunctions.Erf, x);

    /// <summary>$\operatorname{erfc} x = 1 - \operatorname{erf} x$.</summary>
    public static Expression Erfc(Expression x) => new FunctionExpression(KnownFunctions.Erfc, x);

    /// <summary>$\operatorname{erfi} x = -i\,\operatorname{erf}(ix)$.</summary>
    public static Expression Erfi(Expression x) => new FunctionExpression(KnownFunctions.Erfi, x);

    /// <summary>The inverse of erf, $|x| \lt 1$.</summary>
    public static Expression InverseErf(Expression x) => new FunctionExpression(KnownFunctions.InverseErf, x);

    /// <summary>The exponential integral $\operatorname{Ei} x$, $x \ne 0$.</summary>
    public static Expression Ei(Expression x) => new FunctionExpression(KnownFunctions.Ei, x);

    /// <summary>The logarithmic integral $\operatorname{li} x$, $x \ge 0$, $x \ne 1$.</summary>
    public static Expression Li(Expression x) => new FunctionExpression(KnownFunctions.Li, x);

    /// <summary>$\operatorname{Si} x = \int_0^x \sin t/t\,dt$.</summary>
    public static Expression Si(Expression x) => new FunctionExpression(KnownFunctions.Si, x);

    /// <summary>The cosine integral $\operatorname{Ci} x$, $x \gt 0$.</summary>
    public static Expression Ci(Expression x) => new FunctionExpression(KnownFunctions.Ci, x);

    /// <summary>$\operatorname{Cin} x = \int_0^x (1 - \cos t)/t\,dt$.</summary>
    public static Expression Cin(Expression x) => new FunctionExpression(KnownFunctions.Cin, x);

    /// <summary>The complete elliptic integral $K(k)$ with modulus $k$, $|k| \lt 1$.</summary>
    public static Expression EllipticK(Expression x) => new FunctionExpression(KnownFunctions.EllipticK, x);

    /// <summary>The complete elliptic integral $E(k)$ with modulus $k$, $|k| \le 1$.</summary>
    public static Expression EllipticE(Expression x) => new FunctionExpression(KnownFunctions.EllipticE, x);

    /// <summary>The angle of the point $(x, y)$ in $(-\pi, \pi]$; the ordinate comes first.</summary>
    public static Expression Atan2(Expression y, Expression x)
        => new MultiArgFunctionExpression(KnownFunctions.Atan2, [y, x]);

    /// <summary>The beta function $B(a, b) = \Gamma(a)\Gamma(b)/\Gamma(a+b)$.</summary>
    public static Expression Beta(Expression a, Expression b)
        => new MultiArgFunctionExpression(KnownFunctions.Beta, [a, b]);

    /// <summary>
    /// $\psi^{(m)}(x)$: <c>digamma</c> for $m = 0$, <c>polygamma{m}</c> for a number $m$ from 1 to 20, otherwise
    /// <c>polygamma(m, x)</c>.
    /// </summary>
    public static Expression Polygamma(Expression m, Expression x)
    {
        ArgumentNullException.ThrowIfNull(m);
        if (Order(m) is not { } order)
        {
            return new MultiArgFunctionExpression(KnownFunctions.Polygamma, [m, x]);
        }

        ArgumentOutOfRangeException.ThrowIfNegative(order, nameof(m));
        return order == 0 ? Digamma(x)
            : order <= 20 ? new FunctionExpression(KnownFunctions.Polygamma + order.ToString(CultureInfo.InvariantCulture), x)
            : new MultiArgFunctionExpression(KnownFunctions.Polygamma, [m, x]);
    }

    /// <summary>Bessel function $J_n(x)$ (first kind): <c>besselj{n}</c> for a number $n$ from 0 to 20, otherwise <c>besselj(n, x)</c>.</summary>
    public static Expression BesselJ(Expression n, Expression x)
        => Bessel(KnownFunctions.BesselJ, n, x);

    /// <summary>Bessel function $Y_n(x)$ (second kind): <c>bessely{n}</c> for a number $n$ from 0 to 20, otherwise <c>bessely(n, x)</c>.</summary>
    public static Expression BesselY(Expression n, Expression x)
        => Bessel(KnownFunctions.BesselY, n, x);

    /// <summary>Bessel function $I_n(x)$ (first kind, modified): <c>besseli{n}</c> for a number $n$ from 0 to 20, otherwise <c>besseli(n, x)</c>.</summary>
    public static Expression BesselI(Expression n, Expression x)
        => Bessel(KnownFunctions.BesselI, n, x);

    /// <summary>Bessel function $K_n(x)$ (second kind, modified): <c>besselk{n}</c> for a number $n$ from 0 to 20, otherwise <c>besselk(n, x)</c>.</summary>
    public static Expression BesselK(Expression n, Expression x)
        => Bessel(KnownFunctions.BesselK, n, x);

    /// <summary>The incomplete elliptic integral $F(\varphi, k)$ with modulus $k$.</summary>
    public static Expression EllipticF(Expression phi, Expression k)
        => new MultiArgFunctionExpression(KnownFunctions.EllipticF, [phi, k]);

    /// <summary>The incomplete elliptic integral $E(\varphi, k)$ with modulus $k$.</summary>
    public static Expression EllipticE(Expression phi, Expression k)
        => new MultiArgFunctionExpression(KnownFunctions.EllipticE, [phi, k]);

    /// <summary>The incomplete elliptic integral $\Pi(n; \varphi, k)$.</summary>
    public static Expression EllipticPi(Expression n, Expression phi, Expression k)
        => new MultiArgFunctionExpression(KnownFunctions.EllipticPi, [n, phi, k]);

    /// <summary>Kummer's function ${}_1F_1(a; c; x)$.</summary>
    public static Expression Hypergeometric1F1(Expression a, Expression c, Expression x)
        => new MultiArgFunctionExpression(KnownFunctions.Hypergeometric1F1, [a, c, x]);

    /// <summary>Gauss's function ${}_2F_1(a, b; c; x)$.</summary>
    public static Expression Hypergeometric2F1(Expression a, Expression b, Expression c, Expression x)
        => new MultiArgFunctionExpression(KnownFunctions.Hypergeometric2F1, [a, b, c, x]);

    private static int? Order(Expression e) => e is ConstantExpression { Value: var q } && q.IsInteger
        && q >= -10_000 && q <= 10_000 ? (int)q.Numerator : null;

    private static Expression Bessel(string name, Expression n, Expression x)
    {
        ArgumentNullException.ThrowIfNull(n);
        return Order(n) is >= 0 and <= 20 and var order
            ? new FunctionExpression(name + order.ToString(CultureInfo.InvariantCulture), x)
            : new MultiArgFunctionExpression(name, [n, x]);
    }
}
