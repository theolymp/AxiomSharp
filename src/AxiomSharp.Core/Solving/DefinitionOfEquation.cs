#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// Where an equation or inequality is defined, collected from the expression as written and before any simplification:
/// $\ln x - \ln x = 0$ still needs $x \gt 0$, although the difference simplifies to $0$.
/// </summary>
internal static class DefinitionOfEquation
{
    /// <summary>One condition and the part of the expression that asks for it.</summary>
    internal sealed record Part(Inequality Condition, string Reason, Expression Node);

    public static List<Part> Parts(Expression e, bool real)
    {
        var found = new List<Part>();
        Collect(e, real, found);
        return found;
    }

    /// <summary>Whether <paramref name="node"/> no longer occurs in <paramref name="e"/>.</summary>
    public static bool Lost(Expression e, Expression node) => !e.Equals(node) && e.GetChildren().All(c => Lost(c, node));

    // the simplified equation still needs the same condition, as tan(x) does in place of tan(-x): cos(-x) is cos(x)
    public static bool Keeps(Expression simplified, Part part)
    {
        if (part.Node.Simplify() is not NegateExpression)
        {
            return false;
        }

        var left = part.Condition.Left.Simplify();
        return Parts(simplified, real: false).Any(p => p.Condition.Kind == part.Condition.Kind && p.Condition.Left.Simplify().Equals(left));
    }

    private static void Collect(Expression e, bool real, List<Part> into)
    {
        var zero = Expression.Constant(Rational.Zero);
        var one = Expression.Constant(Rational.One);
        void Add(Expression left, InequalityKind kind, string reason) => into.Add(new(new Inequality(left, kind, zero), reason, e));
        switch (e)
        {
            case DivideExpression d:
                Add(d.Right, InequalityKind.NotEqual, "denominator");
                break;
            case PowerExpression { Exponent: ConstantExpression { Value: var k } } p:
                if (k.IsNegative)
                {
                    Add(p.Base, InequalityKind.NotEqual, "negative power");
                }

                // an odd root of a negative number is real
                if (real && !k.IsInteger && k.Denominator.IsEven)
                {
                    Add(p.Base, InequalityKind.GreaterOrEqual, "even root");
                }

                break;
            case FunctionExpression f:
                var u = f.Argument;
                var name = $"argument of {f.FunctionName}";
                switch (f.FunctionName.ToLowerInvariant())
                {
                    case "ln" or "log" or "log10" or "lg" or "log2" or "ld" or "lb":
                        Add(u, real ? InequalityKind.Greater : InequalityKind.NotEqual, name);
                        break;
                    case "tan" or "sec": Add(Fn.Cos(u), InequalityKind.NotEqual, name); break;
                    case "cot" or "csc": Add(Fn.Sin(u), InequalityKind.NotEqual, name); break;
                    case "sqrt" when real: Add(u, InequalityKind.GreaterOrEqual, name); break;
                    case "arcsin" or "asin" or "arccos" or "acos" when real:
                        Add(u + one, InequalityKind.GreaterOrEqual, name);
                        Add(one - u, InequalityKind.GreaterOrEqual, name);
                        break;
                    case "coth" or "csch" or "arcsch" or "acsch" or "arccsch": Add(u, InequalityKind.NotEqual, name); break;
                    case "arcoth" or "acoth" or "arccoth" when real: Add(u * u - one, InequalityKind.Greater, name); break;
                    case "asec" or "arcsec" or "acsc" or "arccsc" when real: Add(u * u - one, InequalityKind.GreaterOrEqual, name); break;
                    case "arsech" or "asech" or "arcsech" when real:
                        Add(u, InequalityKind.Greater, name);
                        Add(one - u, InequalityKind.GreaterOrEqual, name);
                        break;
                    case "arcosh" or "acosh" or "arccosh" when real: Add(u - one, InequalityKind.GreaterOrEqual, name); break;
                    case "artanh" or "atanh" or "arctanh" when real:
                        Add(u + one, InequalityKind.Greater, name);
                        Add(one - u, InequalityKind.Greater, name);
                        break;
                    case "lambertw" or "lambertwm" when real:
                        Add(u + one / Expression.E, InequalityKind.GreaterOrEqual, name);
                        if (f.FunctionName.Equals("lambertwm", StringComparison.OrdinalIgnoreCase))
                        {
                            Add(u, InequalityKind.Less, name);
                        }

                        break;
                }

                break;
        }

        foreach (var c in e.GetChildren())
        {
            Collect(c, real, into);
        }
    }
}
