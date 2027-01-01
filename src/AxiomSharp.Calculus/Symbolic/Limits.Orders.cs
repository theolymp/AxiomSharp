using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

public static partial class Limits
{
    // Limits with letters by comparing orders of growth: at infinity every summand behaves like K G^x x^C (G > 0), at a finite
    // point like K t^C with t = x - p. The letters in K, G and C are compared symbolically; what cannot be decided is reported
    // as the expression whose sign the caller has to know.
    private static class Orders
    {
        // G = Base e^Rate
        private sealed record Term(Expression K, Expression Base, Expression Rate, Expression C, bool Leading);

        private const int MaxTerms = 64;

        private static readonly Expression Zero = Expression.Constant(Rational.Zero);
        private static readonly Expression One = Expression.Constant(Rational.One);

        /// <summary>Letters inside a base or exponent of a power of x, where only the comparison of orders finds the cases.</summary>
        public static bool LettersInOrders(Expression e, string x)
        {
            static bool Letters(Expression e, string x) => e.GetVariables().Any(v => v != x);
            return e switch
            {
                PowerExpression p when p.DependsOn(x) && (Letters(p.Exponent, x) || (p.Exponent.DependsOn(x) && Letters(p.Base, x))) => true,
                FunctionExpression { FunctionName: KnownFunctions.Exp } f when f.Argument.DependsOn(x) && Letters(f.Argument, x) => true,
                _ => e.GetChildren().Any(c => LettersInOrders(c, x)),
            };
        }

        /// <summary>The limit at $+\infty$ (no point) or from one side of a point; null if the function has another form.</summary>
        /// <exception cref="UndecidedSignException">A sign of an expression of the letters is needed.</exception>
        public static LimitValue? Limit(Expression f, string x, Rational? point, int side)
        {
            Expression num = f, den = One;
            if (SplitQuotient(f, out var n, out var d))
            {
                (num, den) = (n, d);
            }

            bool atInfinity = point is null;
            if (Parse(num, x, point) is not { } above || Parse(den, x, point) is not { } below
                || Dominant(below, atInfinity) is not { } q || q.K.IsZero)
            {
                return null;
            }

            if (Dominant(above, atInfinity) is not { } p)
            {
                return null;
            }

            // the divisor must not vanish
            if (!q.K.IsZero && !IsNonZero(q.K))
            {
                throw new UndecidedSignException(q.K);
            }

            int order;
            if (atInfinity)
            {
                int growth = CompareGrowth(p, q);
                order = growth != 0 ? growth : Sign((p.C - q.C).Tidy());
            }
            else
            {
                order = -Sign((p.C - q.C).Tidy());
            }

            Steps.Add(atInfinity ? "Compare the orders of growth of the leading terms" : "Compare the lowest orders of numerator and denominator", null, "order of growth");
            if (p.K.IsZero || order < 0)
            {
                return Value(Zero);
            }

            var ratio = (p.K / q.K).Tidy();
            if (order == 0)
            {
                return Value(ratio);
            }

            int sign = Sign(ratio);
            if (sign == 0)
            {
                return Value(Zero);
            }

            if (!atInfinity && side < 0)
            {
                // t^(C) on the left needs an integer exponent
                if ((p.C - q.C).Tidy() is not ConstantExpression { Value: { IsInteger: true } e })
                {
                    return null;
                }

                sign = e.Numerator.IsEven ? sign : -sign;
            }

            return new LimitValue(null, sign, true, (LimitMethod.OrderComparison, "comparison of orders"), true);
        }

        private static LimitValue Value(Expression e)
        {
            var t = e.Tidy();
            return new LimitValue((t as ConstantExpression)?.Value, 0, true, (LimitMethod.OrderComparison, "comparison of orders"), true) { Symbolic = t };
        }

        private static bool IsNonZero(Expression e)
            => e.GetVariables().IsEmpty ? Sign(e) != 0 : Assumptions.IsNonZero(e) || Assumptions.IsPositive(e) || Assumptions.IsNegative(e);

        private static int Sign(Expression e)
        {
            var s = e.Simplify();
            if (s.IsZero)
            {
                return 0;
            }

            if (s.GetVariables().IsEmpty)
            {
                return LimitAlgebra.Approximate(s) is { } v && Rational.Abs(v) >= LimitAlgebra.ZeroTolerance
                    ? v.Numerator.Sign
                    : throw new NotSupportedException($"The sign of the constant {s} is not decided.");
            }

            return Known(s) ?? throw new UndecidedSignException(s);
        }

        // the sign from the domains, or from an assumed inequality between two letters such as a - b > 0
        private static int? Known(Expression s)
        {
            if (Assumptions.IsPositive(s))
            {
                return 1;
            }

            if (Assumptions.IsNegative(s))
            {
                return -1;
            }

            foreach (var guard in Assumptions.Current)
            {
                if (guard.Condition is Condition.Relation { Kind: RelationKind.Greater or RelationKind.Less } r)
                {
                    var assumed = r.Left - r.Right;
                    int direction = r.Kind == RelationKind.Greater ? 1 : -1;
                    if ((assumed - s).Simplify().IsZero)
                    {
                        return direction;
                    }

                    if ((assumed + s).Simplify().IsZero)
                    {
                        return -direction;
                    }
                }
            }

            return null;
        }

        // the sign of ln(G_p / G_q)
        private static int CompareGrowth(Term p, Term q)
        {
            var rate = (p.Rate - q.Rate).Tidy();
            bool sameBase = (p.Base - q.Base).Simplify().IsZero;
            if (sameBase)
            {
                return rate.Simplify().IsZero ? 0 : Sign(rate);
            }

            // numbers as bases: the sign of the whole logarithm, linear in the letters of the rate
            if (p.Base.GetVariables().IsEmpty && q.Base.GetVariables().IsEmpty && !rate.Simplify().IsZero)
            {
                return Sign((rate + Expression.Function("ln", (p.Base / q.Base).Tidy())).Tidy());
            }

            if (rate.Simplify().IsZero)
            {
                if ((q.Base - One).Simplify().IsZero)
                {
                    return LogSign(p.Base);
                }

                if ((p.Base - One).Simplify().IsZero)
                {
                    return -LogSign(q.Base);
                }

                // x -> -infinity turns a^x and b^x into (1/a)^x and (1/b)^x: compare a and b themselves
                return Reciprocal(p.Base) is { } u && Reciprocal(q.Base) is { } v ? Sign((v - u).Tidy()) : Sign((p.Base - q.Base).Tidy());
            }

            return Sign(((p.Base * Expression.Exp(rate)).Tidy() - q.Base).Tidy());
        }

        private static Expression? Reciprocal(Expression e) => e switch
        {
            PowerExpression { Exponent: ConstantExpression { Value: var k } } p when k == Rational.NegativeOne => p.Base,
            DivideExpression { Left: ConstantExpression { Value: var one } } d when one == Rational.One => d.Right,
            _ => null,
        };

        private static int LogSign(Expression h)
        {
            if (Reciprocal(h) is { } inner)
            {
                return -LogSign(inner);
            }

            if (h.GetVariables().IsEmpty)
            {
                return Sign((h - One).Tidy());
            }

            if (Known((h - One).Simplify()) is { } sign)
            {
                return sign;
            }

            throw new UndecidedSignException(Expression.Function(KnownFunctions.Ln, h));
        }

        private static bool SameOrder(Term a, Term b)
            => (a.Base - b.Base).Simplify().IsZero && (a.Rate - b.Rate).Simplify().IsZero && (a.C - b.C).Simplify().IsZero;

        // the term of the highest order (at infinity) or of the lowest (at a point), like orders added; K = 0 if all cancel
        private static Term? Dominant(List<Term> terms, bool atInfinity)
        {
            var groups = new List<Term>();
            foreach (var t in terms)
            {
                int i = groups.FindIndex(g => SameOrder(g, t));
                if (i < 0)
                {
                    groups.Add(t);
                }
                else
                {
                    groups[i] = groups[i] with { K = (groups[i].K + t.K).Tidy(), Leading = groups[i].Leading || t.Leading };
                }
            }

            var left = groups.Where(g => !g.K.Simplify().IsZero).ToList();
            // a cancelled leading term would leave the next order, which is only known if no summand was cut off
            if (left.Count < groups.Count && terms.Any(t => t.Leading))
            {
                return null;
            }

            if (left.Count == 0)
            {
                return new Term(Zero, One, Zero, Zero, false);
            }

            var best = left[0];
            foreach (var t in left.Skip(1))
            {
                int higher = atInfinity && CompareGrowth(t, best) is var g && g != 0 ? g : Sign((t.C - best.C).Tidy());
                if (atInfinity ? higher > 0 : higher < 0)
                {
                    best = t;
                }
            }

            return best;
        }

        private static List<Term>? Parse(Expression e, string x, Rational? point)
        {
            if (!e.DependsOn(x))
            {
                // sqrt(-2), ln 0: not a real number
                if (e.GetVariables().IsEmpty && LimitAlgebra.Approximate(e) is null)
                {
                    return null;
                }

                return [new Term(e, One, Zero, Zero, false)];
            }

            switch (e)
            {
                case VariableExpression:
                    var t = new Term(One, One, Zero, One, false);
                    return point is { IsZero: false } p ? [new Term(Expression.Constant(p), One, Zero, Zero, false), t] : [t];
                case NegateExpression n:
                    return Parse(n.Operand, x, point) is { } o ? Negated(o) : null;
                case AddExpression a when a.GetType() == typeof(AddExpression):
                    return Parse(a.Left, x, point) is { } al && Parse(a.Right, x, point) is { } ar ? [.. al, .. ar] : null;
                case SubtractExpression s when s.GetType() == typeof(SubtractExpression):
                    return Parse(s.Left, x, point) is { } sl && Parse(s.Right, x, point) is { } sr ? [.. sl, .. Negated(sr)] : null;
                case MultiplyExpression m when m.GetType() == typeof(MultiplyExpression):
                    return Parse(m.Left, x, point) is { } ml && Parse(m.Right, x, point) is { } mr ? Product(ml, mr) : null;
                case DivideExpression d when d.GetType() == typeof(DivideExpression):
                    return Parse(d.Left, x, point) is { } dl && Parse(d.Right, x, point) is [var den] && IsNonZero(den.K)
                        ? Product(dl, [new Term((One / den.K).Tidy(), (One / den.Base).Tidy(), (-den.Rate).Tidy(), (-den.C).Tidy(), den.Leading)])
                        : null;
                case PowerExpression pow when pow.GetType() == typeof(PowerExpression):
                    return Power(pow.Base, pow.Exponent, x, point);
                case FunctionExpression g when g.GetType() == typeof(FunctionExpression):
                    return Function(g.FunctionName, g.Argument, x, point);
                default:
                    return null;
            }
        }

        private static List<Term>? Power(Expression b, Expression exponent, string x, Rational? point)
        {
            if (exponent.DependsOn(x))
            {
                // b^(kx + m)
                if (point is not null || b.DependsOn(x) || !Linear(exponent, x, out var k, out var m)
                    || (!b.GetVariables().IsEmpty ? !Assumptions.IsPositive(b) : LimitAlgebra.Approximate(b) is not { IsPositive: true }))
                {
                    return null;
                }

                if (b.Equals(Expression.E))
                {
                    return [new Term(Expression.Exp(m).Tidy(), One, k, Zero, false)];
                }

                return k is ConstantExpression ? [new Term(Expression.Pow(b, m).Tidy(), Expression.Pow(b, k).Tidy(), Zero, Zero, false)] : null;
            }

            if (Parse(b, x, point) is not { } terms)
            {
                return null;
            }

            if (exponent is ConstantExpression { Value: var r } && r.IsInteger && r.IsPositive && r.Numerator <= 8)
            {
                var power = terms;
                for (int i = 1; i < (int)r.Numerator; i++)
                {
                    if (Product(power, terms) is not { } next)
                    {
                        return null;
                    }

                    power = next;
                }

                return power;
            }

            // (K x^C)^r for x -> +∞ and K > 0
            return point is null && terms is [var u] && u.Base.Equals(One) && u.Rate.IsZero && !u.Leading
                   && u.K is ConstantExpression { Value.IsPositive: true }
                ? [new Term(u.K.Equals(One) ? One : Expression.Pow(u.K, exponent).Tidy(), One, Zero, (u.C * exponent).Tidy(), false)]
                : null;
        }

        private static List<Term>? Function(string name, Expression argument, string x, Rational? point)
        {
            if (name == KnownFunctions.Exp && point is null)
            {
                return Linear(argument, x, out var k, out var m) ? [new Term(Expression.Exp(m).Tidy(), One, k, Zero, false)] : null;
            }

            // sin u ~ tan u ~ ... ~ u and cos u ~ e^u ~ 1 for u -> 0
            bool odd = name is KnownFunctions.Sin or KnownFunctions.Tan or KnownFunctions.Sinh or KnownFunctions.Tanh
                or KnownFunctions.Asin or KnownFunctions.Atan;
            if (point is null || (!odd && name is not (KnownFunctions.Cos or KnownFunctions.Cosh or KnownFunctions.Exp))
                || Parse(argument, x, point) is not { } terms || Dominant(terms, false) is not { } u
                || u.C is not ConstantExpression { Value.IsPositive: true })
            {
                return null;
            }

            return [odd ? u with { Leading = true } : new Term(One, One, Zero, Zero, true)];
        }

        private static bool Linear(Expression e, string x, out Expression slope, out Expression shift)
        {
            slope = Antiderivatives.Quiet(() => e.Differentiate(x)).Tidy();
            shift = e.Substitute(x, Zero).Tidy();
            return !slope.DependsOn(x);
        }

        private static List<Term> Negated(List<Term> terms) => [.. terms.Select(t => t with { K = (-t.K).Tidy() })];

        private static List<Term>? Product(List<Term> left, List<Term> right)
            => left.Count * right.Count > MaxTerms ? null
                : [.. left.SelectMany(a => right.Select(b => new Term((a.K * b.K).Tidy(), (a.Base * b.Base).Tidy(),
                    (a.Rate + b.Rate).Tidy(), (a.C + b.C).Tidy(), a.Leading || b.Leading)))];
    }
}
