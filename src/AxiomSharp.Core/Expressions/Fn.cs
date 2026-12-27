namespace AxiomSharp.Core.Expressions;

/// <summary>
/// Short form for the standard functions: <c>Fn.Sin(x) * Fn.Exp(x)</c> instead of
/// <c>Expression.Sin(x) * Expression.Exp(x)</c>.
/// </summary>
/// <remarks>
/// Every member delegates to the <see cref="Expression"/> factory of the same name and builds the same tree;
/// <c>int</c> and <c>Rational</c> arguments convert implicitly (<c>Fn.Sqrt(2)</c>, <c>Fn.Exp(Rational.One)</c>).
/// Names match the function names of <c>FunctionRegistry</c>. The natural logarithm is
/// <see cref="Ln"/> (alias <see cref="Log(Expression)"/>), canonical function name <c>ln</c>.
/// Min/Max are not offered: functions in the expression tree take a single argument.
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
}
