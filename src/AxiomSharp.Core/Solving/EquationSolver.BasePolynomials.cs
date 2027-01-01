#nullable enable

using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

public partial class EquationSolver
{
    /// <summary>
    /// A polynomial of degree two or more in one logarithm with a base: with $t = \log_b u$ the roots $t_i$ are found
    /// with rational coefficients, then $u = b^{t_i}$, so $\log_2^2 x = 4$ gives $4$ and $\frac14$. <c>null</c> if the
    /// equation does not have this shape.
    /// </summary>
    private async Task<SolutionResult?> SolveInBaseLogarithmAsync(Expression equation, string variable, SolutionGoal goal, CancellationToken cancellationToken)
    {
        const string t = "\u2063t";
        var unknown = Expression.Variable(t);
        (Expression Argument, Rational Base)? kernel = null;
        var replaced = Replaced(equation);
        if (kernel is not var (u, b) || !replaced.GetVariables().SetEquals([t])
            || PolynomialSolver.Coefficients(replaced, t) is not { } coefficients || coefficients.Keys.DefaultIfEmpty().Max() < 2
            || PolynomialSolver.Solve(replaced, t) is not { IsExact: true, Roots.IsEmpty: false } inner)
        {
            return null;
        }

        // t is real where the logarithm is defined: drop the other roots, if a certified count confirms which are real
        var real = inner.Roots.Where(r => SystemDispatch.IsReal(r, replaced)).Distinct().ToList();
        if (real.Count < inner.Roots.Distinct().Count()
            && !(real.Count == 0 && FunctionInversion.HasNegativeDiscriminant(replaced, t))
            && (CertifiedRoots.Find(replaced, t) is not { IsComplete: true } count || count.Roots.Length != real.Count))
        {
            return null;
        }

        if (real.Count == 0)
        {
            var none = $"t = log_{b}({u}) solves {Shown()} = 0, which has no real root: no solution";
            Steps.Add(none, rule: "substitution");
            return new SolutionResult([], SolutionMethod.LogarithmSubstitution, true, [none]);
        }

        // the marker that keeps t apart from the user's symbols is not shown
        string Shown() => replaced.ToString().Replace("\u2063", string.Empty, StringComparison.Ordinal);

        var solutions = new List<Expression>();
        var steps = new List<string> { $"t = log_{b}({u}) solves {Shown()} = 0: t ∈ {{{string.Join(", ", real)}}}" };
        foreach (var root in real)
        {
            var exponent = root.Simplify();
            var value = exponent is ConstantExpression { Value: { IsInteger: true } n } && Rational.Abs(n) <= 4096
                ? Expression.Constant(Rational.Pow(b, (int)n.Numerator))
                : Expression.Pow(Expression.Constant(b), exponent);
            steps.Add($"{u} = {ExpressionText.Base(b)}^({exponent}) = {value}");
            if (u is VariableExpression)
            {
                solutions.Add(value);
                continue;
            }

            var sub = await SolveCoreAsync(u - value, variable, goal, cancellationToken).ConfigureAwait(false);
            if (!sub.IsExact || sub.Solutions.IsEmpty)
            {
                return null;
            }

            solutions.AddRange(sub.Solutions);
        }

        foreach (var s in steps)
        {
            Steps.Add(s, rule: "substitution");
        }

        return new SolutionResult([.. solutions.Distinct()], SolutionMethod.LogarithmSubstitution, true, [.. steps]);

        // every ln u / ln b with the same u and b becomes t; a different one leaves the variable in place
        Expression Replaced(Expression e)
        {
            if (e is DivideExpression
                {
                    Left: FunctionExpression { FunctionName: KnownFunctions.Ln } top,
                    Right: FunctionExpression { FunctionName: KnownFunctions.Ln, Argument: ConstantExpression { Value: var found } },
                }
                && top.Argument.GetVariables().Contains(variable) && found > Rational.Zero && found != Rational.One)
            {
                kernel ??= (top.Argument, found);
                return kernel.Value.Base == found && kernel.Value.Argument.Equals(top.Argument) ? unknown : e;
            }

            var children = e.GetChildren();
            if (children.Count == 0)
            {
                return e;
            }

            var mapped = children.Select(Replaced).ToList();
            return mapped.SequenceEqual(children) ? e : e.WithChildren(mapped);
        }
    }
}
