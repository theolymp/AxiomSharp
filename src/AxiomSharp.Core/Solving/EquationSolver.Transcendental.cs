using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

public partial class EquationSolver
{
    /// <summary>
    /// Mixed transcendental equations $f(x) = 0$ (the variable occurs both inside and outside functions, as in $\sin x = x$): all real roots
    /// by the interval Newton method (<see cref="CertifiedRoots"/>), exact where a simple closed form is proved.
    /// </summary>
    /// <remarks>The result is exact if the list of roots is proved to be complete and every root has a closed form. Otherwise it is returned only
    /// if numerical roots are allowed. <c>null</c>: not a mixed equation, or no interval arithmetic for one of its functions.</remarks>
    private static SolutionResult? SolveMixedTranscendental(Expression f, string variable, bool allowNumerical)
    {
        if (!ContainsFunctionOf(f, variable) || PolynomialSolver.Coefficients(f, variable) is not null)
        {
            return null;
        }

        if (FunctionInversion.KernelKind(f, variable) is not null)
        {
            return null;
        }

        RealRootSet found;
        try { found = CertifiedRoots.Find(f, variable); }
        catch (Exception e) when (e is NotSupportedException or ArgumentException) { return null; }

        bool exact = found.IsComplete && found.Roots.All(r => r.Exact is not null);
        if (!exact && (!allowNumerical || found.Roots.IsEmpty && !found.IsComplete))
        {
            return null;
        }

        var steps = found.Roots.Select(r => $"{variable} = {r}: the only root in [{Show(r.Lower)}, {Show(r.Upper)}]").ToList();
        steps.Add(found.IsComplete ? "Interval arithmetic excludes every other real root" : "Other real roots are possible in " + string.Join(", ", found.Undecided.Select(u => $"[{Show(u.Lower, "-∞")}, {Show(u.Upper, "∞")}]")));
        foreach (var s in steps)
        {
            Steps.Add(s, rule: "interval Newton method");
        }

        return new SolutionResult([.. found.Roots.Select(r => r.ToExpression())], SolutionMethod.IntervalNewton, exact, [.. steps]) { IsComplete = found.IsComplete };
    }

    private static string Show(Rational? value, string infinity = "∞") => value is { } v ? v.IsInteger ? v.ToString() : v.ToDouble().ToString("R", System.Globalization.CultureInfo.InvariantCulture) : infinity;

    private static bool ContainsFunctionOf(Expression e, string variable) => e switch
    {
        FunctionExpression fn => fn.Argument.GetVariables().Contains(variable) || ContainsFunctionOf(fn.Argument, variable),
        PowerExpression p when !p.Exponent.IsConstant || p.Exponent is ConstantExpression { Value.IsInteger: false }
            => p.GetVariables().Contains(variable),
        _ => e.GetChildren().Any(c => ContainsFunctionOf(c, variable))
    };

    /// <summary>Symbolic derivative for the elementary functions of mixed equations, or <c>null</c>.</summary>
    internal static Expression? Derivative(Expression e, string x)
    {
        if (!e.GetVariables().Contains(x))
        {
            return Expression.Constant(Rational.Zero);
        }

        switch (e)
        {
            case VariableExpression: return Expression.Constant(Rational.One);
            case AddExpression a: return Combine(Derivative(a.Left, x), Derivative(a.Right, x), (p, q) => p + q);
            case SubtractExpression s: return Combine(Derivative(s.Left, x), Derivative(s.Right, x), (p, q) => p - q);
            case NegateExpression n: return Derivative(n.Operand, x) is { } dn ? -dn : null;
            case MultiplyExpression m:
                return Combine(Derivative(m.Left, x), Derivative(m.Right, x), (p, q) => p * m.Right + m.Left * q);
            case DivideExpression d:
                return Combine(Derivative(d.Left, x), Derivative(d.Right, x),
                    (p, q) => (p * d.Right - d.Left * q) / Expression.Pow(d.Right, Expression.Constant(new Rational(2))));
            case PowerExpression { Exponent: ConstantExpression { Value: var k } } p:
                return Derivative(p.Base, x) is { } db
                    ? Expression.Constant(k) * Expression.Pow(p.Base, Expression.Constant(k - 1)) * db
                    : null;
            case FunctionExpression fn:
                {
                    if (Derivative(fn.Argument, x) is not { } du)
                    {
                        return null;
                    }

                    var u = fn.Argument;
                    Expression? outer = fn.FunctionName switch
                    {
                        "sin" => Expression.Cos(u),
                        "cos" => -Expression.Sin(u),
                        "exp" => Expression.Exp(u),
                        "ln" or "log" => Expression.Constant(Rational.One) / u,
                        "sinh" => new FunctionExpression(KnownFunctions.Cosh, u),
                        "cosh" => new FunctionExpression(KnownFunctions.Sinh, u),
                        "tanh" => Expression.Constant(Rational.One) - Expression.Pow(fn, Expression.Constant(new Rational(2))),
                        "tan" => Expression.Constant(Rational.One) + Expression.Pow(fn, Expression.Constant(new Rational(2))),
                        "sqrt" => Expression.Constant(new Rational(1, 2)) / fn,
                        "arcsin" or "asin" => Expression.Constant(Rational.One) / Expression.Sqrt(Expression.Constant(Rational.One) - u * u),
                        "arccos" or "acos" => Expression.Constant(-Rational.One) / Expression.Sqrt(Expression.Constant(Rational.One) - u * u),
                        "lambertw" or "lambertwm" => Expression.Exp(-fn) / (Expression.Constant(Rational.One) + fn),
                        "arctan" or "atan" => Expression.Constant(Rational.One) / (Expression.Constant(Rational.One) + u * u),
                        _ => null
                    };
                    return outer is null ? null : outer * du;
                }
            default: return null;
        }
    }

    private static Expression? Combine(Expression? a, Expression? b, Func<Expression, Expression, Expression> op)
        => a is null || b is null ? null : op(a, b);
}
