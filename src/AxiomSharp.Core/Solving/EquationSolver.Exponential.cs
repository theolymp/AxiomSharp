using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

public partial class EquationSolver
{
    /// <summary>
    /// Two-term equations. $c_1 a^{F} = c_2 b^{G}$ with $c_1, c_2 \gt 0$ becomes $F\ln a - G\ln b + \ln(c_1/c_2) = 0$
    /// ($c_1 c_2 \lt 0$: no real solution); $\ln f = \ln g$ becomes $f = g$ with the roots restricted to $f \gt 0$.
    /// $F, G, f, g$ are polynomials. <c>null</c>: not of this form.
    /// </summary>
    private static SolutionResult? SolveEqualSides(Expression f, string variable)
    {
        var terms = new List<(Rational Coefficient, Expression Factor)>();
        if (!Split(f, Rational.One, terms) || terms.Count != 2 || terms.Any(t => t.Coefficient.IsZero))
        {
            return null;
        }

        var (c1, left) = terms[0];
        var (c2, right) = terms[1];
        if (left is FunctionExpression { FunctionName: KnownFunctions.Ln or "log", Argument: var u }
            && right is FunctionExpression { FunctionName: KnownFunctions.Ln or "log", Argument: var v })
        {
            return (c1 + c2).IsZero ? EqualLogarithms(u, v, variable) : null;
        }

        return FunctionInversion.AsExponential(left, variable) is { } a && FunctionInversion.AsExponential(right, variable) is { } b
            ? EqualExponentials(a, b, c1, c2, variable)
            : null;

        // e as a sum of constant multiples of factors that contain the variable
        bool Split(Expression e, Rational c, List<(Rational, Expression)> into)
        {
            switch (e)
            {
                case AddExpression s: return Split(s.Left, c, into) && Split(s.Right, c, into);
                case SubtractExpression s: return Split(s.Left, c, into) && Split(s.Right, -c, into);
                case NegateExpression n: return Split(n.Operand, -c, into);
                case MultiplyExpression { Left: ConstantExpression { Value: var k } } m: return Split(m.Right, c * k, into);
                case MultiplyExpression { Right: ConstantExpression { Value: var k } } m: return Split(m.Left, c * k, into);
                case DivideExpression { Right: ConstantExpression { Value: { IsZero: false } k } } d: return Split(d.Left, c / k, into);
                default:
                    if (!e.GetVariables().Contains(variable) || into.Count == 2)
                    {
                        return false;
                    }

                    into.Add((c, e));
                    return true;
            }
        }
    }

    private static SolutionResult? EqualLogarithms(Expression u, Expression v, string variable)
    {
        var equation = (u - v).Simplify();
        if (FunctionInversion.RationalPolynomial(u, variable) is null || FunctionInversion.RationalPolynomial(v, variable) is null
            || FunctionInversion.RationalPolynomial(equation, variable) is not { } p || p.Count == 0
            || PolynomialSolver.Solve(equation, variable) is not { } outcome)
        {
            return null;
        }

        var steps = new List<string> { $"ln is injective: {u} = {v}, with {u} > 0" };
        Steps.Add($"ln is injective: {u} = {v}, with {u} > 0", equation, rule: "equal logarithms");
        var kept = new List<Expression>();
        foreach (var root in outcome.Roots.Where(r => !r.GetVariables().Contains("i")))
        {
            if (SignAt(u, variable, root) is not { } sign)
            {
                return null;
            }

            if (sign > 0)
            {
                kept.Add(root);
                continue;
            }

            steps.Add($"Discard {variable} = {root}: the argument {u} of the logarithm is not positive");
            Steps.Add($"Discard {variable} = {root}: the argument {u} of the logarithm is not positive", root, rule: "domain check");
        }

        return new SolutionResult([.. kept], SolutionMethod.EqualLogarithms, outcome.IsExact, [.. steps, .. outcome.Steps]);
    }

    private static SolutionResult? EqualExponentials((Rational? Base, Expression Exponent) left, (Rational? Base, Expression Exponent) right,
        Rational c1, Rational c2, string variable)
    {
        if (FunctionInversion.RationalPolynomial(left.Exponent, variable) is null
            || FunctionInversion.RationalPolynomial(right.Exponent, variable) is null)
        {
            return null;
        }

        if (c1.IsNegative == c2.IsNegative)
        {
            const string positive = "Exponentials are positive, so their sum cannot vanish";
            Steps.Add(positive, rule: "range");
            return new SolutionResult([], SolutionMethod.EqualExponentials, true, [positive]);
        }

        var ratio = Rational.Abs(c1 / c2);
        var (a, m) = left.Base is { } l ? FunctionInversion.PrimitiveBase(l) : (Rational.Zero, 1);
        var (b, n) = right.Base is { } r ? FunctionInversion.PrimitiveBase(r) : (Rational.Zero, 1);
        Expression Constant(Rational value) => Expression.Constant(value);
        Expression equation;
        bool common = left.Base is null == right.Base is null && a == b;
        if (common)
        {
            // one base r: m F - n G + log_r |c1/c2| = 0
            equation = Constant(new Rational(m)) * left.Exponent - Constant(new Rational(n)) * right.Exponent;
            if (ratio != Rational.One)
            {
                var logarithm = left.Base is null ? Expression.Log(Constant(ratio))
                    : FunctionInversion.ExactLogarithm(ratio, a) is { } q ? Constant(new Rational(q))
                    : Expression.Log(Constant(ratio)) / Expression.Log(Constant(a));
                equation += logarithm;
            }
        }
        else
        {
            Expression Ln(Rational? value, Expression exponent) => value is { } k ? Expression.Log(Constant(k)) * exponent : exponent;
            equation = Ln(left.Base, left.Exponent) - Ln(right.Base, right.Exponent);
            if (ratio != Rational.One)
            {
                equation += Expression.Log(Constant(ratio));
            }
        }

        equation = equation.Simplify();
        if (PolynomialSolver.Coefficients(equation, variable) is not { } coefficients)
        {
            return null;
        }

        var degrees = coefficients.Where(k => !k.Value.Simplify().IsZero).Select(k => k.Key).ToList();
        if (degrees.Count == 0)
        {
            return null;                                  // the two sides are equal: every x solves it
        }

        var step = common ? "Equal bases: compare the exponents" : "Take the logarithm of both sides";
        Steps.Add(step, equation, rule: "logarithm");
        var text = $"{step}: {equation} = 0";
        if (degrees.Max() == 0)
        {
            return new SolutionResult([], SolutionMethod.EqualExponentials, true, [text, "No solution"]);
        }

        // with logarithms as coefficients the discriminant may be negative although the formula looks real
        if (FunctionInversion.SolveForReals(equation, variable) is not { } outcome)
        {
            return null;
        }

        return new SolutionResult([.. outcome.Roots], SolutionMethod.EqualExponentials, outcome.IsExact,
            [text, .. outcome.Steps, .. outcome.Roots.Any() ? Array.Empty<string>() : ["No real solution"]]);
    }
}
