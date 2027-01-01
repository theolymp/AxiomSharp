#nullable enable

using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// Readable closed forms for solutions: a rational factor or a divisor $\pi$ in front of a sum is distributed over it,
/// $-\frac12\left(-\frac{\pi}{6} - 2k\pi\right) = \frac{\pi}{12} + k\pi$, a divisor $q\pi$ divides term by term, $\frac{1/2\,\pi + 1}{\pi/3} = \frac32 + \frac{3}{\pi}$, and in a family over all integers $k$ whose
/// period terms are all negative, $k$ is replaced by $-k$. The set of values stays the same. Expressions with a free
/// symbol other than the period index keep their factored form.
/// </summary>
internal static class SolutionForms
{
    private const int MaxTerms = 32;

    private sealed record Term(Rational Coefficient, ImmutableList<Expression> Factors, int PiBelow = 0);

    public static EquationSolver.SolutionResult Apply(EquationSolver.SolutionResult result)
    {
        var k = FunctionInversion.PeriodParameter;
        if (result.Solutions.IsDefaultOrEmpty)
        {
            return result;
        }

        bool periodic = result.Conditions?.ContainsKey(k) == true;
        // a restriction such as k >= 0 pins the sign of the index
        bool free = periodic && !result.Requirements.Concat(result.SolutionRequirements.Values.SelectMany(v => v))
            .Any(q => q.Condition.ToString().Split([' ', '(', ')']).Contains(k));
        var solutions = result.Solutions.Select(s => Tidy(s, periodic ? k : null, free)).ToImmutableArray();
        if (solutions.SequenceEqual(result.Solutions))
        {
            return result;
        }

        var owned = result.SolutionRequirements;
        var steps = result.TransformationSteps;
        for (int i = 0; i < solutions.Length; i++)
        {
            var old = result.Solutions[i];
            if (solutions[i].Equals(old))
            {
                continue;
            }

            // steps that quote a solution, such as the condition of a tangent, show the same form
            string form = solutions[i].ToString()!;
            if (solutions[i] is AddExpression or SubtractExpression)
            {
                form = $"({form})"; // it may stand as a factor
            }

            steps = [.. steps.Select(t => t.Replace(old.ToString()!, form, StringComparison.Ordinal))];
            if (result.SolutionRequirements.TryGetValue(old, out var requirements))
            {
                owned = owned.Remove(old).SetItem(solutions[i], requirements);
            }
        }

        return result with { Solutions = [.. solutions.Distinct()], SolutionRequirements = owned, TransformationSteps = steps };
    }

    internal static Expression Tidy(Expression solution, string? period, bool reindex)
    {
        if (solution.GetVariables().Any(v => v != period))
        {
            return solution;
        }

        var terms = new List<Term>();
        bool distributed = false;
        if (!Expand(solution, new Term(Rational.One, []), terms, ref distributed, 0))
        {
            return solution;
        }

        bool turned = false;
        if (reindex && period is not null)
        {
            var periodTerms = terms.Where(t => t.Factors.Any(f => f.GetVariables().Contains(period))).ToList();
            turned = periodTerms.Count > 0 && periodTerms.All(t => t.Coefficient.IsNegative
                && t.Factors.Count(f => f.GetVariables().Contains(period)) == 1
                && t.Factors.Any(f => f is VariableExpression v && v.Name == period));
            if (turned)
            {
                terms = [.. terms.Select(t => periodTerms.Contains(t) ? t with { Coefficient = -t.Coefficient } : t)];
            }
        }

        if (!distributed && !turned)
        {
            return solution;
        }

        Expression? sum = null;
        foreach (var term in terms)
        {
            var value = Product(term);
            sum = sum is null ? value : new AddExpression(sum, value);
        }

        return sum is null ? solution : sum.Simplify();
    }

    // a term with pi left in the divisor is one quotient: 1 / (6 pi), arctan(1/2) / (3 pi)
    private static Expression Product(Term term)
    {
        bool quotient = term.PiBelow > 0;
        Expression product = Expression.Constant(quotient ? new Rational(term.Coefficient.Numerator) : term.Coefficient);
        foreach (var factor in term.Factors)
        {
            product = new MultiplyExpression(product, factor);
        }

        product = product.Simplify();
        if (!quotient)
        {
            return product;
        }

        Expression divisor = Expression.Constant(new Rational(term.Coefficient.Denominator));
        for (int i = 0; i < term.PiBelow; i++)
        {
            divisor = new MultiplyExpression(divisor, Expression.Pi);
        }

        return new DivideExpression(product, divisor.Simplify());
    }

    // e times scale as a list of products; a scale is a rational number and powers of pi in the denominator
    private static bool Expand(Expression e, Term scale, List<Term> terms, ref bool distributed, int depth)
    {
        if (depth > 16 || terms.Count > MaxTerms)
        {
            return false;
        }

        switch (e)
        {
            case AddExpression a:
                distributed |= !IsUnit(scale);
                return Expand(a.Left, scale, terms, ref distributed, depth + 1) && Expand(a.Right, scale, terms, ref distributed, depth + 1);
            case SubtractExpression s:
                distributed |= !IsUnit(scale);
                return Expand(s.Left, scale, terms, ref distributed, depth + 1)
                    && Expand(s.Right, scale with { Coefficient = -scale.Coefficient }, terms, ref distributed, depth + 1);
            case NegateExpression n:
                return Expand(n.Operand, scale with { Coefficient = -scale.Coefficient }, terms, ref distributed, depth + 1);
            case MultiplyExpression { Left: ConstantExpression c } m:
                return Expand(m.Right, scale with { Coefficient = scale.Coefficient * c.Value }, terms, ref distributed, depth + 1);
            case MultiplyExpression { Right: ConstantExpression c } m:
                return Expand(m.Left, scale with { Coefficient = scale.Coefficient * c.Value }, terms, ref distributed, depth + 1);
            case DivideExpression q when Monomial(q.Right) is { Coefficient.IsZero: false } d:
                return Expand(q.Left, scale with { Coefficient = scale.Coefficient / d.Coefficient, PiBelow = scale.PiBelow + d.Pis },
                    terms, ref distributed, depth + 1);
            default:
                terms.Add(Combine(e, scale));
                return true;
        }
    }

    // leaf times coefficient, each pi of the divisor cancelled against a factor pi of the leaf
    private static Term Combine(Expression leaf, Term scale)
    {
        var coefficient = scale.Coefficient;
        var factors = new List<Expression>();
        var pending = new Stack<Expression>();
        pending.Push(leaf);
        while (pending.TryPop(out var node))
        {
            switch (node)
            {
                case ConstantExpression c:
                    coefficient *= c.Value;
                    break;
                case NegateExpression n:
                    coefficient = -coefficient;
                    pending.Push(n.Operand);
                    break;
                case MultiplyExpression m:
                    pending.Push(m.Right);
                    pending.Push(m.Left);
                    break;
                default:
                    factors.Add(node);
                    break;
            }
        }

        int below = scale.PiBelow;
        while (below > 0 && factors.Remove(Expression.Pi))
        {
            below--;
        }

        for (; below < 0; below++)
        {
            factors.Add(Expression.Pi);
        }

        return new Term(coefficient, [.. factors], below);
    }

    private static bool IsUnit(Term scale) => scale.Coefficient.IsOne && scale.PiBelow == 0;

    // a number times a power of pi, the divisors by which a sum is divided term by term
    private static (Rational Coefficient, int Pis)? Monomial(Expression e)
    {
        switch (e)
        {
            case ConstantExpression c:
                return (c.Value, 0);
            case NegateExpression n when Monomial(n.Operand) is { } inner:
                return (-inner.Coefficient, inner.Pis);
            case MultiplyExpression m when Monomial(m.Left) is { } left && Monomial(m.Right) is { } right:
                return (left.Coefficient * right.Coefficient, left.Pis + right.Pis);
            case DivideExpression q when Monomial(q.Left) is { } top && Monomial(q.Right) is { Coefficient.IsZero: false } bottom:
                return (top.Coefficient / bottom.Coefficient, top.Pis - bottom.Pis);
            default:
                return e.Equals(Expression.Pi) ? (Rational.One, 1) : null;
        }
    }
}
