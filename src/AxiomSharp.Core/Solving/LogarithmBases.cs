using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// The logarithms to a fixed base as natural logarithms, $\log_{10} u = \ln u / \ln 10$ and $\log_2 u = \ln u / \ln 2$.
/// Both sides are defined for the same $u$, so the solvers, which know the rules of $\ln$, can work on the rewritten form.
/// </summary>
internal static class LogarithmBases
{
    /// <summary>
    /// Rewrites every fixed-base logarithm if <paramref name="variable"/> occurs inside some logarithm; constants such as
    /// $\log_{10} 2$ then combine with the others. Other equations keep their form.
    /// </summary>
    public static Expression Natural(Expression e, string variable) => InLogarithm(e, variable) ? Rewrite(e) : e;

    private static bool InLogarithm(Expression e, string variable)
        => e is FunctionExpression f && (f.FunctionName is KnownFunctions.Ln or "log" || Base(f.FunctionName) is not null)
            ? f.Argument.GetVariables().Contains(variable)
            : e.GetChildren().Any(c => InLogarithm(c, variable));

    private static Expression Rewrite(Expression e)
    {
        var children = e.GetChildren();
        if (children.Count == 0)
        {
            return e;
        }

        var mapped = children.Select(Rewrite).ToList();
        var result = mapped.SequenceEqual(children) ? e : e.WithChildren(mapped);
        return result is FunctionExpression f && Base(f.FunctionName) is { } b
            ? Expression.Log(f.Argument, Expression.Constant(b))
            : result;
    }

    private static int? Base(string function) => function switch
    {
        KnownFunctions.Log10 or "lg" => 10,
        KnownFunctions.Log2 or "ld" or "lb" => 2,
        _ => null,
    };
}
