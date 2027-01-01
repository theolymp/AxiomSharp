using System.Text;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Expressions;

/// <summary>
/// The text of expressions for internal use. The fully bracketed form, <c>((a * b) + c)</c>, is independent of how
/// <c>ToString</c> prints and serves as key: for sorting, comparing, caching and measuring.
/// </summary>
internal static class ExpressionText
{
    [ThreadStatic] private static bool _fullBrackets;

    /// <summary>True while a key is being written; the printers then bracket every operation.</summary>
    internal static bool FullBrackets => _fullBrackets;

    /// <summary>
    /// The fully bracketed text of <paramref name="value"/> (an expression, or anything that prints expressions, such as
    /// a polynomial). Homonymous symbols are numbered as in <c>ToString()</c>.
    /// </summary>
    internal static string Key(object? value)
    {
        bool before = _fullBrackets;
        _fullBrackets = true;
        try { return SymbolNaming.Run(() => value?.ToString() ?? ""); }
        finally { _fullBrackets = before; }
    }

    /// <summary>
    /// The fully bracketed form of <c>ToString("G")</c>: homonymous symbols keep their plain name, unless a naming scope
    /// is already active.
    /// </summary>
    internal static string PlainKey(Expression expression)
    {
        bool before = _fullBrackets;
        _fullBrackets = true;
        try { return expression.ToString("G", null); }
        finally { _fullBrackets = before; }
    }

    // ------------------------------------------------------------------------------- minimal brackets
    //
    // Sum  <  product (also a fraction)  <  unary minus  <  power (right-associative)  <  atom.
    // A node is bracketed when it binds weaker than its place asks for:
    //   sum:        both sides take a sum, the subtrahend takes a product
    //   product:    both factors take a product, the divisor takes a unary minus
    //   unary '-':  takes a product (-a * b has the value of -(a * b)); a second sign is bracketed
    //   power:      base and exponent take atoms only, so 2^(x^y) and x^(-1) stay readable
    // Nodes without an operator of this list (integrals, derivatives) are bracketed wherever they are an operand.

    private const int Loose = 0;
    private const int Sum = 1;
    private const int Product = 2;
    private const int Unary = 3;
    private const int Atom = 5;

    private static readonly Rational Half = new(1, 2);
    private static readonly Rational MinusOne = new(-1);

    /// <summary>The text of <paramref name="expression"/> with only the brackets it needs.</summary>
    internal static string Print(Expression expression)
    {
        // one builder per thread is kept for reuse; a nested call finds none and makes its own
        var text = _spare ?? new StringBuilder(64);
        _spare = null;
        Write(text, expression, Loose);
        var result = text.ToString();
        if (text.Capacity <= 4096)
        {
            _spare = text.Clear();
        }

        return result;
    }

    [ThreadStatic]
    private static StringBuilder? _spare;

    private static void Write(StringBuilder text, Expression e, int needed)
    {
        switch (e)
        {
            case VariableExpression v:
                if (SymbolNaming.IndexOf(v.Symbol) is { } index)
                {
                    text.Append(v.Name).Append("_(").Append(index).Append(')');
                }
                else
                {
                    text.Append(v.Name);
                }

                return;
            case DomainConstrainedExpression aware:
                Write(text, aware.InnerExpression, needed);
                return;
            // derived functions (RootSum, RootOf, ...) write themselves
            case FunctionExpression when e.GetType() != typeof(FunctionExpression):
                goto default;
            case ConstantExpression or NegateExpression or BinaryExpression or FunctionExpression:
                bool bracket = Precedence(e) < needed;
                if (bracket)
                {
                    text.Append('(');
                }

                WriteBare(text, e);
                if (bracket)
                {
                    text.Append(')');
                }

                return;
            default:
                string other = e.ToString("G", null);
                if (needed > Loose && !IsSelfContained(other))
                {
                    text.Append('(').Append(other).Append(')');
                }
                else
                {
                    text.Append(other);
                }

                return;
        }
    }

    private static void WriteBare(StringBuilder text, Expression e)
    {
        switch (e)
        {
            case ConstantExpression c:
                text.Append(c.ToString("G", null));
                return;
            // the brackets of a right-hand sum are not needed: regrouped, its first term can take the minus
            case AddExpression { Right: AddExpression inner } a when LeadsWithMinus(inner):
                WriteBare(text, new AddExpression(new AddExpression(a.Left, inner.Left), inner.Right));
                return;
            case AddExpression { Right: SubtractExpression inner } a when LeadsWithMinus(inner):
                WriteBare(text, new SubtractExpression(new AddExpression(a.Left, inner.Left), inner.Right));
                return;
            case AddExpression a when Subtrahend(a.Right) is { } subtrahend:
                // a + -3 x reads as a - 3 x
                Write(text, a.Left, Sum);
                text.Append(" - ");
                int start = text.Length;
                Write(text, subtrahend, Product);
                if (text[start] == '-')
                {
                    text.Insert(start, '(').Append(')');
                }

                return;
            case AddExpression a:
                Write(text, a.Left, Sum);
                text.Append(" + ");
                Write(text, a.Right, Sum);
                return;
            case SubtractExpression s:
                Write(text, s.Left, Sum);
                text.Append(" - ");
                Write(text, s.Right, Product);
                return;
            case MultiplyExpression m when IsSignedFactor(m):
                WriteNegation(text, m.Right);
                return;
            case MultiplyExpression m:
                Write(text, m.Left, Product);
                text.Append(" * ");
                Write(text, m.Right, Product);
                return;
            case DivideExpression d:
                Write(text, d.Left, Product);
                text.Append(" / ");
                Write(text, d.Right, Unary);
                return;
            case PowerExpression p when IsSquareRoot(p):
                text.Append("sqrt(");
                Write(text, p.Left, Loose);
                text.Append(')');
                return;
            case PowerExpression p:
                Write(text, p.Left, Atom);
                text.Append('^');
                Write(text, p.Right, Atom);
                return;
            case NegateExpression n:
                WriteNegation(text, n.Operand);
                return;
            case FunctionExpression f when f.Argument is ConstantExpression { IsApproximate: false, Value.IsOne: true } && f.FunctionName is "pi" or "e":
                text.Append(f.FunctionName);
                return;
            case FunctionExpression f:
                text.Append(f.FunctionName).Append('(');
                Write(text, f.Argument, Loose);
                text.Append(')');
                return;
            default:
                text.Append(e.ToString("G", null));
                return;
        }
    }

    private static void WriteNegation(StringBuilder text, Expression operand)
    {
        text.Append('-');
        int start = text.Length;
        Write(text, operand, Product);
        if (text.Length > start && text[start] == '-')
        {
            text.Insert(start, '(').Append(')');
        }
    }

    private static bool LeadsWithMinus(BinaryExpression sum) => sum.Left switch
    {
        AddExpression or SubtractExpression => LeadsWithMinus((BinaryExpression)sum.Left),
        var term => Subtrahend(term) is not null,
    };

    // t with term = -t, for a term whose leading factor is an exact negative number; null otherwise
    internal static Expression? Subtrahend(Expression term)
    {
        switch (term)
        {
            case ConstantExpression { IsApproximate: false } c when c.Value.IsNegative:
                return new ConstantExpression(-c.Value);
            case DomainConstrainedExpression aware:
                return Subtrahend(aware.InnerExpression);
            case NegateExpression n:
                return n.Operand;
            case MultiplyExpression m when Subtrahend(m.Left) is { } left:
                return left is ConstantExpression { Value.IsOne: true } ? m.Right : new MultiplyExpression(left, m.Right);
            case DivideExpression d when Subtrahend(d.Left) is { } numerator:
                return new DivideExpression(numerator, d.Right);
            default:
                return null;
        }
    }

    // -1 * x reads as -x
    private static bool IsSignedFactor(MultiplyExpression m) =>
        m.Left is ConstantExpression { IsApproximate: false } c && c.Value == MinusOne && m.Right is not ConstantExpression;

    private static bool IsSquareRoot(PowerExpression p) => p.Right is ConstantExpression { IsApproximate: false } c && c.Value == Half;

    private static int Precedence(Expression e) => e switch
    {
        ConstantExpression c => c.IsApproximate ? Loose : !c.Value.IsInteger ? Product : c.Value.IsNegative ? Unary : Atom,
        AddExpression or SubtractExpression => Sum,
        MultiplyExpression m when IsSignedFactor(m) => NegationPrecedence(m.Right),
        MultiplyExpression or DivideExpression => Product,
        PowerExpression p => IsSquareRoot(p) ? Atom : Atom - 1,
        NegateExpression n => NegationPrecedence(n.Operand),
        DomainConstrainedExpression aware => Precedence(aware.InnerExpression),
        VariableExpression => Atom,
        FunctionExpression when e.GetType() == typeof(FunctionExpression) => Atom,
        _ => IsSelfContained(e.ToString("G", null)) ? Atom : Loose,
    };

    // -a * b and -a / b bind like the product they negate
    private static int NegationPrecedence(Expression operand) =>
        Precedence(operand) == Product && !StartsWithSign(operand) ? Product : Unary;

    private static bool StartsWithSign(Expression e) => e switch
    {
        ConstantExpression c => !c.IsApproximate && c.Value.IsNegative,
        NegateExpression => true,
        MultiplyExpression m when IsSignedFactor(m) => true,
        MultiplyExpression or DivideExpression => Precedence(((BinaryExpression)e).Left) >= Product && StartsWithSign(((BinaryExpression)e).Left),
        DomainConstrainedExpression aware => StartsWithSign(aware.InnerExpression),
        _ => false,
    };

    // a name, a call, an index or a bracketed list: no operator or blank outside brackets
    private static bool IsSelfContained(string text)
    {
        if (text.Length == 0 || text[0] == '\u222B' || text.StartsWith("d/", StringComparison.Ordinal) || text.StartsWith("lim ", StringComparison.Ordinal))
        {
            return false;
        }

        int depth = 0;
        foreach (char c in text)
        {
            if (c is '(' or '[' or '{')
            {
                depth++;
            }
            else if (c is ')' or ']' or '}')
            {
                depth--;
            }
            else if (depth == 0 && c is ' ' or '+' or '-' or '*' or '/' or '^')
            {
                return false;
            }
        }

        return true;
    }

    // Operands of a formula that is composed as text. A value that is no expression prints as it is.

    /// <summary>The text of <paramref name="value"/> as factor or numerator, also before a unit or a juxtaposed letter.</summary>
    internal static string Factor(object? value) => Operand(value, Product);

    /// <summary>The text of <paramref name="value"/> to the right of <c>/</c>.</summary>
    internal static string Divisor(object? value) => Operand(value, Unary);

    /// <summary>The text of <paramref name="value"/> as base of a power, also before a superscript.</summary>
    internal static string Base(object? value) => Operand(value, Atom);

    private static string Operand(object? value, int needed)
    {
        if (value is not Expression e || FullBrackets)
        {
            return value?.ToString() ?? "";
        }

        return SymbolNaming.Run(() =>
        {
            var text = new StringBuilder(64);
            Write(text, e, needed);
            return text.ToString();
        });
    }
}
