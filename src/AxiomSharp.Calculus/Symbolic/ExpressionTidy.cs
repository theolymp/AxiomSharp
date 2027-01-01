using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

/// <summary>
/// Light-weight, <b>semantics-preserving</b> clean-up of expression trees produced by differentiation and
/// integration: constant folding, neutral elements ($x + 0$, $1\cdot x$, $x^{1}$), signs, collection of
/// powers of the same base, exact values of elementary functions at special points ($\sin 0$, $e^{0}$,
/// $\ln 1$, $\sqrt{4}$) and, for polynomials in one variable, the canonical form $c_n x^{n} + \dots + c_0$.
/// </summary>
/// <remarks>
/// Unlike a full simplifier it never applies identities that change the domain (it does not cancel $x/x$),
/// so the tidied expression has the same value wherever the original one is defined.
/// </remarks>
public static class ExpressionTidy
{
    private static readonly Expression Zero = Expression.Constant(Rational.Zero);
    private static readonly Expression One = Expression.Constant(Rational.One);

    /// <summary>Returns the tidied expression (see <see cref="ExpressionTidy"/>).</summary>
    public static Expression Tidy(this Expression expression)
    {
        ArgumentNullException.ThrowIfNull(expression);
        var t = Clean(expression);
        return Canonical(t);
    }

    private static Expression Canonical(Expression e)
    {
        var vars = e.GetVariables();
        if (vars.Count > 1 || e is ConstantExpression or VariableExpression || Symbol.HasHomonyms && e.GetSymbols().Count > 1)
        {
            return e;
        }

        var name = vars.Count == 1 ? vars.First() : "x";
        if (!Polynomial.TryFrom(e, name, out var p))
        {
            return e;
        }
        // the same symbol, with its domain, and not the shared one of that name
        var canonical = p.ToExpression(vars.Count == 1 ? new VariableExpression(e.GetSymbols()[0]) : Expression.Variable(name));
        return Size(canonical) <= Size(e) ? canonical : e;
    }

    /// <summary>Number of nodes of an expression tree.</summary>
    internal static int Size(Expression e)
    {
        var pending = new Stack<Expression>();
        pending.Push(e);
        int n = 0;
        while (pending.TryPop(out var node))
        {
            n++;
            foreach (var c in node is MultiArgFunctionExpression m ? m.Args : (IReadOnlyList<Expression>)node.GetChildren())
            {
                pending.Push(c);
            }
        }

        return n;
    }

    private static bool IsConst(Expression e, out Rational v)
    {
        if (e is ConstantExpression c) { v = c.Value; return true; }
        v = Rational.Zero;
        return false;
    }

    private static Expression C(Rational v) => Expression.Constant(v);

    private static bool IsChain(Expression e) => e.GetType() == typeof(AddExpression) || e.GetType() == typeof(SubtractExpression)
        || e.GetType() == typeof(MultiplyExpression) || e.GetType() == typeof(DivideExpression);

    // The left spine of +, -, * and / is tidied in a loop, so long chains do not recurse once per operand.
    private static Expression CleanChain(Expression e)
    {
        var spine = new Stack<BinaryExpression>();
        while (IsChain(e))
        {
            spine.Push((BinaryExpression)e);
            e = ((BinaryExpression)e).Left;
        }

        var result = Clean(e);
        while (spine.TryPop(out var node))
        {
            var right = Clean(node.Right);
            result = node switch
            {
                AddExpression => Add(result, right),
                SubtractExpression => Sub(result, right),
                MultiplyExpression => Mul(result, right),
                _ => Div(result, right),
            };
        }

        return result;
    }

    private static Expression Clean(Expression e)
    {
        switch (e)
        {
            case ConstantExpression or VariableExpression:
                return e;

            case BinaryExpression when IsChain(e):
                return CleanChain(e);

            case PowerExpression p when p.GetType() == typeof(PowerExpression):
                return Pow(Clean(p.Base), Clean(p.Exponent));

            case NegateExpression n when n.GetType() == typeof(NegateExpression):
                return Neg(Clean(n.Operand));

            case MultiArgFunctionExpression mf:
                return new MultiArgFunctionExpression(mf.FunctionName, mf.Args.Select(Clean));

            case RootSumExpression sum:
                return Clean(sum.Term) is var term && term.IsZero ? Zero : sum.WithTerm(term);

            case FunctionExpression f when f.GetType() == typeof(FunctionExpression):
                return Func(f.FunctionName, Clean(f.Argument));

            default:
                return e;
        }
    }

    internal static Expression Add(Expression a, Expression b)
    {
        if (IsConst(a, out var x) && IsConst(b, out var y))
        {
            return C(x + y);
        }

        if (a.IsZero)
        {
            return b;
        }

        if (b.IsZero)
        {
            return a;
        }

        if (b is NegateExpression nb)
        {
            return Sub(a, nb.Operand);
        }

        if (IsConst(b, out var bv) && bv.IsNegative)
        {
            return Sub(a, C(-bv));
        }

        if (a is NegateExpression na)
        {
            return Sub(b, na.Operand);
        }

        if (a.Equals(b))
        {
            return Mul(C(2), a);
        }

        if (SplitCoefficient(a, out var ca, out var ra) && SplitCoefficient(b, out var cb, out var rb) && ra.Equals(rb))
        {
            return Mul(C(ca + cb), ra);
        }

        return new AddExpression(a, b);
    }

    internal static Expression Sub(Expression a, Expression b)
    {
        if (IsConst(a, out var x) && IsConst(b, out var y))
        {
            return C(x - y);
        }

        if (b.IsZero)
        {
            return a;
        }

        if (a.IsZero)
        {
            return Neg(b);
        }

        if (b is NegateExpression nb)
        {
            return Add(a, nb.Operand);
        }

        if (IsConst(b, out var bv) && bv.IsNegative)
        {
            return Add(a, C(-bv));
        }

        if (a.Equals(b))
        {
            return Zero;
        }

        if (SplitCoefficient(a, out var ca, out var ra) && SplitCoefficient(b, out var cb, out var rb) && ra.Equals(rb))
        {
            return Mul(C(ca - cb), ra);
        }

        return new SubtractExpression(a, b);
    }

    // c * r  ->  (c, r);  r -> (1, r)
    private static bool SplitCoefficient(Expression e, out Rational c, out Expression rest)
    {
        if (e is MultiplyExpression { Left: ConstantExpression k } m && m.GetType() == typeof(MultiplyExpression))
        {
            c = k.Value;
            rest = m.Right;
            return true;
        }
        if (e is NegateExpression n && n.GetType() == typeof(NegateExpression))
        {
            if (SplitCoefficient(n.Operand, out var c2, out rest)) { c = -c2; return true; }
        }
        if (e is ConstantExpression) { c = Rational.Zero; rest = e; return false; }
        c = Rational.One;
        rest = e;
        return true;
    }

    internal static Expression Mul(Expression a, Expression b)
    {
        if (IsConst(a, out var x) && IsConst(b, out var y))
        {
            return C(x * y);
        }

        if (a.IsZero || b.IsZero)
        {
            return Zero;
        }

        if (a.IsOne)
        {
            return b;
        }

        if (b.IsOne)
        {
            return a;
        }

        if (IsConst(b, out _) && !IsConst(a, out _))
        {
            return Mul(b, a);
        }

        if (IsConst(a, out var av))
        {
            if (av == -1)
            {
                return Neg(b);
            }

            if (b is MultiplyExpression { Left: ConstantExpression bc } bm)
            {
                return Mul(C(av * bc.Value), bm.Right);
            }

            if (b is NegateExpression bn)
            {
                return Mul(C(-av), bn.Operand);
            }

            if (b is DivideExpression { Left: ConstantExpression dc } bd)
            {
                return Div(C(av * dc.Value), bd.Right);
            }
        }
        if (a is NegateExpression na)
        {
            return Neg(Mul(na.Operand, b));
        }

        if (b is NegateExpression nb2)
        {
            return Neg(Mul(a, nb2.Operand));
        }
        // move constants of the right factor to the front: a * (c * r) -> c * (a * r)
        if (b is MultiplyExpression { Left: ConstantExpression rc } rm && !IsConst(a, out _))
        {
            return Mul(rc, Mul(a, rm.Right));
        }

        if (a is MultiplyExpression { Left: ConstantExpression lc } lm)
        {
            return Mul(lc, Mul(lm.Right, b));
        }
        // powers of the same base: x^m x^n = x^(m+n)
        var (ba, ea) = BaseExponent(a);
        var (bb, eb) = BaseExponent(b);
        if (ba.Equals(bb) && IsConst(ea, out var m1) && IsConst(eb, out var n1) && m1.IsInteger && n1.IsInteger)
        {
            return Pow(ba, C(m1 + n1));
        }

        return new MultiplyExpression(a, b);
    }

    private static (Expression Base, Expression Exponent) BaseExponent(Expression e)
        => e is PowerExpression p && p.GetType() == typeof(PowerExpression) ? (p.Base, p.Exponent) : (e, One);

    internal static Expression Div(Expression a, Expression b)
    {
        if (IsConst(b, out var y) && !y.IsZero)
        {
            if (IsConst(a, out var x))
            {
                return C(x / y);
            }

            if (y.IsOne)
            {
                return a;
            }

            return Mul(C(y.Reciprocal()), a);
        }
        if (a.IsZero && !b.IsZero)
        {
            return Zero;
        }

        if (a is NegateExpression na)
        {
            return Neg(Div(na.Operand, b));
        }

        if (b is NegateExpression nb)
        {
            return Neg(Div(a, nb.Operand));
        }

        if (a is MultiplyExpression { Left: ConstantExpression ac } am && !ac.Value.IsOne)
        {
            return Mul(ac, Div(am.Right, b));
        }

        return new DivideExpression(a, b);
    }

    internal static Expression Pow(Expression b, Expression e)
    {
        if (IsConst(e, out var n))
        {
            if (n.IsZero)
            {
                return One;
            }

            if (n.IsOne)
            {
                return b;
            }

            if (IsConst(b, out var bv))
            {
                if (n.IsInteger && BigInteger.Abs(n.Numerator) <= 64 && !(bv.IsZero && n.IsNegative))
                {
                    return C(Rational.Pow(bv, (int)n.Numerator));
                }

                if (bv.IsOne)
                {
                    return One;
                }

                if (!bv.IsNegative && TryExactRoot(bv, n, out var root))
                {
                    return C(root);
                }
            }
            if (b is PowerExpression inner && inner.GetType() == typeof(PowerExpression)
                && IsConst(inner.Exponent, out var m) && n.IsInteger)
            {
                return Pow(inner.Base, C(m * n));
            }
        }
        if (b.IsOne)
        {
            return One;
        }

        return new PowerExpression(b, e);
    }

    private static bool TryExactRoot(Rational b, Rational exponent, out Rational value)
    {
        value = Rational.Zero;
        if (exponent.Denominator > 16 || BigInteger.Abs(exponent.Numerator) > 64)
        {
            return false;
        }

        var root = RationalMath.Root(b, (int)exponent.Denominator, 20);
        if (Rational.Pow(root, (int)exponent.Denominator) != b)
        {
            return false;
        }

        value = Rational.Pow(root, (int)exponent.Numerator);
        return true;
    }

    internal static Expression Neg(Expression a)
    {
        if (IsConst(a, out var v))
        {
            return C(-v);
        }

        if (a is NegateExpression n)
        {
            return n.Operand;
        }

        if (a is SubtractExpression s && s.GetType() == typeof(SubtractExpression))
        {
            return Sub(s.Right, s.Left);
        }

        if (a is MultiplyExpression { Left: ConstantExpression c } m)
        {
            return Mul(C(-c.Value), m.Right);
        }

        return new NegateExpression(a);
    }

    internal static Expression Func(string name, Expression arg)
    {
        if (IsConst(arg, out var v))
        {
            switch (name.ToLowerInvariant())
            {
                case "sin" or "tan" or "sinh" or "tanh" or "arcsin" or "asin" or "arctan" or "atan" or "arsinh" or "asinh" or "artanh" or "atanh" or "erf" when v.IsZero:
                    return Zero;
                case "cos" or "cosh" or "exp" when v.IsZero:
                    return One;
                case "ln" or "log" when v.IsOne:
                    return Zero;
                case "arccos" or "acos" when v.IsOne:
                    return Zero;
                case "abs":
                    return C(Rational.Abs(v));
                case "sgn" or "sign":
                    return C(v.Numerator.Sign);
                case "sqrt" when !v.IsNegative && TryExactRoot(v, new Rational(1, 2), out var r):
                    return C(r);
            }
        }
        // ln(exp(u)) = u, exp(ln u) is only valid for u > 0 and is left alone
        if (name is "ln" or "log" && arg is FunctionExpression { FunctionName: KnownFunctions.Exp } inner && inner.GetType() == typeof(FunctionExpression))
        {
            return inner.Argument;
        }

        return new FunctionExpression(name, arg);
    }
}
