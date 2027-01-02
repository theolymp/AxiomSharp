using System.Globalization;
using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Expressions;

public abstract partial record Expression
{
    /// <summary>
    /// Reads an expression written as plain text, the way it is typed: <c>x^2 sin x</c>, <c>2x + 1</c>, <c>sqrt(x)/3</c>, <c>e^(-t) cos 2t</c>, <c>|x - 1|</c>.
    /// </summary>
    /// <remarks>
    /// <para>Rules, from weakest to strongest binding: <c>+</c> and <c>-</c>; <c>*</c>, <c>/</c> and juxtaposition (<c>2x</c>, <c>x y</c>, <c>(x+1)(x-1)</c>), all
    /// left to right, so <c>1/2x</c> is $\tfrac12 x$; a leading minus; <c>^</c> (also <c>**</c>), right to left, so <c>-x^2</c> is $-(x^2)$ and <c>2^3^2</c> is $2^9$.</para>
    /// <para>A run of letters is split from the left into the longest known names: functions (<c>sin</c>, <c>arctan</c>, <c>sqrt</c>, <c>exp</c>, <c>ln</c>, <c>log</c>, ...),
    /// the constants <c>pi</c> and <c>e</c>, and Greek letter names (<c>alpha</c>, <c>theta</c>, ...); every other letter is a variable of its own.
    /// So <c>xy</c> is $x\,y$, <c>2xsinx</c> is $2x\sin x$ and <c>theta</c> one variable. Letters followed by digits or an underscore form one name
    /// (<c>x1</c>, <c>x_max</c>).</para>
    /// <para>A function takes its argument in parentheses, or without them the following product up to the next function or operator:
    /// <c>sin 2x cos x</c> is $\sin(2x)\cos(x)$ and <c>sin x^2</c> is $\sin(x^2)$. A power right after the name raises the value:
    /// <c>sin^2 x</c> is $(\sin x)^2$. <c>log_b(x)</c> is the logarithm to base $b$. Decimals are read exactly (<c>0.1</c> is $\tfrac{1}{10}$).
    /// <c>e^x</c> is read as $\exp(x)$.
    /// The symbols <c>π</c>, <c>√</c>, <c>·</c>, <c>×</c>, <c>−</c>, <c>²</c> and <c>³</c> are understood too.</para>
    /// </remarks>
    /// <param name="text">The text.</param>
    /// <exception cref="FormatException">The text is no expression, or it is nested more than 400 levels deep; the message names the position.</exception>
    /// <example><code>
    /// var f = Expression.Parse("2x^2 - 3x + 1");
    /// var value = f.Evaluate(("x", 3));     // 10
    /// </code></example>
    public static Expression Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new TextParser(text).ParseAll();
    }

    /// <summary>Like <see cref="Parse(string)"/>, but returns false instead of throwing when the text is no expression.</summary>
    public static bool TryParse(string? text, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Expression? result)
    {
        result = null;
        if (text is null)
        {
            return false;
        }

        try
        {
            result = Parse(text);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private sealed class TextParser
    {
        // Nesting of parentheses, functions, signs and exponents; deeper text would overflow a 1 MB thread stack.
        private const int MaxDepth = 400;

        private int _depth;

        private enum Kind { Number, Name, Function, Op, End }

        private readonly record struct Token(Kind Kind, string Text, int Position, Rational Value = default);

        private static readonly string[] Functions =
        [
            "sqrt", "cbrt", "abs", "sign", "sgn", "floor", "ceil", "ceiling", "exp", "ln", "log", "lg", "ld", "lb", "gamma",
            "sin", "cos", "tan", "cot", "sec", "csc", "arcsin", "arccos", "arctan", "arccot", "asin", "acos", "atan", "acot",
            "sinh", "cosh", "tanh", "coth", "sech", "csch", "arsinh", "arcosh", "artanh", "arcsinh", "arccosh", "arctanh", "asinh", "acosh", "atanh",
            "arcoth", "arsech", "arcsch", "acoth", "asech", "acsch", "arccoth", "arcsech", "arccsch", "asec", "acsc", "arcsec", "arccsc",
            "lambertw", "lambertwm",
        ];

        private static readonly string[] Greek = ["alpha", "beta", "delta", "epsilon", "theta", "lambda", "rho", "sigma", "tau", "phi", "psi", "omega"];

        private static readonly string[] Names = [.. Functions.Concat(Greek).Append("pi").OrderByDescending(n => n.Length)];

        private readonly List<Token> _tokens = [];
        private int _next;

        public TextParser(string text) => Tokenize(text);

        public Expression ParseAll()
        {
            if (Peek.Kind == Kind.End)
            {
                throw Error("The text is empty.", Peek);
            }

            var e = Sum();
            if (Peek.Kind != Kind.End)
            {
                throw Error($"Unexpected '{Peek.Text}'.", Peek);
            }

            return e;
        }

        private Token Peek => _tokens[_next];

        private Token Take() => _tokens[_next++];

        private bool IsOp(string op) => Peek.Kind == Kind.Op && Peek.Text == op;

        private void Expect(string op)
        {
            if (!IsOp(op))
            {
                throw Error(Peek.Kind == Kind.End ? $"'{op}' is missing at the end." : $"'{op}' expected instead of '{Peek.Text}'.", Peek);
            }

            _next++;
        }

        private static FormatException Error(string message, Token at) => new($"{message} (position {at.Position + 1})");

        private Expression Sum()
        {
            var e = Product(stopAtFunction: false);
            while (IsOp("+") || IsOp("-"))
            {
                var op = Take().Text;
                var r = Product(stopAtFunction: false);
                e = op == "+" ? e + r : e - r;
            }
            return e;
        }

        private bool StartsFactor => Peek.Kind is Kind.Number or Kind.Name or Kind.Function || IsOp("(") || IsOp("√");

        private Expression Product(bool stopAtFunction)
        {
            var e = Unary(stopAtFunction);
            while (true)
            {
                if (IsOp("*") || IsOp("/"))
                {
                    if (stopAtFunction)
                    {
                        return e;
                    }

                    var op = Take().Text;
                    var r = Unary(stopAtFunction);
                    e = op == "*" ? e * r : e / r;
                }
                else if (StartsFactor && !(stopAtFunction && Peek.Kind == Kind.Function))
                {
                    e *= Power(stopAtFunction);
                }
                else if (IsOp("|") && !_inBars)
                {
                    e *= Power(stopAtFunction);
                }
                else
                {
                    return e;
                }
            }
        }

        private Expression Nested(Func<bool, Expression> parse, bool stopAtFunction)
        {
            if (++_depth > MaxDepth)
            {
                throw Error($"The expression is nested more than {MaxDepth} levels deep.", Peek);
            }

            var e = parse(stopAtFunction);
            _depth--;
            return e;
        }

        private Expression Unary(bool stopAtFunction)
        {
            if (IsOp("-"))
            {
                _next++;
                return -Nested(Unary, stopAtFunction);
            }
            if (IsOp("+"))
            {
                _next++;
                return Nested(Unary, stopAtFunction);
            }
            return Power(stopAtFunction);
        }

        private Expression Power(bool stopAtFunction)
        {
            var b = Atom();
            if (!IsOp("^"))
            {
                return b;
            }

            _next++;
            var exponent = Nested(Unary, stopAtFunction: true);
            return b is FunctionExpression { FunctionName: "e" } ? Exp(exponent) : Pow(b, exponent);
        }

        private bool _inBars;

        private Expression Atom()
        {
            var t = Take();
            switch (t.Kind)
            {
                case Kind.Number:
                    return Constant(t.Value);
                case Kind.Name:
                    return t.Text switch { "pi" => Pi, "e" => E, _ => Variable(t.Text) };
                case Kind.Function:
                    return Nested(_ => Apply(t), false);
                case Kind.Op when t.Text == "(":
                    {
                        var outer = _inBars;
                        _inBars = false;
                        var e = Nested(_ => Sum(), false);
                        _inBars = outer;
                        Expect(")");
                        return e;
                    }
                case Kind.Op when t.Text == "|" && !_inBars:
                    {
                        _inBars = true;
                        var e = Nested(_ => Sum(), false);
                        _inBars = false;
                        Expect("|");
                        return Abs(e);
                    }
                case Kind.Op when t.Text == "√":
                    return Sqrt(Nested(Power, stopAtFunction: true));
                default:
                    throw Error(t.Kind == Kind.End ? "The expression ends too early." : $"Unexpected '{t.Text}'.", t);
            }
        }

        private Expression Apply(Token f)
        {
            Expression? @base = null;
            if (f.Text == "log" && IsOp("_"))
            {
                _next++;
                @base = Atom();
            }
            Expression? power = null;
            if (IsOp("^"))
            {
                _next++;
                power = Nested(Unary, stopAtFunction: true);
            }
            Expression argument;
            if (IsOp("("))
            {
                _next++;
                var outer = _inBars;
                _inBars = false;
                argument = Sum();
                _inBars = outer;
                Expect(")");
                if (IsOp(","))
                {
                    throw Error("Functions take one argument here.", Peek);
                }
            }
            else if (StartsFactor)
            {
                argument = Product(stopAtFunction: true);
            }
            else
            {
                throw Error($"'{f.Text}' needs an argument.", Peek);
            }

            var value = @base is not null ? Log(argument, @base) : f.Text switch
            {
                "sqrt" => Sqrt(argument),
                "exp" => Exp(argument),
                "abs" => Abs(argument),
                _ => new FunctionExpression(f.Text, argument),
            };
            return power is null ? value : Pow(value, power);
        }

        private void Tokenize(string s)
        {
            int i = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if (char.IsWhiteSpace(c))
                {
                    i++;
                    continue;
                }
                int start = i;
                if (char.IsAsciiDigit(c) || (c == '.' && i + 1 < s.Length && char.IsAsciiDigit(s[i + 1])))
                {
                    while (i < s.Length && char.IsAsciiDigit(s[i]))
                    {
                        i++;
                    }

                    int dot = -1;
                    if (i < s.Length && s[i] == '.' && i + 1 < s.Length && char.IsAsciiDigit(s[i + 1]))
                    {
                        dot = i++;
                        while (i < s.Length && char.IsAsciiDigit(s[i]))
                        {
                            i++;
                        }
                    }
                    var digits = s[start..i].Replace(".", "", StringComparison.Ordinal);
                    var n = BigInteger.Parse(digits.Length == 0 ? "0" : digits, CultureInfo.InvariantCulture);
                    var value = dot < 0 ? new Rational(n) : new Rational(n, BigInteger.Pow(10, i - dot - 1));
                    _tokens.Add(new Token(Kind.Number, s[start..i], start, value));
                    continue;
                }
                if (char.IsAsciiLetter(c))
                {
                    while (i < s.Length && char.IsAsciiLetter(s[i]))
                    {
                        i++;
                    }

                    if (i < s.Length && (char.IsAsciiDigit(s[i]) || (s[i] == '_' && s[start..i] != "log")))
                    {
                        // letters with digits or an underscore: one name, unless it starts with a function (sin2x stays sin 2x)
                        var head = s[start..i];
                        if (!Functions.Contains(head) || s[i] == '_')
                        {
                            while (i < s.Length && (char.IsAsciiLetterOrDigit(s[i]) || s[i] == '_'))
                            {
                                i++;
                            }

                            _tokens.Add(new Token(Kind.Name, s[start..i], start));
                            continue;
                        }
                    }
                    SplitLetters(s[start..i], start);
                    continue;
                }
                i++;
                switch (c)
                {
                    case '*' when i < s.Length && s[i] == '*':
                        i++;
                        _tokens.Add(new Token(Kind.Op, "^", start));
                        break;
                    case '+' or '-' or '*' or '/' or '^' or '(' or ')' or '|' or ',' or '_':
                        _tokens.Add(new Token(Kind.Op, c.ToString(), start));
                        break;
                    case '[' or '{':
                        _tokens.Add(new Token(Kind.Op, "(", start));
                        break;
                    case ']' or '}':
                        _tokens.Add(new Token(Kind.Op, ")", start));
                        break;
                    case '·' or '×' or '⋅':
                        _tokens.Add(new Token(Kind.Op, "*", start));
                        break;
                    case '−':
                        _tokens.Add(new Token(Kind.Op, "-", start));
                        break;
                    case '÷':
                        _tokens.Add(new Token(Kind.Op, "/", start));
                        break;
                    case 'π':
                        _tokens.Add(new Token(Kind.Name, "pi", start));
                        break;
                    case '√':
                        _tokens.Add(new Token(Kind.Op, "√", start));
                        break;
                    case '²' or '³':
                        _tokens.Add(new Token(Kind.Op, "^", start));
                        _tokens.Add(new Token(Kind.Number, c == '²' ? "2" : "3", start, new Rational(c == '²' ? 2 : 3)));
                        break;
                    default:
                        throw new FormatException($"Unexpected character '{c}'. (position {start + 1})");
                }
            }
            _tokens.Add(new Token(Kind.End, "", s.Length));
        }

        private void SplitLetters(string run, int offset)
        {
            int p = 0;
            while (p < run.Length)
            {
                var name = Names.FirstOrDefault(n => string.CompareOrdinal(run, p, n, 0, n.Length) == 0 && p + n.Length <= run.Length);
                if (name is null)
                {
                    _tokens.Add(new Token(Kind.Name, run[p].ToString(), offset + p));
                    p++;
                }
                else
                {
                    _tokens.Add(new Token(Functions.Contains(name) ? Kind.Function : Kind.Name, name, offset + p));
                    p += name.Length;
                }
            }
        }
    }
}
