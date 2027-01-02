#nullable enable

using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

public partial class EquationSolver
{
    /// <summary>
    /// $a F(g(x)) + b = 0$ with numbers $a \ne 0$, $b$, decided by what $F$ can reach: $\operatorname{erf}$ and $\tanh$ stay strictly
    /// between $-1$ and $1$, so $F(g) = c$ with $|c| \ge 1$ has no solution, whatever $g$ is. For $e^{g} = c \gt 0$ with a quotient
    /// $g$ of polynomials, $g = \ln c$ becomes $N(x) = 0$: a constant $N \ne 0$ proves that there is no solution ($e^{1/x} = 1$),
    /// a linear $N$ gives the only one. $\Gamma(g) = 0$ has no solution. <c>null</c> for every other equation.
    /// </summary>
    private static SolutionResult? SolveByRange(Expression equation, string variable)
    {
        if (LinearInKernel(equation, variable, f => f.FunctionName is KnownFunctions.Erf or KnownFunctions.Tanh or KnownFunctions.Exp or KnownFunctions.Gamma)
            is not ({ } kernel, var value))
        {
            return null;
        }

        if (kernel.FunctionName == KnownFunctions.Gamma)
        {
            return value.IsZero ? Proved([], "Γ(z) Γ(1 - z) = π / sin(π z) has no zero, so Γ is never 0: there is no solution") : null;
        }

        if (kernel.FunctionName != KnownFunctions.Exp)
        {
            return Rational.Abs(value) < Rational.One ? null
                : Proved([], $"{kernel.FunctionName} takes only values strictly between -1 and 1: there is no solution");
        }

        var g = kernel.Argument;
        if (value.Numerator.Sign <= 0 || AsFraction(g, variable) is not ({ } numerator, { } below)
            || !below.GetVariables().Contains(variable) || g.GetVariables().Count != 1)
        {
            return null;
        }

        var logarithm = value.IsOne ? Expression.Constant(Rational.Zero) : Expression.Log(Expression.Constant(value));
        var cleared = value.IsOne ? numerator : numerator - logarithm * below;
        if (PolynomialSolver.Coefficients(cleared.Expand().Simplify(), variable) is not { } coefficients)
        {
            return null;
        }

        // a coefficient whose sign is not decided could be 0
        var signs = coefficients.ToDictionary(c => c.Key, c => SignOfConstant(c.Value));
        if (signs.Values.Any(s => s is null))
        {
            return null;
        }

        int degree = signs.Where(s => s.Value != 0).Select(s => s.Key).DefaultIfEmpty(-1).Max();
        var constant = coefficients.GetValueOrDefault(0, Expression.Constant(Rational.Zero));
        if (degree == 0)
        {
            return Proved([], $"e^u = {value} means u = {logarithm}, which {g} never is");
        }

        if (degree != 1)
        {
            return null;
        }

        var root = (-constant / coefficients[1]).Simplify();
        var denominators = new List<Expression>();
        CollectDenominators(g, variable, denominators);
        var zeros = denominators.Select(d => IsZeroAt(d, variable, root)).ToList();
        if (!zeros.Contains(true) && zeros.Contains(null))
        {
            return null;
        }

        return zeros.Contains(true)
            ? Proved([], $"{g} = {logarithm} only at a pole: there is no solution")
            : Proved([root], $"e^u = {value} means {g} = {logarithm}");

        static SolutionResult Proved(ImmutableArray<Expression> roots, string step)
        {
            Steps.Add(step, null, rule: "range");
            return new SolutionResult(roots, SolutionMethod.InverseFunction, true, [step]) { IsComplete = true };
        }
    }

    // equation = a F(g) + b with one such function of the variable and numbers a != 0, b: the function and c = -b/a
    private static (FunctionExpression Kernel, Rational Value)? LinearInKernel(Expression equation, string variable,
        Func<FunctionExpression, bool> accepted)
    {
        FunctionExpression? kernel = null;
        Find(equation);
        if (kernel is null)
        {
            return null;
        }

        var t = Expression.Variable("\u2063t");
        var replaced = Substituted(equation);
        if (replaced.GetVariables().Contains(variable) || PolynomialSolver.Coefficients(replaced, t.Name) is not { } c
            || c.Any(k => k.Key > 1 && !k.Value.Simplify().IsZero)
            || c.GetValueOrDefault(1)?.Simplify() is not ConstantExpression { Value: { IsZero: false } a, IsApproximate: false }
            || (c.GetValueOrDefault(0)?.Simplify() ?? Expression.Constant(Rational.Zero)) is not ConstantExpression { IsApproximate: false } b)
        {
            return null;
        }

        return (kernel, -b.Value / a);

        void Find(Expression e)
        {
            if (kernel is null && e is FunctionExpression f && accepted(f) && f.Argument.GetVariables().Contains(variable))
            {
                kernel = f;
                return;
            }

            foreach (var child in e.GetChildren())
            {
                Find(child);
            }
        }

        Expression Substituted(Expression e)
        {
            if (e.Equals(kernel))
            {
                return t;
            }

            var children = e.GetChildren();
            return children.Count == 0 ? e : e.WithChildren([.. children.Select(Substituted)]);
        }
    }

    /// <summary>
    /// A product of factors that are defined for every real $x$, at least one of them $a \sin(px + q) + b$ or $a\cos(px+q)+b$:
    /// the solutions are the union of the solutions of the factors ($x \sin x = 0$). The other factors are polynomials with
    /// rational coefficients or such waves and $a e^{px+q} + b$. <c>null</c> for every other equation: a factor that is not
    /// defined everywhere could lose solutions of the others.
    /// </summary>
    private async Task<SolutionResult?> SolvePeriodicProductAsync(Expression equation, string variable, CancellationToken cancellationToken)
    {
        var factors = new List<Expression>();
        Split(equation);
        factors = [.. factors.Where(f => f is not ConstantExpression { Value.IsZero: false })];
        if (factors.Count < 2 || !factors.Any(f => Wave(f) is KnownFunctions.Sin or KnownFunctions.Cos)
            || !factors.All(f => f.GetVariables().Contains(variable)
                && (Wave(f) is not null || FunctionInversion.RationalPolynomial(f, variable) is not null)))
        {
            return null;
        }

        var roots = new List<Expression>();
        var steps = new List<string> { "A product is 0 where one of its factors is 0; every factor is defined everywhere" };
        var requirements = new List<Requirement>();
        var owners = ImmutableDictionary.CreateBuilder<Expression, ImmutableArray<Requirement>>();
        ImmutableDictionary<string, Expression>? conditions = null;
        foreach (var factor in factors.Distinct())
        {
            var found = Wave(factor) is null
                ? SolutionMethods.Polynomial(factor, variable)
                : await SolveCoreAsync(factor, variable, SolutionGoal.IsolateVariable, cancellationToken).ConfigureAwait(false);
            if (!found.IsExact || found.Method is SolutionMethod.None or SolutionMethod.NotAPolynomial or SolutionMethod.NoInvertibleFunction)
            {
                return null;
            }

            steps.Add($"{factor} = 0");
            steps.AddRange(found.TransformationSteps);
            roots.AddRange(found.Solutions.Where(s => Wave(factor) is not null || SystemDispatch.IsReal(s, factor)));
            requirements.AddRange(found.Requirements);
            foreach (var (root, own) in found.SolutionRequirements)
            {
                owners[root] = own;
            }

            conditions ??= found.Conditions;
        }

        // a single root that a family contains is not listed twice
        var families = roots.Where(r => r.GetVariables().Contains(FunctionInversion.PeriodParameter)).Distinct().ToList();
        var distinct = roots.Distinct().Where(r => families.Contains(r) || !families.Any(f => Contains(f, r))).ToImmutableArray();
        return new SolutionResult(distinct, SolutionMethod.InverseFunction, true, [.. steps], conditions)
        {
            Requirements = [.. requirements.Distinct()],
            SolutionRequirements = owners.ToImmutable(),
        };

        void Split(Expression e)
        {
            if (e is MultiplyExpression m)
            {
                Split(m.Left);
                Split(m.Right);
            }
            else if (e is SubtractExpression { Right.IsZero: true } s)
            {
                Split(s.Left);
            }
            else if (e is NegateExpression n)
            {
                Split(n.Operand);
            }
            else
            {
                factors.Add(e);
            }
        }

        // the function of a factor a F(p x + q) + b
        string? Wave(Expression factor)
            => LinearInKernel(factor, variable, f => f.FunctionName is KnownFunctions.Sin or KnownFunctions.Cos or KnownFunctions.Exp) is ({ } kernel, _)
                && FunctionInversion.RationalPolynomial(kernel.Argument, variable) is { } p && p.Keys.Max() == 1
                ? kernel.FunctionName : null;

        // whether x = family(k) has an integer solution k: proved by substituting it back
        bool Contains(Expression family, Expression point)
        {
            var k = Expression.Variable(FunctionInversion.PeriodParameter);
            var first = family.Substitute(k.Name, Expression.Constant(Rational.Zero));
            var period = (family.Substitute(k.Name, Expression.Constant(Rational.One)) - first).Simplify();
            try
            {
                var index = ((point - first) / period).Evaluate(40);
                var nearest = Expression.Constant(Rational.Floor(index + new Rational(1, 2)));
                return (family.Substitute(k.Name, nearest) - point).Simplify().IsZero;
            }
            catch (Exception ex) when (ex is ArithmeticException or ArgumentException or InvalidOperationException or NotSupportedException or KeyNotFoundException)
            {
                return false;
            }
        }
    }
}
