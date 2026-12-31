using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

public static partial class Limits
{
    private const string UndecidedKey = "AxiomSharp.UndecidedSign";

    /// <summary>
    /// $\lim_{x\to a} f(x)$ with further letters, one value per case: where the sign of an expression $g$ of the letters decides,
    /// the cases $g \gt 0$, $g = 0$ and $g \lt 0$ are computed separately (for $\ln h$: $h \gt 1$, $h = 1$, $0 \lt h \lt 1$).
    /// The case $g = 0$ is inserted into $f$. Every case names its conditions, and no value is guessed numerically.
    /// </summary>
    /// <exception cref="NotSupportedException">A case is not decided by the algebra of limits, or $g = 0$ cannot be solved for a letter.</exception>
    public static ParameterCases<LimitValue> LimitCases(Expression f, string variable, Rational point, LimitDirection direction = LimitDirection.Both)
    {
        ArgumentNullException.ThrowIfNull(f);
        return Cases(f, variable, g => Limit(g, variable, point, direction));
    }

    /// <summary>Typed-variable form of <see cref="LimitCases(Expression, string, Rational, LimitDirection)"/>.</summary>
    public static ParameterCases<LimitValue> LimitCases(Expression f, VariableExpression variable, Rational point, LimitDirection direction = LimitDirection.Both)
    {
        ArgumentNullException.ThrowIfNull(variable);
        return LimitCases(f, variable.Name, point, direction);
    }

    /// <summary>$\lim_{x\to\pm\infty} f(x)$ with further letters, case by case as in <see cref="LimitCases(Expression, string, Rational, LimitDirection)"/>.</summary>
    public static ParameterCases<LimitValue> LimitAtInfinityCases(Expression f, string variable, int sign = 1)
    {
        ArgumentNullException.ThrowIfNull(f);
        return Cases(f, variable, g => LimitAtInfinity(g, variable, sign));
    }

    /// <summary>Typed-variable form of <see cref="LimitAtInfinityCases(Expression, string, int)"/>.</summary>
    public static ParameterCases<LimitValue> LimitAtInfinityCases(Expression f, VariableExpression variable, int sign = 1)
    {
        ArgumentNullException.ThrowIfNull(variable);
        return LimitAtInfinityCases(f, variable.Name, sign);
    }

    private const string AskForCases = " or ask for LimitCases";

    // divisors without x that may vanish, and bases of powers with x in the exponent that may be non-positive
    private static ImmutableArray<Requirement> Definedness(Expression f, string x)
    {
        var found = ImmutableArray.CreateBuilder<Requirement>();
        void Add(Condition condition, string reason)
        {
            if (!found.Any(r => r.Condition.Equals(condition)))
            {
                found.Add(new(condition, reason));
            }
        }

        void Divisor(Expression d)
        {
            switch (d)
            {
                case MultiplyExpression m: Divisor(m.Left); Divisor(m.Right); return;
                case DivideExpression q: Divisor(q.Left); return;
                case NegateExpression n: Divisor(n.Operand); return;
                case PowerExpression { Exponent: ConstantExpression } p: Divisor(p.Base); return;
                default:
                    if (!d.DependsOn(x) && !d.GetVariables().IsEmpty && !Assumptions.IsNonZero(d))
                    {
                        Add(d.NotEqualTo(0), "denominator");
                    }

                    return;
            }
        }

        // sin(b x), tan(b x), ... in a divisor are identically 0 for b = 0
        void Vanishing(Expression d)
        {
            switch (d)
            {
                case MultiplyExpression m: Vanishing(m.Left); Vanishing(m.Right); return;
                case NegateExpression n: Vanishing(n.Operand); return;
                case PowerExpression { Exponent: ConstantExpression { Value.IsPositive: true } } p: Vanishing(p.Base); return;
                case FunctionExpression
                {
                    FunctionName: KnownFunctions.Sin or KnownFunctions.Tan or KnownFunctions.Sinh or KnownFunctions.Tanh
                        or KnownFunctions.Asin or KnownFunctions.Atan
                } f when f.DependsOn(x):
                    var factor = Antiderivatives.Quiet(() => f.Argument.Differentiate(x)).Tidy();
                    if (!factor.DependsOn(x) && !factor.GetVariables().IsEmpty && f.Argument.Substitute(x, Expression.Constant(Rational.Zero)).Tidy().IsZero
                        && !Assumptions.IsNonZero(factor))
                    {
                        Add(factor.NotEqualTo(0), "the denominator is identically 0 otherwise");
                    }

                    return;
            }
        }

        void Walk(Expression e)
        {
            switch (e)
            {
                case DivideExpression d: Divisor(d.Right); Vanishing(d.Right); break;
                case PowerExpression { Exponent: ConstantExpression { Value.IsNegative: true } } p: Divisor(p.Base); break;
                case PowerExpression p when p.Exponent.DependsOn(x) && !p.Base.DependsOn(x) && !p.Base.GetVariables().IsEmpty && !Assumptions.IsPositive(p.Base):
                    Add(p.Base > Expression.Constant(Rational.Zero), "the power is real for a positive base only");
                    break;
            }

            foreach (var child in e.GetChildren())
            {
                Walk(child);
            }
        }

        Walk(f);
        return found.ToImmutable();
    }

    private static ParameterCases<LimitValue> Cases(Expression f, string x, Func<Expression, LimitValue> limit)
    {
        var cases = new List<ParameterCase<LimitValue>>();
        var defined = Definedness(f, x);
        try
        {
            Assume(0);
        }
        catch (NotSupportedException e) when (e.Message.Contains(AskForCases, StringComparison.Ordinal))
        {
            throw new NotSupportedException(e.Message.Replace(AskForCases, "", StringComparison.Ordinal), e);
        }

        return new(cases, static (v, insert) =>
        {
            if (v.Symbolic is not { } s)
            {
                return v;
            }

            var t = insert(s);
            return v with { Symbolic = t, Value = t is ConstantExpression c ? c.Value : v.Value };
        });

        // every case is computed under the conditions that make f a real function of the letters
        void Assume(int i)
        {
            if (i == defined.Length)
            {
                Split(f, defined);
                return;
            }

            using (Assumptions.That(defined[i].Condition, defined[i].Reason))
            {
                Assume(i + 1);
            }
        }

        void Split(Expression g, ImmutableArray<Requirement> requirements)
        {
            Expression sign;
            try
            {
                cases.Add(new(limit(g), requirements));
                return;
            }
            catch (NotSupportedException e) when (requirements.Length < defined.Length + 6 && e.Data[UndecidedKey] is Expression undecided)
            {
                sign = undecided;
            }

            // a constant factor does not change where the cases part
            while (true)
            {
                if (sign is NegateExpression n) { sign = n.Operand; }
                else if (sign is MultiplyExpression { Left: ConstantExpression, Right: var right }) { sign = right; }
                else if (sign is MultiplyExpression { Right: ConstantExpression, Left: var left }) { sign = left; }
                else if (sign is DivideExpression { Right: ConstantExpression, Left: var top }) { sign = top; }
                else { break; }
            }

            var zero = Expression.Constant(Rational.Zero);
            var one = Expression.Constant(Rational.One);
            var logarithm = sign is FunctionExpression { FunctionName: KnownFunctions.Ln } ln ? ln.Argument : null;
            var (above, below, equation) = logarithm is null
                ? (sign > zero, sign < zero, sign)
                : (logarithm > one, Condition.And(logarithm > zero, logarithm < one), (logarithm - one).Tidy());
            var reason = logarithm is null ? $"sign of {sign}" : $"size of {logarithm}";

            foreach (var condition in new[] { above, below })
            {
                using (Assumptions.That(condition, reason))
                {
                    Split(g, requirements.Add(new(condition, reason)));
                }
            }

            foreach (var (letter, value) in Zeros(equation))
            {
                var substituted = g.Substitute(letter, value);
                // the function does not exist for this value: no case
                if (HasZeroDivisor(substituted))
                {
                    continue;
                }

                var inserted = substituted.Tidy();
                Split(inserted, requirements.Add(new(Expression.Variable(letter).EqualTo(value), reason)));
            }
        }
    }

    private static bool HasZeroDivisor(Expression e)
        => (e is DivideExpression d && d.Right.Simplify().IsZero) || e.GetChildren().Any(HasZeroDivisor);

    // the solutions of g = 0 for one letter: g linear in it with a constant coefficient, or a polynomial in one letter with rational roots only
    private static List<(string Letter, Expression Value)> Zeros(Expression g)
    {
        var letters = g.GetVariables().Order(StringComparer.Ordinal).ToList();
        foreach (var letter in letters)
        {
            if (g.Differentiate(letter).Tidy() is ConstantExpression { Value: var c } && !c.IsZero)
            {
                var rest = g.Substitute(letter, Expression.Constant(Rational.Zero)).Tidy();
                return [(letter, (-rest / Expression.Constant(c)).Tidy())];
            }
        }

        if (letters.Count == 1 && Polynomial.TryFrom(g, letters[0], out var p) && p.Degree > 0)
        {
            var (roots, rest) = p.RationalRootsWithMultiplicity();
            // the remaining factor must have no real root
            if (rest.Degree <= 0 || rest.SquarefreePart().IsolateRoots().Count() == 0)
            {
                return [.. roots.Select(r => (letters[0], (Expression)Expression.Constant(r.Root)))];
            }
        }

        throw new NotSupportedException($"The limit depends on the sign of {g}, and {g} = 0 cannot be solved for a letter: insert values first.");
    }
}
