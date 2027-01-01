#nullable enable

using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Core.Expressions;

/// <summary>An extended rational: finite, $-\infty$ or $+\infty$.</summary>
internal readonly record struct Ext(int Inf, Rational V)
{
    public static readonly Ext NegInf = new(-1, Rational.Zero);
    public static readonly Ext PosInf = new(1, Rational.Zero);
    public static Ext Of(Rational v) => new(0, v);
    public bool IsFinite => Inf == 0;
    public int Sign => Inf != 0 ? Inf : V.Numerator.Sign;

    public static int Compare(Ext a, Ext b)
        => a.Inf != 0 || b.Inf != 0 ? a.Inf.CompareTo(b.Inf) : a.V.CompareTo(b.V);

    public static Ext Neg(Ext a) => a.Inf != 0 ? new(-a.Inf, Rational.Zero) : Of(-a.V);

    public static Ext Mul(Ext a, Ext b)
    {
        if ((a.IsFinite && a.V.IsZero) || (b.IsFinite && b.V.IsZero))
        {
            return Of(Rational.Zero);
        }

        if (a.IsFinite && b.IsFinite)
        {
            return Of(a.V * b.V);
        }

        return new(a.Sign * b.Sign, Rational.Zero);
    }
}

/// <summary>A real interval with extended endpoints; infinite endpoints are never closed.</summary>
internal readonly record struct Iv(Ext Lo, bool LoC, Ext Hi, bool HiC)
{
    public static Iv Point(Rational v) => new(Ext.Of(v), true, Ext.Of(v), true);
    public static Iv All => new(Ext.NegInf, false, Ext.PosInf, false);

    public bool Contains(Rational x)
    {
        int l = Ext.Compare(Ext.Of(x), Lo), h = Ext.Compare(Ext.Of(x), Hi);
        return (l > 0 || (l == 0 && LoC)) && (h < 0 || (h == 0 && HiC));
    }

    public bool ContainsZero => Contains(Rational.Zero);

    public static Iv Add(Iv a, Iv b) => new(
        a.Lo.Inf != 0 || b.Lo.Inf != 0 ? Ext.NegInf : Ext.Of(a.Lo.V + b.Lo.V), a.LoC && b.LoC,
        a.Hi.Inf != 0 || b.Hi.Inf != 0 ? Ext.PosInf : Ext.Of(a.Hi.V + b.Hi.V), a.HiC && b.HiC);

    public static Iv Neg(Iv a) => new(Ext.Neg(a.Hi), a.HiC, Ext.Neg(a.Lo), a.LoC);

    public static Iv Mul(Iv a, Iv b)
    {
        var c = new (Ext V, bool C)[4];
        var (al, ah, bl, bh) = (a.Lo, a.Hi, b.Lo, b.Hi);
        c[0] = Cand(al, a.LoC, bl, b.LoC);
        c[1] = Cand(al, a.LoC, bh, b.HiC);
        c[2] = Cand(ah, a.HiC, bl, b.LoC);
        c[3] = Cand(ah, a.HiC, bh, b.HiC);
        var lo = c[0]; var hi = c[0];
        for (int i = 1; i < 4; i++)
        {
            int cl = Ext.Compare(c[i].V, lo.V);
            if (cl < 0)
            {
                lo = c[i];
            }
            else if (cl == 0)
            {
                lo.C |= c[i].C;
            }

            int ch = Ext.Compare(c[i].V, hi.V);
            if (ch > 0)
            {
                hi = c[i];
            }
            else if (ch == 0)
            {
                hi.C |= c[i].C;
            }
        }
        return new(lo.V, lo.C && lo.V.IsFinite, hi.V, hi.C && hi.V.IsFinite);

        static (Ext, bool) Cand(Ext x, bool xc, Ext y, bool yc)
        {
            var p = Ext.Mul(x, y);
            if (!p.IsFinite)
            {
                return (p, false);
            }

            // An attained zero makes the product zero, whatever the other factor does at its end.
            if (p.V.IsZero)
            {
                return (p, (x.IsFinite && x.V.IsZero && xc) || (y.IsFinite && y.V.IsZero && yc));
            }

            return (p, xc && yc);
        }
    }

    /// <summary>The reciprocal, or <c>null</c> if the interval contains zero.</summary>
    public static Iv? Reciprocal(Iv a)
    {
        if (a.ContainsZero)
        {
            return null;
        }

        bool positive = a.Lo.Sign > 0 || (a.Lo.IsFinite && a.Lo.V.IsZero && !a.LoC);
        if (!positive)
        {
            var n = Reciprocal(Neg(a));
            return n is { } r ? Neg(r) : null;
        }
        // 0 <= Lo (open at 0 when 0), Hi > 0
        var lo = a.Hi.Inf != 0 ? Ext.Of(Rational.Zero) : Ext.Of(Rational.One / a.Hi.V);
        bool loC = a.Hi.Inf == 0 && a.HiC;
        var hi = a.Lo.IsFinite && a.Lo.V.IsZero ? Ext.PosInf : Ext.Of(Rational.One / a.Lo.V);
        bool hiC = !(a.Lo.IsFinite && a.Lo.V.IsZero) && a.LoC;
        return new(lo, loC, hi, hiC);
    }

    public static Iv Pow(Iv a, int n)
    {
        if (n == 0)
        {
            return Point(Rational.One);
        }

        Iv? r = n > 0 ? PowPositive(a, n) : null;
        if (r is { } v)
        {
            return v;
        }

        var p = PowPositive(a, -n)!.Value;
        return Reciprocal(p) ?? All;
    }

    private static Iv? PowPositive(Iv a, int n)
    {
        if (n < 0)
        {
            return null;
        }

        Ext P(Ext e) => e.Inf != 0 ? new(n % 2 == 0 ? 1 : e.Inf, Rational.Zero) : Ext.Of(Rational.Pow(e.V, n));
        if (n % 2 == 1)
        {
            return new(P(a.Lo), a.LoC, P(a.Hi), a.HiC);
        }

        if (Ext.Compare(a.Lo, Ext.Of(Rational.Zero)) >= 0)
        {
            return new(P(a.Lo), a.LoC, P(a.Hi), a.HiC);
        }

        if (Ext.Compare(a.Hi, Ext.Of(Rational.Zero)) <= 0)
        {
            return new(P(a.Hi), a.HiC, P(a.Lo), a.LoC);
        }

        var pl = P(a.Lo); var ph = P(a.Hi);
        int c = Ext.Compare(pl, ph);
        return new(Ext.Of(Rational.Zero), true, c > 0 ? pl : ph, c > 0 ? a.LoC : c < 0 ? a.HiC : a.LoC || a.HiC);
    }

    public static Iv Abs(Iv a)
    {
        if (Ext.Compare(a.Lo, Ext.Of(Rational.Zero)) >= 0)
        {
            return a;
        }

        if (Ext.Compare(a.Hi, Ext.Of(Rational.Zero)) <= 0)
        {
            return Neg(a);
        }

        var nl = Ext.Neg(a.Lo);
        int c = Ext.Compare(nl, a.Hi);
        return new(Ext.Of(Rational.Zero), true, c > 0 ? nl : a.Hi, c > 0 ? a.LoC : c < 0 ? a.HiC : a.LoC || a.HiC);
    }
}

/// <summary>
/// Proven ranges of expressions from the known ranges of their symbols: interval arithmetic with exact rational
/// endpoints. The result is a <b>superset</b> of the values (it ignores dependencies between occurrences of a symbol:
/// $x - x$ gets the range of two independent copies). <c>null</c> means "not known to be real".
/// </summary>
internal static class RangeAnalysis
{
    private const int MaxIntervals = 8;

    public static List<Iv>? Of(Expression e) => Eval(e, 0);

    public static IntervalSet? ToSet(List<Iv>? list)
    {
        if (list is null)
        {
            return null;
        }

        return IntervalSet.Of(list.Select(i => new RealInterval(
            i.Lo.IsFinite ? Expression.Constant(i.Lo.V) : null, i.LoC,
            i.Hi.IsFinite ? Expression.Constant(i.Hi.V) : null, i.HiC)));
    }

    public static List<Iv> FromSet(IntervalSet s)
        => [.. s.Intervals.Select(i => new Iv(
            i.Lower is null ? Ext.NegInf : Ext.Of(Value(i.Lower)), i.LowerClosed,
            i.Upper is null ? Ext.PosInf : Ext.Of(Value(i.Upper)), i.UpperClosed))];

    private static Rational Value(Expression e) => e is ConstantExpression c ? c.Value : RealOrder.Value(e);

    private static List<Iv> Hull(List<Iv> l)
    {
        if (l.Count <= MaxIntervals)
        {
            return l;
        }

        var lo = l[0]; var hi = l[0];
        foreach (var i in l)
        {
            if (Ext.Compare(i.Lo, lo.Lo) < 0)
            {
                lo = i;
            }

            if (Ext.Compare(i.Hi, hi.Hi) > 0)
            {
                hi = i;
            }
        }
        return [new(lo.Lo, lo.LoC, hi.Hi, hi.HiC)];
    }

    private static List<Iv>? Combine(List<Iv>? a, List<Iv>? b, Func<Iv, Iv, Iv?> op)
    {
        if (a is null || b is null)
        {
            return null;
        }

        var r = new List<Iv>();
        foreach (var x in a)
        {
            foreach (var y in b)
            {
                if (op(x, y) is not { } v)
                {
                    return [Iv.All];
                }

                r.Add(v);
            }
        }

        return Hull(r);
    }

    private static List<Iv>? Map(List<Iv>? a, Func<Iv, Iv> f) => a?.Select(f).ToList();

    // endpoints that contain π are approximated by the same value, so a declared (0, π) compares exactly
    private static readonly Rational Pi = RealOrder.Value(Expression.Pi), HalfPi = RealOrder.Value(Expression.Pi / 2);

    // an increasing function with f(0) = 0 and |f| < bound
    private static List<Iv> SameSign(List<Iv> arg, Ext bound)
    {
        var zero = Ext.Of(Rational.Zero);
        var below = new Iv(Ext.Neg(bound), false, zero, false);
        var result = new List<Iv>();
        bool negative = arg.Any(i => Ext.Compare(i.Lo, zero) < 0), positive = arg.Any(i => Ext.Compare(i.Hi, zero) > 0), hit = arg.Any(i => i.ContainsZero);
        if (hit)
        {
            return [new(negative ? below.Lo : zero, !negative, positive ? bound : zero, !positive)];
        }

        if (negative)
        {
            result.Add(below);
        }

        if (positive)
        {
            result.Add(new(zero, false, bound, false));
        }

        return result;
    }

    private static List<Iv>? Eval(Expression e, int depth)
    {
        if (depth > 64)
        {
            return null;
        }

        switch (e)
        {
            case ConstantExpression c: return [Iv.Point(c.Value)];
            case VariableExpression v:
                {
                    var d = Assumptions.DomainOf(v.Symbol);
                    if (!d.IsReal)
                    {
                        return null;
                    }

                    return FromSet(d.Range);
                }
            case AddExpression a: return Combine(Eval(a.Left, depth + 1), Eval(a.Right, depth + 1), (x, y) => Iv.Add(x, y));
            case SubtractExpression s: return Combine(Eval(s.Left, depth + 1), Map(Eval(s.Right, depth + 1), Iv.Neg), (x, y) => Iv.Add(x, y));
            case NegateExpression n: return Map(Eval(n.Operand, depth + 1), Iv.Neg);
            case MultiplyExpression m:
                if (m.Left.Equals(m.Right))
                {
                    return Map(Eval(m.Left, depth + 1), x => Iv.Pow(x, 2));
                }

                return Combine(Eval(m.Left, depth + 1), Eval(m.Right, depth + 1), (x, y) => Iv.Mul(x, y));
            case DivideExpression d:
                {
                    var den = Eval(d.Right, depth + 1);
                    var num = Eval(d.Left, depth + 1);
                    if (den is null || num is null)
                    {
                        return null;
                    }

                    var recips = new List<Iv>();
                    foreach (var iv in den)
                    {
                        if (Iv.Reciprocal(iv) is not { } r)
                        {
                            return [Iv.All];
                        }

                        recips.Add(r);
                    }
                    return Combine(num, recips, (x, y) => Iv.Mul(x, y));
                }
            case PowerExpression { Exponent: ConstantExpression { Value: var k } } p when k.IsInteger && BigInteger.Abs(k.Numerator) <= 64:
                return Map(Eval(p.Base, depth + 1), x => Iv.Pow(x, (int)k.Numerator));
            // a power of a non-negative base with a real exponent
            case PowerExpression p when Eval(p.Base, depth + 1) is { } b && Eval(p.Exponent, depth + 1) is { } exponent:
                {
                    bool positive = b.All(i => ConditionAnalysis.Holds(i, RelationKind.Greater));
                    if (!positive && !(b.All(i => ConditionAnalysis.Holds(i, RelationKind.GreaterOrEqual)) && exponent.All(i => ConditionAnalysis.Holds(i, RelationKind.Greater))))
                    {
                        return null;
                    }

                    return [new(Ext.Of(Rational.Zero), !positive, Ext.PosInf, false)];
                }
            case FunctionExpression { FunctionName: "pi" }: return [new(Ext.Of(3), false, Ext.Of(4), false)];
            case FunctionExpression f:
                {
                    var arg = Eval(f.Argument, depth + 1);
                    if (arg is null)
                    {
                        return null;
                    }

                    switch (f.FunctionName.ToLowerInvariant())
                    {
                        case "abs": return Map(arg, Iv.Abs);
                        case "exp": return [new(Ext.Of(Rational.Zero), false, Ext.PosInf, false)];
                        case "sin" when arg.All(i => Ext.Compare(i.Lo, Ext.Of(Rational.Zero)) >= 0 && i.Hi.IsFinite && i.Hi.V <= Pi):
                            {
                                bool inner = arg.All(i => !i.Contains(Rational.Zero) && !i.Contains(Pi));
                                return [new(Ext.Of(Rational.Zero), !inner, Ext.Of(Rational.One), true)];
                            }
                        case "cos" when arg.All(i => i.Lo.IsFinite && i.Hi.IsFinite && i.Lo.V >= -HalfPi && i.Hi.V <= HalfPi):
                            {
                                bool inner = arg.All(i => !i.Contains(-HalfPi) && !i.Contains(HalfPi));
                                return [new(Ext.Of(Rational.Zero), !inner, Ext.Of(Rational.One), true)];
                            }
                        case "sin" or "cos": return [new(Ext.Of(-Rational.One), true, Ext.Of(Rational.One), true)];
                        case "cosh": return [new(Ext.Of(Rational.One), true, Ext.PosInf, false)];
                        case "sinh": return SameSign(arg, Ext.PosInf);
                        case "tanh": return SameSign(arg, Ext.Of(Rational.One));
                        case "lambertw": return [new(Ext.Of(-Rational.One), true, Ext.PosInf, false)];
                        case "lambertwm": return [new(Ext.NegInf, false, Ext.Of(-Rational.One), true)];
                        case "arctan" or "atan": return SameSign(arg, Ext.Of(2));
                        case "ln" or "log" or "log10" or "log2" when arg.All(i => ConditionAnalysis.Holds(i, RelationKind.Greater)):
                            return SameSign(Map(arg, i => Iv.Add(i, Iv.Point(-Rational.One)))!, Ext.PosInf);
                        case "sqrt":
                            {
                                var r = new List<Iv>();
                                foreach (var x in arg)
                                {
                                    var nonNeg = Ext.Compare(x.Lo, Ext.Of(Rational.Zero)) >= 0;
                                    if (!nonNeg)
                                    {
                                        return null;   // a negative argument leaves the reals
                                    }

                                    bool zeroClosed = x.Lo.IsFinite && x.Lo.V.IsZero && x.LoC;
                                    var hi = x.Hi.Inf != 0 ? Ext.PosInf : Ext.Of((x.Hi.V > Rational.One ? x.Hi.V : Rational.One));
                                    r.Add(new(Ext.Of(Rational.Zero), zeroClosed, hi, hi.IsFinite));
                                }
                                return r;
                            }
                        default: return null;
                    }
                }
            default: return null;
        }
    }
}
