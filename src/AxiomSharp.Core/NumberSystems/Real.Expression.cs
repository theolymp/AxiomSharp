#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;
using Expression = AxiomSharp.Core.Expressions.Expression;

namespace AxiomSharp.Core.NumberSystems;

// Real <-> Expression.
public abstract partial class Real
{
    /// <summary>
    /// The exact symbolic form of this number as an <see cref="Expression"/>: a constant, a sum of
    /// <c>c * sqrt(d)</c> terms, or the expression tree of a lazy value. <c>expr.ToReal().ToExpression()</c> is
    /// equivalent to <c>expr</c> up to the exact simplifications done by <see cref="Real"/>.
    /// </summary>
    public Expression ToExpression()
    {
        switch (this)
        {
            case RationalReal r:
                return Expression.Constant(r.Q);
            case SurdReal s:
                Expression? sum = null;
                foreach (var t in s.Terms)
                {
                    Expression term = t.D.IsOne
                        ? Expression.Constant(t.C)
                        : t.C.IsOne ? Expression.Sqrt(Expression.Constant(new Rational(t.D)))
                        : t.C.Numerator == -1 && t.C.IsInteger ? -Expression.Sqrt(Expression.Constant(new Rational(t.D)))
                        : Expression.Constant(t.C) * Expression.Sqrt(Expression.Constant(new Rational(t.D)));
                    sum = sum is null ? term : sum + term;
                }
                return sum!;
            default:
                return ((LazyReal)this).ToExpr();
        }
    }

    /// <summary>
    /// Evaluates a <b>closed</b> expression (no variables) exactly: constants, $+ - \times /$, powers with exact or
    /// real exponents, <c>sqrt</c>, <c>cbrt</c>, <c>exp</c>, <c>ln</c>, <c>log2</c>, <c>log10</c>, the trigonometric, inverse trigonometric
    /// and hyperbolic functions, <c>pi</c>, <c>e</c>, <c>abs</c>, <c>sign</c>, <c>floor</c>, <c>ceil</c>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The expression contains a variable.</exception>
    /// <exception cref="NotSupportedException">The expression contains a function or node that has no <see cref="Real"/> form.</exception>
    public static Real FromExpression(Expression expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        switch (expression)
        {
            case ConstantExpression c: return Of(c.Value);
            case AddExpression a: return FromExpression(a.Left) + FromExpression(a.Right);
            case SubtractExpression s: return FromExpression(s.Left) - FromExpression(s.Right);
            case MultiplyExpression m: return FromExpression(m.Left) * FromExpression(m.Right);
            case DivideExpression { Left: FunctionExpression { FunctionName: KnownFunctions.Ln } ln, Right: FunctionExpression { FunctionName: KnownFunctions.Ln } lb }:
                return Log(FromExpression(ln.Argument), FromExpression(lb.Argument));
            case DivideExpression d: return FromExpression(d.Left) / FromExpression(d.Right);
            case NegateExpression n: return -FromExpression(n.Operand);
            case PowerExpression p: return Pow(FromExpression(p.Left), FromExpression(p.Right));
            case VariableExpression v:
                throw new InvalidOperationException($"The expression is not closed: it contains the variable '{v}'.");
            case RootOfExpression { IsReal: true } r: return new RootOfNode(r);
            case FunctionExpression f: return FromFunction(f.FunctionName.ToLowerInvariant(), f.Argument);
            default:
                throw new NotSupportedException($"{expression.GetType().Name} has no exact real value.");
        }
    }

    private static Real FromFunction(string name, Expression argument)
    {
        if (name == "pi")
        {
            return Pi;
        }

        if (name == "e")
        {
            return E;
        }

        return Apply(name, FromExpression(argument));
    }

    // The function of the given (lower-case) name at x; NotSupportedException if there is no exact real form.
    internal static Real Apply(string name, Real x)
    {
        var two = Of(new Rational(2));
        return name switch
        {
            "sqrt" => Sqrt(x),
            "cbrt" => Cbrt(x),
            "abs" => Abs(x),
            "sign" or "sgn" => Of(new Rational(x.Sign)),
            "floor" => Floor(x),
            "ceil" or "ceiling" => Ceiling(x),
            "exp" => Exp(x),
            "ln" or "log" => Ln(x),
            "log10" or "lg" => Log10(x),
            "log2" or "ld" or "lb" => Log2(x),
            "sin" => Sin(x),
            "cos" => Cos(x),
            "tan" => Tan(x),
            "cot" => Cos(x) / Sin(x),
            "sec" => One / Cos(x),
            "csc" => One / Sin(x),
            "arcsin" or "asin" => Asin(x),
            "arccos" or "acos" => Acos(x),
            "arctan" or "atan" => Atan(x),
            "lambertw" => LambertW(x),
            "lambertwm" => LambertWm1(x),
            _ when Expression.IsPolyLog(name, out var order) => PolyLog(order, x),
            "arccot" or "acot" => Pi / two - Atan(x),
            "sinh" => Sinh(x),
            "cosh" => Cosh(x),
            "tanh" => Tanh(x),
            "coth" => Cosh(x) / Sinh(x),
            "sech" => One / Cosh(x),
            "csch" => One / Sinh(x),
            "arsinh" or "asinh" or "arcsinh" => Asinh(x),
            "arcosh" or "acosh" or "arccosh" => Acosh(x),
            "artanh" or "atanh" or "arctanh" => Atanh(x),
            "arcoth" or "acoth" or "arccoth" => Atanh(One / x),
            "arsech" or "asech" or "arcsech" => Acosh(One / x),
            "arcsch" or "acsch" or "arccsch" => Asinh(One / x),
            "asec" or "arcsec" => Acos(One / x),
            "acsc" or "arccsc" => Asin(One / x),
            _ => throw new NotSupportedException($"The function '{name}' has no exact real form."),
        };
    }

    // ---- plain-text form: ASCII names, rational coefficients as a/b; prec: 0 sum, 1 product, 2 atom ----

    private static string Paren(Real x, int minPrec)
    {
        var s = Symbolic(x, out var prec);
        return prec < minPrec ? "(" + s + ")" : s;
    }

    private static string Symbolic(Real x, out int prec)
    {
        switch (x)
        {
            case RationalReal r:
                prec = r.Q.IsInteger ? (r.Q.IsNegative ? 0 : 2) : 1;
                return r.Q.ToString();
            case SurdReal s:
                {
                    var sb = new System.Text.StringBuilder();
                    foreach (var t in s.Terms)
                    {
                        string body = t.D.IsOne ? "" : $"sqrt({t.D})";
                        var abs = Rational.Abs(t.C);
                        string mag = t.D.IsOne ? abs.ToString() : abs.IsOne ? body : abs + "*" + body;
                        if (sb.Length == 0)
                        {
                            sb.Append(t.C.IsNegative ? "-" + mag : mag);
                        }
                        else
                        {
                            sb.Append(t.C.IsNegative ? " - " : " + ").Append(mag);
                        }
                    }
                    prec = s.Terms.Length == 1 && !s.Terms[0].C.IsNegative ? (s.Terms[0].C.IsOne ? 2 : 1) : 0;
                    return sb.ToString();
                }
            case PiNode: prec = 2; return "pi";
            case ENode: prec = 2; return "e";
            case NegNode n: prec = 0; return "-" + Paren(n.A, 1);
            case AddNode a: prec = 0; return Paren(a.A, 0) + " + " + Paren(a.B, 0);
            case MulNode m:
                prec = 1;
                if (m.A is RationalReal { Q.IsInteger: false } q)
                {
                    return (q.Q.Numerator.IsOne ? "" : q.Q.Numerator + "*") + Paren(m.B, 2) + "/" + q.Q.Denominator;
                }

                return Paren(m.A, 1) + "*" + Paren(m.B, 1);
            case InvNode i: prec = 1; return "1/" + Paren(i.A, 2);
            case SqrtNode sq: prec = 2; return "sqrt(" + Symbolic(sq.A, out _) + ")";
            case RootOfNode ro: prec = 2; return ro.Definition.ToString();
            case RootNode rt: prec = 2; return $"root({Symbolic(rt.A, out _)}, {rt.K})";
            case ExpNode ex: prec = 2; return "exp(" + Symbolic(ex.A, out _) + ")";
            case LnNode ln: prec = 2; return "ln(" + Symbolic(ln.A, out _) + ")";
            case SinNode sn: prec = 2; return "sin(" + Symbolic(sn.A, out _) + ")";
            case CosNode cs: prec = 2; return "cos(" + Symbolic(cs.A, out _) + ")";
            case AtanNode at: prec = 2; return "atan(" + Symbolic(at.A, out _) + ")";
            default: throw new InvalidOperationException();
        }
    }
}
