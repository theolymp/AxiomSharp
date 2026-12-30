using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class ImproperIntegrals
{
    private const int MaxTrigTerms = 32;
    private const int MaxTrigPower = 16;

    // factor(x) sin(phase(x)) or cos; a zero phase with IsSin = false is the part without oscillation
    private readonly record struct TrigTerm(Polynomial<Rational> Phase, bool IsSin, Expression Factor)
    {
        public bool Oscillates => Phase.Degree > 0;

        public Expression ToExpression(string x)
        {
            if (!Oscillates)
            {
                return Factor;
            }

            var argument = Phase.ToExpression(Expression.Variable(x));
            return Factor * (IsSin ? Expression.Sin(argument) : Expression.Cos(argument));
        }
    }

    // a sum of TrigTerm with one entry for each pair of phase and function
    private sealed class TrigSum
    {
        public List<TrigTerm> Terms { get; } = [];

        // factor·sin(phase) or factor·cos(phase): a constant phase goes to the part without oscillation, a falling one is mirrored
        public bool Add(Polynomial<Rational> phase, bool isSin, Expression factor)
        {
            if (phase.Degree <= 0)
            {
                var c = phase.Degree < 0 ? Rational.Zero : phase[0];
                if (!c.IsZero)
                {
                    factor *= isSin ? Expression.Sin(Expression.Constant(c)) : Expression.Cos(Expression.Constant(c));
                }
                else if (isSin)
                {
                    return true;
                }

                (phase, isSin) = (Polynomial.Of(), false);
            }
            else if (phase.LeadingCoefficient.IsNegative)
            {
                // sin(-u) = -sin u, cos(-u) = cos u
                phase = -phase;
                factor = isSin ? -factor : factor;
            }

            int i = Terms.FindIndex(t => t.IsSin == isSin && t.Phase.Equals(phase));
            var total = (i < 0 ? factor : Terms[i].Factor + factor).Tidy();
            if (total is ConstantExpression { Value.IsZero: true })
            {
                if (i >= 0)
                {
                    Terms.RemoveAt(i);
                }
            }
            else if (i < 0)
            {
                Terms.Add(new(phase, isSin, total));
            }
            else
            {
                Terms[i] = new(phase, isSin, total);
            }

            return Terms.Count <= MaxTrigTerms;
        }
    }

    private static bool HasOscillation(Expression e, string x) => e switch
    {
        FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos or KnownFunctions.Tan or KnownFunctions.Sec or KnownFunctions.Csc or KnownFunctions.Cot } f when f.Argument.DependsOn(x) => true,
        FunctionExpression f => HasOscillation(f.Argument, x),
        BinaryExpression b => HasOscillation(b.Left, x) || HasOscillation(b.Right, x),
        NegateExpression n => HasOscillation(n.Operand, x),
        _ => false,
    };

    // e as a sum of single oscillations, by the product-to-sum formulas; null if it has another form or too many terms
    private static TrigSum? Linearise(Expression e, string x)
    {
        if (!HasOscillation(e, x))
        {
            var sum = new TrigSum();
            sum.Add(Polynomial.Of(), false, e);
            return sum;
        }

        switch (e)
        {
            case FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos } f when f.GetType() == typeof(FunctionExpression):
                {
                    if (!Polynomial.TryFrom(f.Argument, x, out var phase) || phase.Degree < 1 || phase.Degree > 8)
                    {
                        return null;
                    }

                    var atom = new TrigSum();
                    atom.Add(phase, f.FunctionName == KnownFunctions.Sin, Expression.Constant(Rational.One));
                    return atom;
                }
            case AddExpression a when a.GetType() == typeof(AddExpression) && Linearise(a.Left, x) is { } l && Linearise(a.Right, x) is { } r:
                return Sum(l, r, Rational.One);
            case SubtractExpression d when d.GetType() == typeof(SubtractExpression)
                && Linearise(d.Left, x) is { } l && Linearise(d.Right, x) is { } r:
                return Sum(l, r, Rational.NegativeOne);
            case NegateExpression n when Linearise(n.Operand, x) is { } a:
                return Product(a, Constant(Expression.Constant(Rational.NegativeOne)));
            case MultiplyExpression m when m.GetType() == typeof(MultiplyExpression)
                && Linearise(m.Left, x) is { } a && Linearise(m.Right, x) is { } b:
                return Product(a, b);
            case DivideExpression d when d.GetType() == typeof(DivideExpression) && !HasOscillation(d.Right, x)
                && Linearise(d.Left, x) is { } a:
                return Product(a, Constant((Expression.Constant(Rational.One) / d.Right).Tidy()));
            case PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } r } } p when p.GetType() == typeof(PowerExpression)
                && r > Rational.Zero && r <= MaxTrigPower && Linearise(p.Base, x) is { } b:
                {
                    var power = b;
                    for (int i = 1; i < (int)r.Numerator && power is not null; i++)
                    {
                        power = Product(power, b);
                    }

                    return power;
                }
            default:
                return null;
        }

        static TrigSum Constant(Expression c)
        {
            var sum = new TrigSum();
            sum.Add(Polynomial.Of(), false, c);
            return sum;
        }
    }

    // left + sign·right, with the terms of one phase combined
    private static TrigSum? Sum(TrigSum left, TrigSum right, Rational sign)
    {
        var result = new TrigSum();
        return left.Terms.All(t => result.Add(t.Phase, t.IsSin, t.Factor))
            && right.Terms.All(t => result.Add(t.Phase, t.IsSin, sign.IsNegative ? -t.Factor : t.Factor))
                ? result
                : null;
    }

    // sin p sin q = (cos(p-q) - cos(p+q))/2, cos p cos q = (cos(p-q) + cos(p+q))/2, sin p cos q = (sin(p+q) + sin(p-q))/2
    private static TrigSum? Product(TrigSum left, TrigSum right)
    {
        var result = new TrigSum();
        foreach (var a in left.Terms)
        {
            foreach (var b in right.Terms)
            {
                var factor = a.Factor * b.Factor;
                bool fits;
                if (!a.Oscillates || !b.Oscillates)
                {
                    var other = a.Oscillates ? a : b;
                    fits = result.Add(other.Phase, other.IsSin, factor);
                }
                else
                {
                    var half = factor / 2;
                    var sum = a.Phase + b.Phase;
                    var difference = a.Phase - b.Phase;
                    fits = (a.IsSin, b.IsSin) switch
                    {
                        (true, true) => result.Add(difference, false, half) && result.Add(sum, false, -half),
                        (false, false) => result.Add(difference, false, half) && result.Add(sum, false, half),
                        (true, false) => result.Add(sum, true, half) && result.Add(difference, true, half),
                        _ => result.Add(sum, true, half) && result.Add(difference, true, -half),
                    };
                }

                if (!fits)
                {
                    return null;
                }
            }
        }

        return result;
    }

    // the rewritten form of an integrand with several oscillating factors or terms; one factor alone is left to the direct methods
    private static List<TrigTerm>? Oscillations(Expression f, string x)
    {
        if (!HasOscillation(f, x) || TrySplitOscillation(f, x, out _, out _, out _))
        {
            return null;
        }

        return Antiderivatives.Quiet(() => Linearise(f, x)) is { } sum && sum.Terms.Any(t => t.Oscillates) ? sum.Terms : null;
    }

    // ∫ from the finite end a to critical·∞: the integrand as a whole up to a point c beyond the singular points of all terms,
    // and beyond c the terms one by one. That is valid because every term is shown to converge on [c, ∞) on its own.
    private static (Rational Value, Rational Scale) SplitSum(Expression f, string x, List<TrigTerm> terms, Rational a, int critical,
        int digits, NodeTable nodes)
    {
        var from = critical * a;
        var c = Rational.Max(from, Rational.Zero) + 1;
        const string s = "s⁣";
        foreach (var term in terms)
        {
            var factor = term.Factor.Substitute(x, critical * Expression.Variable(s)).Tidy();
            if (InnerSingularities(factor, Expression.Variable(s), from, null) is not { } singular)
            {
                throw new ArithmeticException("Quadrature: a term of the rewritten integrand has an irrational singular point.");
            }

            if (singular.Count > 0)
            {
                c = Rational.Max(c, singular[^1] + 1);
            }
        }

        var cut = critical * c;
        var (value, scale) = DoubleExponentialSum(Compiled(f, x), Rational.Min(a, cut), Rational.Max(a, cut), digits, nodes);
        foreach (var term in terms)
        {
            var expression = term.ToExpression(x).Tidy();
            var tail = term.Oscillates ? AsFourierTail(expression, x, cut, critical) : null;
            (Rational Value, Rational Scale) piece;
            if (tail is not null)
            {
                piece = OscillatorySum(tail, digits, nodes);
            }
            else if (Antiderivatives.Quiet(() => Compare(expression, x, null, critical)).Convergence == Convergence.Convergent)
            {
                piece = DoubleExponentialSum(Compiled(expression, x), critical > 0 ? cut : null, critical > 0 ? null : cut, digits, nodes);
            }
            else
            {
                throw new ArithmeticException("Quadrature: the integrand cannot be split into terms that converge on their own.");
            }

            value += piece.Value;
            scale += piece.Scale;
        }

        return (value, scale);
    }

    // SplitSum with the places repeated that cancellation between the terms has cost
    private static (Rational Value, Rational Scale) SplitSumToDigits(Expression f, string x, List<TrigTerm> terms, Rational a,
        int critical, int digits, NodeTable nodes)
    {
        var (value, scale) = SplitSum(f, x, terms, a, critical, digits + 2, nodes);
        int lost = value.IsZero || scale.IsZero ? 0 : Magnitude(scale) - Magnitude(value);
        return lost > 2
            ? SplitSum(f, x, terms, a, critical, digits + 2 + Math.Min(lost, digits + 10), nodes)
            : (value, scale);
    }

    // the decision and a value of ValueDigits digits (if it can be verified) for a piece [regular, critical·∞) of products and powers of sines and cosines
    private static ImproperIntegralResult? Rewritten(Expression f, string x, int critical, Rational regular)
    {
        if (Oscillations(f, x) is not { } terms)
        {
            return null;
        }

        var divergent = new List<string>();
        foreach (var term in terms)
        {
            var expression = term.ToExpression(x).Tidy();
            var decision = Antiderivatives.Quiet(() => Compare(expression, x, null, critical));
            if (decision.Convergence == Convergence.Undecided && term.Oscillates)
            {
                decision = Antiderivatives.Quiet(() => Dirichlet(expression, x, critical)) ?? decision;
            }

            if (decision.Convergence == Convergence.Undecided)
            {
                return null;
            }

            if (decision.Convergence == Convergence.Divergent)
            {
                divergent.Add(expression.ToLatex());
            }
        }

        var rewritten = $"f(x) = {string.Join(" + ", terms.Select(t => t.ToExpression(x).Tidy().ToLatex()))}";
        if (divergent.Count > 0)
        {
            // one divergent term plus convergent ones diverges; several divergent terms could cancel
            if (divergent.Count > 1)
            {
                return null;
            }

            Steps.AddFormula("Product-to-sum formulas: one term diverges, the others converge", rewritten, $"divergent term: ${divergent[0]}$");
            return new(Convergence.Divergent, null, null, "one term of the rewritten integrand diverges and all others converge");
        }

        var value = critical > 0 ? Estimate(f, x, regular, null) : Estimate(f, x, null, regular);
        Steps.AddFormula("Product-to-sum formulas: every term converges on its own",
            rewritten, "trigonometric identities");
        if (value is { } v)
        {
            Steps.AddValue("Numerical value of the piece (sum over the terms)", "I", v, approximate: true);
        }

        return new(Convergence.Convergent, null, value, "product-to-sum formulas; every term converges on its own");
    }
}
