#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

internal static partial class FunctionInversion
{
    /// <summary>
    /// $a f(P) + b g(Q) = 0$ with sines or cosines $f, g$, rational $|a| = |b|$ and linear arguments $P, Q$ with constant
    /// slopes (the shifts may contain letters): written as $\cos P = \cos Q'$ or $\sin P = \sin Q'$, so that $P = \pm Q' + 2\pi k$, or $P = Q' + 2\pi k$
    /// and $P = \pi - Q' + 2\pi k$. <c>null</c>: not of this form.
    /// </summary>
    public static Outcome? SolveTwoWaves(Expression f, string variable)
    {
        var nodes = Occurrences(f, variable, e => e is FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos });
        if (nodes.Count != 2)
        {
            return null;
        }

        var first = (FunctionExpression)nodes[0];
        var second = (FunctionExpression)nodes[1];
        var sName = FreshName(f, "s");
        var cName = FreshName(f, "c");
        var h = Replace(Replace(f, first, Expression.Variable(sName)), second, Expression.Variable(cName));
        if (h.GetVariables().Contains(variable)
            || PolynomialSolver.Coefficients(h, sName) is not { } inFirst || inFirst.Keys.Any(k => k > 1)
            || !inFirst.TryGetValue(1, out var a) || a.Simplify() is not ConstantExpression { Value: var left }
            || PolynomialSolver.Coefficients(inFirst.GetValueOrDefault(0, Expression.Constant(Rational.Zero)), cName) is not { } inSecond
            || inSecond.Count != 1 || !inSecond.TryGetValue(1, out var b) || b.Simplify() is not ConstantExpression { Value: var right }
            || left == Rational.Zero || Rational.Abs(left) != Rational.Abs(right)
            || LinearParts(first.Argument, variable) is not var (a1, b1)
            || LinearParts(second.Argument, variable) is not var (a2, b2))
        {
            return null;
        }

        var steps = new List<string>();
        void Add(string description, Expression? e = null, string? rule = null)
        {
            steps.Add(new DerivationStep(description, e, rule).ToString());
            Steps.Add(description, e, rule);
        }

        // a f(P) + b g(Q) = 0 is f(P) = e g(Q) with e = +1 or -1
        bool negate = left == right;
        var pi = Expression.Pi;
        var zero = Expression.Constant(Rational.Zero);
        var half = pi / 2;
        var p = first.Argument;
        var branches = new List<(int Sign, Expression Offset)>(2);
        if (first.FunctionName == KnownFunctions.Cos && second.FunctionName == KnownFunctions.Cos)
        {
            // -cos Q = cos(Q + pi), and cos P = cos R means P = R + 2 pi k or P = -R + 2 pi k
            if (negate)
            {
                b2 += pi;
            }

            Add($"cos({p}) = cos({Argument(a2, b2)}), so the arguments agree or are opposite up to 2{PeriodParameter} pi", null, "equal cosines");
            branches.Add((Sign: 1, Offset: zero));
            branches.Add((Sign: -1, Offset: zero));
        }
        else
        {
            // cos u = sin(u + pi/2), -sin Q = sin(-Q), and sin P = sin R means P = R + 2 pi k or P = pi - R + 2 pi k
            if (first.FunctionName == KnownFunctions.Cos)
            {
                b1 += half;
            }

            if (second.FunctionName == KnownFunctions.Cos)
            {
                b2 += half;
            }

            if (negate)
            {
                (a2, b2) = (-a2, -b2);
            }

            Add($"sin({Argument(a1, b1)}) = sin({Argument(a2, b2)}), so the arguments agree or add up to pi, up to 2{PeriodParameter} pi",
                null, "equal sines");
            branches.Add((Sign: 1, Offset: zero));
            branches.Add((Sign: -1, Offset: pi));
        }

        var k = Expression.Variable(PeriodParameter);
        var roots = new List<Expression>();
        var requirements = new List<Requirement>();
        foreach (var (sign, offset) in branches)
        {
            // (a1 - sign a2) x + (b1 - sign b2) = offset + 2 pi k
            var alpha = (sign == 1 ? a1 - a2 : a1 + a2).Simplify();
            var beta = ((sign == 1 ? b1 - b2 : b1 + b2) - offset).Simplify();
            if (alpha.IsZero)
            {
                // without x the branch holds for every x or for none: for no x unless beta is a multiple of 2 pi, which is a
                // condition on the letters if there are any
                if (!beta.GetVariables().IsEmpty)
                {
                    var generic = new Condition.Relation(Expression.Function(KnownFunctions.Sin, (beta / 2).Simplify()),
                        RelationKind.NotEqual, zero);
                    requirements.Add(new(generic, $"if {beta} is a multiple of 2 pi, every {variable} is a solution"));
                    continue;
                }

                if (ValueOf(beta / (2 * pi)) is not { } turns || IsNegligible(turns - Rational.Round(turns)))
                {
                    return null;
                }

                continue;
            }

            if (ValueOf(alpha) is not { } slope || IsNegligible(slope))
            {
                return null;
            }

            var root = ((2 * pi * k - beta) / alpha).Simplify();
            Add($"{variable} = {root}", null, "solve for the variable");
            roots.Add(root);
        }

        return new Outcome([.. roots.Distinct()], SolutionMethod.InverseTrigonometricFunction, true, [.. steps], roots.Count > 0)
        { Requirements = [.. requirements] };

        Expression Argument(Expression slope, Expression shift) => (slope * Expression.Variable(variable) + shift).Simplify();
    }

    // p = a x + b with a != 0, a constant a without letters and a real b that may contain letters
    private static (Expression Slope, Expression Shift)? LinearParts(Expression p, string variable)
    {
        if (PolynomialSolver.Coefficients(p, variable) is not { } coefficients || coefficients.Keys.Any(k => k > 1)
            || !coefficients.TryGetValue(1, out var slope)
            || !slope.GetVariables().IsEmpty || ValueOf(slope) is null
            || coefficients.Values.Any(c => !IsRealForRealLetters(c)))
        {
            return null;
        }

        return (slope.Simplify(), coefficients.GetValueOrDefault(0, Expression.Constant(Rational.Zero)).Simplify());
    }
}
