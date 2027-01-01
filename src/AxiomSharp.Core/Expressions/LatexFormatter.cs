#nullable enable

using System.Collections.Frozen;
using System.Text;
using AxiomSharp.Core.Notation;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Expressions;

/// <summary>
/// Renders expressions and rational numbers as LaTeX (used by worked solutions and documentation).
/// </summary>
/// <remarks>
/// Fractions become <c>\frac{p}{q}</c>, products <c>\cdot</c>, powers <c>x^{n}</c>, square roots
/// <c>\sqrt{x}</c> (also for $x^{1/2}$), known functions use their operator names (<c>\sin</c>, <c>\ln</c>,
/// <c>\operatorname{arsinh}</c>), Greek variable names become Greek letters, and parentheses are only added
/// where precedence requires them. Unknown node types fall back to their text form.
/// </remarks>
public static class LatexFormatter
{
    private static readonly FrozenSet<string> OperatorNames = new[]
    {
        "sin", "cos", "tan", "cot", "sec", "csc", "sinh", "cosh", "tanh", "coth",
        "arcsin", "arccos", "arctan", "exp", "ln", "log", "lg", "max", "min", "det", "gcd",
    }.ToFrozenSet();

    /// <summary>LaTeX for a rational number: <c>3</c>, <c>-\frac{1}{2}</c>.</summary>
    public static string Format(Rational value)
    {
        if (value.IsInteger)
        {
            return value.Numerator.ToString();
        }

        var sign = value.IsNegative ? "-" : "";
        return $"{sign}\\frac{{{BigIntegerAbs(value.Numerator)}}}{{{value.Denominator}}}";
    }

    /// <summary>LaTeX for an expression.</summary>
    public static string Format(Expression expression) => ToMathNode(expression).ToLatex();

    /// <summary>
    /// The expression as a format-neutral formula tree; <see cref="MathNode.ToLatex"/>, <see cref="MathNode.ToTypst"/>
    /// and <see cref="MathNode.ToMathMl"/> of the tree show the same formula.
    /// </summary>
    public static MathNode ToMathNode(Expression expression) => SymbolNaming.Run(() => Build(expression));

    /// <summary>Tree for a rational number: <c>3</c>, <c>-\frac{1}{2}</c>.</summary>
    public static MathNode ToMathNode(Rational value)
    {
        if (value.IsInteger)
        {
            return new MathNumber(value.Numerator.ToString());
        }

        var frac = new MathFraction(new MathNumber(BigIntegerAbs(value.Numerator).ToString()), new MathNumber(value.Denominator.ToString()));
        return value.IsNegative ? MathNode.Row(Minus, frac) : frac;
    }

    // ≈ and the decimals of the nearest double, very large and small values as a power of ten
    private static MathNode Rounded(Rational value)
    {
        var parts = value.ToDouble().ToString("R", System.Globalization.CultureInfo.InvariantCulture).Split('E');
        MathNode number = new MathNumber(parts[0].TrimStart('-'));
        if (parts.Length == 2)
        {
            number = MathNode.Row(number, Dot, new MathScripts(new MathNumber("10"), null, new MathNumber(parts[1].TrimStart('+'))));
        }

        var approximately = new MathOperator("≈", "\\approx ");
        return parts[0].StartsWith('-') ? MathNode.Row(approximately, Minus, number) : MathNode.Row(approximately, number);
    }

    private static System.Numerics.BigInteger BigIntegerAbs(System.Numerics.BigInteger v) => System.Numerics.BigInteger.Abs(v);

    private static readonly MathOperator Minus = new("-", "-", OperatorForm.Prefix);
    private static readonly MathOperator InfixMinus = new("-", "-");
    private static readonly MathOperator Plus = new("+", "+");
    private static readonly MathOperator Dot = new("⋅", "\\cdot");
    private static readonly MathOperator Invisible = new(MathWriter.InvisibleTimes, " ", OperatorForm.Postfix);
    private static readonly MathOperator Apply = new(MathWriter.FunctionApplication, " ", OperatorForm.Postfix);
    private static readonly MathOperator Comma = new(",", ",", OperatorForm.Separator);
    private static readonly MathOperator Semicolon = new(";", ";", OperatorForm.Separator);

    // Precedence: 1 = sum, 2 = product, 3 = unary minus, 4 = power, 5 = atom
    private static int Precedence(Expression e) => e switch
    {
        AddExpression or SubtractExpression => 1,
        MultiplyExpression => 2,
        DivideExpression => 5,               // \frac groups itself
        NegateExpression => 3,
        ConstantExpression { IsApproximate: true } => 2,
        ConstantExpression c when c.Value.IsNegative => 3,
        ConstantExpression c when !c.Value.IsInteger => 5,
        PowerExpression => 4,
        _ => 5,
    };

    // A negated product, power, function, atom or fraction needs no parentheses; a sum does, and so does an
    // operand that itself starts with a minus sign (-(-a)).
    private static bool NegationNeedsParens(Expression operand) => operand switch
    {
        NegateExpression => true,
        ConstantExpression { Value.IsNegative: true } => true,
        MultiplyExpression m => Precedence(Leftmost(m)) == 3,
        _ => Precedence(operand) <= 1,
    };

    private static Expression Leftmost(MultiplyExpression m)
    {
        while (m.Left is MultiplyExpression l)
        {
            m = l;
        }

        return m.Left;
    }

    private static MathNode Paren(MathNode body) => new MathFenced("(", body, ")");

    private static MathNode Wrap(Expression e, bool parenthesize) => parenthesize ? Paren(Build(e)) : Build(e);

    private static MathNode Build(Expression e)
    {
        switch (e)
        {
            case ConstantExpression { IsApproximate: true } a:
                return Rounded(a.Value);

            case ConstantExpression c:
                return ToMathNode(c.Value);

            case VariableExpression v:
                return v.Symbol.ToMathNode(SymbolNaming.IndexOf(v.Symbol));

            case AddExpression or SubtractExpression or MultiplyExpression:
                return BuildChain(e);

            case DivideExpression d:
                return new MathFraction(Build(d.Left), Build(d.Right));

            case PowerExpression p when p.Right is ConstantExpression { Value: var r } && r == Rational.Half:
                return new MathRadical(Build(p.Left));

            case PowerExpression p when p.Right is ConstantExpression { Value: var r } && r.Numerator.IsOne && !r.IsInteger && r.Denominator <= 20:
                return new MathRadical(Build(p.Left), new MathNumber(r.Denominator.ToString()));

            case PowerExpression p:
                return new MathScripts(
                    Wrap(p.Left, Precedence(p.Left) < 5 || p.Left is FunctionExpression { FunctionName: not "pi" } and not Solving.RootSumExpression.SummationRoot or ConstantExpression { Value.IsInteger: false }),
                    null, Build(p.Right));

            case NegateExpression neg:
                return MathNode.Row(Minus, Wrap(neg.Operand, NegationNeedsParens(neg.Operand)));

            case Solving.RootOfExpression rootOf:
                {
                    string latex = rootOf.ToLatexString();
                    return new MathRaw(latex, null, null, LatexReader.Parse(latex));
                }

            case Solving.RootSumExpression.SummationRoot: return new MathIdentifier("α");

            case Solving.RootSumExpression sum:
                return MathNode.Row(
                    new MathScripts(new MathOperator("∑", "\\sum", OperatorForm.Large), MathNode.Row(Build(sum.Condition), new MathOperator("=", "="), new MathNumber("0")), null),
                    Wrap(sum.Term, Precedence(sum.Term) <= 1));

            case IScalarExpression s:
                return new MathRaw(s.ValueLatex(), null, null, new MathText(ExpressionText.Key(s)));

            case IndexedExpression ix:
                {
                    var indices = new List<MathNode>();
                    for (int i = 0; i < ix.Indices.Length; i++)
                    {
                        if (i > 0)
                        {
                            indices.Add(Comma);
                        }

                        indices.Add(Build(ix.Indices[i]));
                    }
                    return new MathScripts(new MathIdentifier(ix.Family.Name), MathNode.Row(indices), null);
                }

            case FunctionExpression f when f.GetType() == typeof(FunctionExpression):
                return BuildChain(f);

            default:
                var children = e.GetChildren();
                if (e is FunctionExpression fe && children.Count > 0)
                {
                    var args = new List<MathNode>();
                    if (SpecialNotation(fe.FunctionName, [.. children.Select(Build)], null) is { } special)
                    {
                        return special;
                    }

                    for (int i = 0; i < children.Count; i++)
                    {
                        // Legendre form: the characteristic is separated from amplitude and modulus by a semicolon, Π(n; φ, k)
                        if (i > 0)
                        {
                            args.Add(i == 1 && children.Count == 3 && fe.FunctionName.Equals("EllipticPi", StringComparison.OrdinalIgnoreCase) ? Semicolon : Comma);
                        }

                        args.Add(Build(children[i]));
                    }
                    return MathNode.Row(FunctionName(fe.FunctionName), Paren(MathNode.Row(args)));
                }
                return new MathText(ExpressionText.PlainKey(e));
        }
    }

    // Sums and products are left-deep and functions may be deeply nested: this spine is built bottom-up in a loop.
    private static MathNode BuildChain(Expression root)
    {
        var spine = new Stack<Expression>();
        Expression node = root;
        while (true)
        {
            if (node is AddExpression or SubtractExpression or MultiplyExpression)
            {
                spine.Push(node);
                node = ((BinaryExpression)node).Left;
            }
            else if (node.GetType() == typeof(FunctionExpression))
            {
                spine.Push(node);
                node = ((FunctionExpression)node).Argument;
            }
            else
            {
                break;
            }
        }

        var result = Build(node);
        while (spine.TryPop(out var parent))
        {
            result = parent switch
            {
                AddExpression a => BuildAdd(a, result),
                SubtractExpression s => BuildSubtract(s, result),
                MultiplyExpression m => BuildMultiply(m, result),
                _ => BuildFunction((FunctionExpression)parent, result),
            };
        }

        return result;
    }

    private static MathNode BuildAdd(AddExpression a, MathNode left)
    {
        // x + (y + z) and x + (y - z) need no parentheses: each summand of the right side gets its own sign
        var summands = new Stack<(Expression Term, SubtractExpression? Difference)>();
        summands.Push((a.Right, null));
        while (summands.TryPop(out var next))
        {
            if (next.Difference is { } difference)
            {
                left = BuildSubtract(difference, left);
            }
            else if (next.Term is AddExpression sum)
            {
                summands.Push((sum.Right, null));
                summands.Push((sum.Left, null));
            }
            else if (next.Term is SubtractExpression pair)
            {
                summands.Push((pair.Right, pair));
                summands.Push((pair.Left, null));
            }
            else
            {
                left = AddSummand(left, next.Term);
            }
        }

        return left;
    }

    private static MathNode AddSummand(MathNode left, Expression term)
    {
        if (term is ConstantExpression { Value.IsNegative: true } k)
        {
            return MathNode.Row(left, InfixMinus, ToMathNode(-k.Value));
        }

        // x + (-y), x + (-2)y, x + (-1)/y are shown as x - y, x - 2y, x - 1/y
        if (ExpressionText.Subtrahend(term) is { } subtrahend)
        {
            return MathNode.Row(left, InfixMinus, Wrap(subtrahend, Precedence(subtrahend) <= 1
                || (term is not NegateExpression && Precedence(subtrahend) == 3)));
        }

        return MathNode.Row(left, Plus, Wrap(term, Precedence(term) == 3 && term is not ConstantExpression));
    }

    private static MathNode BuildSubtract(SubtractExpression s, MathNode left)
    {
        // x - (-2)y is shown as x + 2y
        if (s.Right is MultiplyExpression { Left: ConstantExpression { Value.IsNegative: true } ks } ms)
        {
            return MathNode.Row(left, Plus, Build(new MultiplyExpression(new ConstantExpression(-ks.Value), ms.Right)));
        }

        return MathNode.Row(left, InfixMinus, Wrap(s.Right, Precedence(s.Right) <= 1 || Precedence(s.Right) == 3));
    }

    private static MathNode BuildMultiply(MultiplyExpression m, MathNode left)
    {
        // 2x, 2\sin x – omit the dot between a number and a symbol
        bool implicitProduct = m.Left is ConstantExpression { Value.IsInteger: true, Value.IsNegative: false }
                               && m.Right is VariableExpression or FunctionExpression or PowerExpression { Left: VariableExpression };
        return MathNode.Row(Precedence(m.Left) < 2 ? Paren(left) : left, implicitProduct ? Invisible : Dot,
            // a product on the right needs no parentheses (2 \cdot \cos x \cdot \sin x) unless it starts with a number
            Wrap(m.Right, Precedence(m.Right) < 2 || Precedence(m.Right) == 3
                          || (Precedence(m.Right) == 2 && (m.Right is not MultiplyExpression mr || Leftmost(mr) is ConstantExpression))));
    }

    private static MathNode BuildFunction(FunctionExpression function, MathNode body)
    {
        var name = function.FunctionName;
        var argument = function.Argument;
        switch (name.ToLowerInvariant())
        {
            case "sqrt": return new MathRadical(body);
            case "cbrt": return new MathRadical(body, new MathNumber("3"));
            case "abs": return new MathFenced("|", body, "|");
            case "floor": return new MathFenced("⌊", body, "⌋", Stretchy: false);
            case "ceil" or "ceiling": return new MathFenced("⌈", body, "⌉", Stretchy: false);
            case "pi": return new MathIdentifier("π");
            case "e": return new MathIdentifier("e");
            case "exp" when argument is ConstantExpression { Value.IsOne: true }: return new MathIdentifier("e");
            case "exp": return new MathScripts(new MathIdentifier("e"), null, body);
            case "heaviside" or "step": return MathNode.Row(new MathIdentifier("u"), Paren(body));
            case "delta": return MathNode.Row(new MathIdentifier("δ"), Paren(body));
            case "elliptick" or "elliptice" or "ellipticf" or "ellipticpi": return MathNode.Row(FunctionName(name), Paren(body));
            case "lambertw": return MathNode.Row(new MathScripts(new MathIdentifier("W"), new MathNumber("0"), null), Paren(body));
            case "lambertwm": return MathNode.Row(new MathScripts(new MathIdentifier("W"), new MathNumber("-1"), null), Paren(body));
            case "kronecker": return MathNode.Row(new MathIdentifier("δ"), new MathFenced("[", body, "]"));
        }

        if (SpecialNotation(name, [body], argument) is { } special)
        {
            return special;
        }

        bool simpleArgument = argument is VariableExpression or ConstantExpression { Value.IsInteger: true, Value.IsNegative: false };
        return simpleArgument
            ? MathNode.Row(FunctionName(name), Apply, body)
            : MathNode.Row(FunctionName(name), Paren(body));
    }

    // The usual notation of the special functions, argument(s) in parentheses; null for every other function.
    private static MathNode? SpecialNotation(string name, MathNode[] args, Expression? argument)
    {
        var key = name.ToLowerInvariant();
        if (args.Length == 1)
        {
            var x = args[0];
            MathNode? head = key switch
            {
                "gamma" => new MathIdentifier("Γ"),
                "digamma" or "psi" => new MathIdentifier("ψ"),
                "zeta" or "ζ" => new MathIdentifier("ζ"),
                "si" => new MathFunctionName("Si"),
                "ci" => new MathFunctionName("Ci"),
                "cin" => new MathFunctionName("Cin"),
                "ei" => new MathFunctionName("Ei"),
                "li" => new MathFunctionName("li"),
                "inverseerf" => new MathScripts(new MathFunctionName("erf"), null, MathNode.Row(new MathOperator("−", "-", OperatorForm.Prefix), new MathNumber("1"))),
                _ => null,
            };
            if (head is null && key.StartsWith("polygamma", StringComparison.Ordinal) && int.TryParse(key.AsSpan(9), out var m))
            {
                head = new MathScripts(new MathIdentifier("ψ"), null, Paren(new MathNumber(m.ToString())));
            }

            if (head is null && key.Length > 7 && key.StartsWith("bessel", StringComparison.Ordinal) && key[6] is 'j' or 'y' or 'i' or 'k'
                && int.TryParse(key.AsSpan(7).Trim("[]"), out var order))
            {
                head = new MathScripts(Bessel(key[6]), new MathNumber(order.ToString()), null);
            }

            if (head is not null)
            {
                return MathNode.Row(head, Paren(x));
            }

            if (key is "factorial")
            {
                var simple = argument is VariableExpression or ConstantExpression { Value.IsInteger: true, Value.IsNegative: false };
                return MathNode.Row(simple ? x : Paren(x), new MathOperator("!", "!", OperatorForm.Postfix));
            }

            if (key is "log10" or "log2")
            {
                var log = new MathScripts(new MathFunctionName("log"), new MathNumber(key[3..]), null);
                return argument is VariableExpression or ConstantExpression { Value.IsInteger: true, Value.IsNegative: false }
                    ? MathNode.Row(log, Apply, x)
                    : MathNode.Row(log, Paren(x));
            }

            return null;
        }

        MathNode Pochhammer(string p, string q) => MathNode.Row(
            new MathScripts(new MathRaw("{}", "\"\"", "<mrow/>", MathNode.Row()), new MathNumber(p), null),
            new MathScripts(new MathIdentifier("F"), new MathNumber(q), null));
        return (key, args.Length) switch
        {
            ("beta", 2) => MathNode.Row(new MathIdentifier("B", MathVariant.Upright), Paren(MathNode.Row(args[0], Comma, args[1]))),
            ("besselj" or "bessely" or "besseli" or "besselk", 2)
                => MathNode.Row(new MathScripts(Bessel(key[6]), args[0], null), Paren(args[1])),
            ("polygamma", 2) => MathNode.Row(new MathScripts(new MathIdentifier("ψ"), null, Paren(args[0])), Paren(args[1])),
            ("hypergeometric1f1", 3) => MathNode.Row(Pochhammer("1", "1"),
                Paren(MathNode.Row(args[0], Semicolon, args[1], Semicolon, args[2]))),
            ("hypergeometric2f1", 4) => MathNode.Row(Pochhammer("2", "1"),
                Paren(MathNode.Row(args[0], Comma, args[1], Semicolon, args[2], Semicolon, args[3]))),
            _ => null,
        };

        static MathNode Bessel(char kind) => new MathIdentifier(char.ToUpperInvariant(kind).ToString());
    }

    private static MathNode FunctionName(string name)
    {
        var key = name.ToLowerInvariant() switch
        {
            "asin" => "arcsin",
            "acos" => "arccos",
            "atan" => "arctan",
            "log" => "ln",
            _ => name.ToLowerInvariant(),
        };
        if (OperatorNames.Contains(key))
        {
            return new MathFunctionName(key);
        }

        if (key is "elliptick")
        {
            return new MathIdentifier("K");
        }

        if (key is "elliptice")
        {
            return new MathIdentifier("E");
        }

        if (key is "ellipticf")
        {
            return new MathIdentifier("F");
        }

        if (key is "ellipticpi")
        {
            return new MathIdentifier("Π");
        }

        if (key is "gamma")
        {
            return new MathIdentifier("Γ");
        }

        if (key is "harmonic")
        {
            return new MathIdentifier("H");
        }

        if (key.StartsWith("harmonic", StringComparison.Ordinal) && int.TryParse(key.AsSpan(8), out int power))
        {
            return new MathScripts(new MathIdentifier("H"), null, Paren(new MathNumber(power.ToString(System.Globalization.CultureInfo.InvariantCulture))));
        }

        if (key.StartsWith("polylog", StringComparison.Ordinal) && int.TryParse(key.AsSpan(7), out int weight))
        {
            return new MathScripts(new MathIdentifier("Li"), new MathNumber(weight.ToString(System.Globalization.CultureInfo.InvariantCulture)), null);
        }

        if (Expression.IsFractionalPolyLog(key, out var fraction))
        {
            return new MathScripts(new MathIdentifier("Li"), new MathNumber(fraction.ToString()), null);
        }

        if (key is "lngamma")
        {
            return new MathRow([new MathFunctionName("ln"), new MathIdentifier("Γ")]);
        }

        if (key is "digamma" or "psi")
        {
            return new MathIdentifier("ψ");
        }

        if (key.StartsWith("polygamma", StringComparison.Ordinal) && int.TryParse(key.AsSpan(9), out int order))
        {
            return new MathScripts(new MathIdentifier("ψ"), null, Paren(new MathNumber(order.ToString(System.Globalization.CultureInfo.InvariantCulture))));
        }

        return new MathRaw($"\\operatorname{{{EscapeText(name)}}}", null, null, new MathFunctionName(name));
    }

    private static string EscapeText(string s) => s.Replace("\\", "\\backslash ").Replace("{", "\\{").Replace("}", "\\}")
        .Replace("_", "\\_").Replace("%", "\\%").Replace("#", "\\#").Replace("&", "\\&").Replace("$", "\\$");
}
