using System.Text;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Tests.Core.Expressions;

public class BracketTests
{
    private static readonly VariableExpression X = Expression.Variable("x");
    private static readonly VariableExpression Y = Expression.Variable("y");
    private static readonly VariableExpression Z = Expression.Variable("z");

    private static ConstantExpression C(long n, long d = 1) => new(new Rational(n, d));

    public static TheoryData<Expression, string> Written => new()
    {
        { new AddExpression(new MultiplyExpression(C(1, 6), Expression.Pi), new MultiplyExpression(C(2), new MultiplyExpression(X, Expression.Pi))), "1/6 * pi + 2 * x * pi" },
        { new MultiplyExpression(C(-1), X), "-x" },
        { new PowerExpression(new MultiplyExpression(C(8), new MultiplyExpression(X, Expression.Pi)), C(1, 2)), "sqrt(8 * x * pi)" },
        { new SubtractExpression(X, new AddExpression(Y, Z)), "x - (y + z)" },
        { new SubtractExpression(new SubtractExpression(X, Y), Z), "x - y - z" },
        { new AddExpression(X, new SubtractExpression(Y, Z)), "x + y - z" },
        { new DivideExpression(X, new MultiplyExpression(Y, Z)), "x / (y * z)" },
        { new MultiplyExpression(X, new DivideExpression(Y, Z)), "x * y / z" },
        { new DivideExpression(new DivideExpression(X, Y), Z), "x / y / z" },
        { new DivideExpression(X, C(1, 2)), "x / (1/2)" },
        { new PowerExpression(new NegateExpression(X), C(2)), "(-x)^2" },
        { new NegateExpression(new PowerExpression(X, C(2))), "-x^2" },
        { new PowerExpression(C(1, 2), X), "(1/2)^x" },
        { new PowerExpression(C(-1), X), "(-1)^x" },
        { new PowerExpression(C(2), new PowerExpression(X, Y)), "2^(x^y)" },
        { new PowerExpression(new PowerExpression(C(2), X), Y), "(2^x)^y" },
        { new PowerExpression(X, C(-1)), "x^(-1)" },
        { new PowerExpression(X, C(1, 3)), "x^(1/3)" },
        { new NegateExpression(new NegateExpression(X)), "-(-x)" },
        { new NegateExpression(new AddExpression(X, Y)), "-(x + y)" },
        { new NegateExpression(new MultiplyExpression(X, Y)), "-x * y" },
        { new DivideExpression(Z, new NegateExpression(new MultiplyExpression(X, Y))), "z / (-x * y)" },
        { new AddExpression(X, C(-1, 2)), "x - 1/2" },
        { new MultiplyExpression(X, new NegateExpression(Y)), "x * -y" },
        { new FunctionExpression("sin", new AddExpression(X, Y)), "sin(x + y)" },
        { Expression.E, "e" },
        { new MultiplyExpression(C(2), ConstantExpression.Approximately(new Rational(47, 100))), "2 * (≈ 0.47)" },
        { ConstantExpression.Approximately(new Rational(47, 100)), "≈ 0.47" },
    };

    [Theory]
    [MemberData(nameof(Written))]
    public void OnlyTheNeededBracketsAreWritten(Expression expression, string expected) => Assert.Equal(expected, expression.ToString());

    [Fact]
    public void TheKeyKeepsEveryBracket()
        => Assert.Equal("((-1 * x) + (y^(1/2)))", ExpressionText.Key(new AddExpression(new MultiplyExpression(C(-1), X), new PowerExpression(Y, C(1, 2)))));

    // Parsing the printed text gives back the same value for random trees over all operator nodes.
    [Fact]
    public void ThePrintedTextReadsBackAsTheSameFormula()
    {
        var random = new Random(96);
        for (int i = 0; i < 30_000; i++)
        {
            var tree = Tree(random, 2 + (i % 4));
            var text = tree.ToString();
            var back = Expression.Parse(text);
            Assert.True(Canonical(tree) == Canonical(back), $"'{text}' of {ExpressionText.Key(tree)} reads back as {ExpressionText.Key(back)}");
        }
    }

    // Removing any pair of brackets (other than those of a function call) changes the meaning. Two places keep
    // a pair for the reader although a parser would not need it: an exponent that has a sign or is a power itself,
    // and a second minus sign.
    [Fact]
    public void NoBracketPairCanBeRemoved()
    {
        var random = new Random(960);
        int removed = 0;
        for (int i = 0; i < 4_000; i++)
        {
            var tree = Tree(random, 2 + (i % 4));
            var text = tree.ToString();
            var meaning = Canonical(tree);
            foreach (var (open, close) in Pairs(text))
            {
                var inner = text[(open + 1)..close];
                bool call = open > 0 && char.IsLetter(text[open - 1]);
                bool readableExponent = open > 0 && text[open - 1] == '^' && (inner.StartsWith('-') || IsPower(inner));
                bool secondSign = inner.StartsWith('-') && text[..open].TrimEnd().EndsWith('-');
                if (call || readableExponent || secondSign)
                {
                    continue;
                }

                var shorter = text[..open] + inner + text[(close + 1)..];
                removed++;
                Assert.True(meaning != Canonical(Expression.Parse(shorter)), $"'{text}' means the same as '{shorter}'");
            }
        }

        Assert.True(removed > 2_000, $"only {removed} bracket pairs were tried");
    }

    private static IEnumerable<(int Open, int Close)> Pairs(string text)
    {
        var open = new Stack<int>();
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '(')
            {
                open.Push(i);
            }
            else if (text[i] == ')')
            {
                yield return (open.Pop(), i);
            }
        }
    }

    // only '^' binds at depth 0
    private static bool IsPower(string text)
    {
        int depth = 0;
        bool power = false;
        foreach (char c in text)
        {
            depth += c == '(' ? 1 : c == ')' ? -1 : 0;
            if (depth == 0 && c is ' ' or '/')
            {
                return false;
            }

            power |= depth == 0 && c == '^';
        }

        return power;
    }

    private static Expression Tree(Random random, int depth)
    {
        if (depth == 0 || random.Next(6) == 0)
        {
            // constants are drawn from a wide range, so that two of them hardly ever cancel by accident
            return random.Next(9) switch
            {
                0 => X,
                1 => Y,
                2 => Z,
                3 => Expression.Pi,
                4 => Expression.E,
                5 => C(random.Next(2, 1000)),
                6 => C(-random.Next(2, 1000)),
                7 => C(random.Next(2) == 0 ? 1 : -1, random.Next(2, 1000)),
                _ => C(random.Next(2, 1000), 1009),
            };
        }

        Expression Next() => Tree(random, depth - 1);
        switch (random.Next(10))
        {
            case 0: return new AddExpression(Next(), Next());
            case 1: return new SubtractExpression(Next(), Next());
            case 2: return new MultiplyExpression(Next(), Next());
            case 3: return new DivideExpression(Next(), Next());
            case 4: return new PowerExpression(Next(), Next());
            case 5: return new PowerExpression(Next(), C(1, random.Next(2, 4)));
            case 6: return new NegateExpression(Next());
            case 7:
                var factor = Next();
                return factor is ConstantExpression ? new NegateExpression(factor) : new MultiplyExpression(C(-1), factor);
            case 8: return new FunctionExpression(random.Next(3) switch { 0 => "sin", 1 => "cos", _ => "ln" }, Next());
            default: return new FunctionExpression("exp", Next());
        }
    }

    // The meaning up to what a parser may regroup: + and * are associative, constant quotients and signs are folded,
    // -1 * a is -a, and e^a is exp(a). The order of terms and factors is kept.
    private static string Canonical(Expression e) => Write(Terms(e));

    private sealed record Term(Rational Coefficient, IReadOnlyList<(string Factor, int Power)> Factors);

    private static string Write(IReadOnlyList<Term> terms)
    {
        var text = new StringBuilder();
        foreach (var t in terms)
        {
            text.Append('{').Append(t.Coefficient);
            foreach (var (factor, power) in t.Factors)
            {
                text.Append(power > 0 ? " *" : " /").Append(factor);
            }

            text.Append('}');
        }

        return text.ToString();
    }

    private static IReadOnlyList<Term> Atom(string factor) => [new(Rational.One, [(factor, 1)])];

    private static IReadOnlyList<Term> Flipped(IReadOnlyList<Term> terms) => [.. terms.Select(t => t with { Coefficient = -t.Coefficient })];

    // the sign of a sum is not distributed over its terms: a - (b + c) keeps its brackets
    private static IReadOnlyList<Term> Negated(IReadOnlyList<Term> terms)
        => terms.Count == 1 ? Flipped(terms) : Flipped([Single(terms)]);

    // a sum inside a product gives its leading sign to the product
    private static Term Single(IReadOnlyList<Term> terms)
    {
        if (terms.Count == 1)
        {
            return terms[0];
        }

        bool negative = terms[0].Coefficient.IsNegative;
        return new(negative ? -Rational.One : Rational.One, [("(" + Write(negative ? Flipped(terms) : terms) + ")", 1)]);
    }

    private static IReadOnlyList<Term> Product(IReadOnlyList<Term> left, IReadOnlyList<Term> right, bool divide)
    {
        var a = Single(left);
        var b = Single(right);
        if (!divide)
        {
            return [new(a.Coefficient * b.Coefficient, [.. a.Factors, .. b.Factors])];
        }

        return b.Coefficient.IsZero
            ? [new(a.Coefficient, [.. a.Factors, ("0", -1)])]
            : [new(a.Coefficient / b.Coefficient, [.. a.Factors, .. b.Factors.Select(f => (f.Factor, -f.Power))])];
    }

    private static IReadOnlyList<Term> Terms(Expression e) => e switch
    {
        ConstantExpression c => [new(c.Value, [])],
        VariableExpression v => Atom(v.Name),
        AddExpression a => [.. Terms(a.Left), .. Terms(a.Right)],
        SubtractExpression s => [.. Terms(s.Left), .. Negated(Terms(s.Right))],
        NegateExpression n => Negated(Terms(n.Operand)),
        MultiplyExpression m => Product(Terms(m.Left), Terms(m.Right), divide: false),
        DivideExpression d => Product(Terms(d.Left), Terms(d.Right), divide: true),
        PowerExpression { Left: FunctionExpression { FunctionName: "e" } } p => Atom($"exp({Canonical(p.Right)})"),
        PowerExpression p => Atom($"({Canonical(p.Left)})^({Canonical(p.Right)})"),
        FunctionExpression { FunctionName: "pi" or "e" } f => Atom(f.FunctionName),
        FunctionExpression f => Atom($"{f.FunctionName}({Canonical(f.Argument)})"),
        _ => throw new NotSupportedException(e.GetType().Name),
    };
}
