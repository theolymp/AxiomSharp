using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Poly = AxiomSharp.Core.Algebra.Polynomial<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Combinatorics;

public static partial class FiniteSums
{
    private const int MaxTrigDegree = 30;
    private const int MaxTrigTerms = 64;
    private const int MaxSymbolicFrequencies = 4;

    // coefficient * k^Degree, times sin or cos (Sine) of Frequency * k + Phase if Frequency is not null
    private sealed record TrigTerm(Expression Coefficient, int Degree, bool Sine, Expression? Frequency, Expression? Phase);

    private enum FrequencyKind { Regular, Degenerate, Symbolic, Unknown }

    private static bool HasTrigonometric(Expression f, string k) => f switch
    {
        FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos } trig when trig.Argument.GetVariables().Contains(k) => true,
        FunctionExpression function => HasTrigonometric(function.Argument, k),
        AddExpression x => HasTrigonometric(x.Left, k) || HasTrigonometric(x.Right, k),
        SubtractExpression x => HasTrigonometric(x.Left, k) || HasTrigonometric(x.Right, k),
        MultiplyExpression x => HasTrigonometric(x.Left, k) || HasTrigonometric(x.Right, k),
        DivideExpression x => HasTrigonometric(x.Left, k) || HasTrigonometric(x.Right, k),
        NegateExpression x => HasTrigonometric(x.Operand, k),
        PowerExpression x => HasTrigonometric(x.Base, k) || HasTrigonometric(x.Exponent, k),
        _ => false,
    };

    private static Expression Tidy(Expression e)
    {
        using (Steps.Suppress())
        {
            return e.Simplify();
        }
    }

    private static ClosedSum? Trigonometric(Expression f, VariableExpression k, VariableExpression n, int from)
    {
        // additive parts without sine and cosine of k go to the other methods
        var trig = new List<Expression>();
        var others = new List<Expression>();
        void Split(Expression e, bool negative)
        {
            switch (e)
            {
                case AddExpression add:
                    Split(add.Left, negative);
                    Split(add.Right, negative);
                    break;
                case SubtractExpression subtract:
                    Split(subtract.Left, negative);
                    Split(subtract.Right, !negative);
                    break;
                case NegateExpression negate:
                    Split(negate.Operand, !negative);
                    break;
                default:
                    (HasTrigonometric(e, k.Name) ? trig : others).Add(negative ? -e : e);
                    break;
            }
        }

        Split(f, false);
        var terms = new List<TrigTerm>();
        foreach (var part in trig)
        {
            if (ReadTrig(part, k.Name) is not { } read || (terms.Count + read.Count) > MaxTrigTerms)
            {
                return null;
            }

            terms.AddRange(read);
        }

        if (terms.Any(t => t.Frequency is not null && Kind(t.Frequency) == FrequencyKind.Unknown))
        {
            return null;
        }

        var symbolic = terms.Where(t => t.Frequency is not null && Kind(t.Frequency) == FrequencyKind.Symbolic)
            .Select(t => t.Frequency!).Distinct().ToList();
        if (symbolic.Count > MaxSymbolicFrequencies)
        {
            return null;
        }

        ClosedSum? rest = null;
        if (others.Count > 0)
        {
            rest = ClosedForm(others.Aggregate((a, b) => a + b), k, from, n);
            if (rest is null || (rest.Exceptions.Count > 0 && symbolic.Count > 0))
            {
                return null;
            }
        }

        var value = SumTrigonometric(terms, [], k, n, from);
        var cases = new List<SumAngleCase>();
        for (int mask = 1; mask < 1 << symbolic.Count; mask++)
        {
            var zero = symbolic.Where((_, i) => (mask & (1 << i)) != 0).ToList();
            var special = SumTrigonometric(terms, zero, k, n, from);
            cases.Add(new SumAngleCase(zero, rest is null ? special : Tidy(rest.Value + special)));
        }

        if (rest is not null)
        {
            value = Tidy(rest.Value + value);
        }

        Steps.Add("Sum k^d e^(ifk) by finite differences and take real or imaginary parts", value, rule: "trigonometric sum");
        foreach (var frequency in symbolic)
        {
            Steps.Add("The formula assumes that this frequency is not a multiple of 2 pi", frequency, rule: "condition");
        }

        return new ClosedSum(value, n, from, Math.Max(from - 1, rest?.ValidFrom ?? from - 1),
            rest is null ? [] : [.. rest.Exceptions.Select(x => x with { Value = Tidy(x.Value + SumTrigonometric(terms, [], k, n, from)) })])
        {
            Requirements = rest?.Requirements ?? [],
            AngleCases = cases,
        };
    }

    // the terms of a polynomial in k and in sines and cosines of affine functions of k, or null
    private static List<TrigTerm>? ReadTrig(Expression e, string k)
    {
        if (!e.GetVariables().Contains(k))
        {
            return [new TrigTerm(e, 0, false, null, null)];
        }

        switch (e)
        {
            case VariableExpression:
                return [new TrigTerm(Expression.Constant(Rational.One), 1, false, null, null)];
            case NegateExpression negate:
                return ReadTrig(negate.Operand, k)?.Select(t => t with { Coefficient = -t.Coefficient }).ToList();
            case AddExpression add:
                return ReadTrig(add.Left, k) is { } a && ReadTrig(add.Right, k) is { } b && a.Count + b.Count <= MaxTrigTerms
                    ? [.. a, .. b] : null;
            case SubtractExpression subtract:
                return ReadTrig(subtract.Left + -subtract.Right, k);
            case MultiplyExpression multiply:
                return ReadTrig(multiply.Left, k) is { } x && ReadTrig(multiply.Right, k) is { } y ? Times(x, y) : null;
            case DivideExpression divide when !divide.Right.GetVariables().Contains(k)
                && Tidy(divide.Right) is not ConstantExpression { Value.IsZero: true }:
                return ReadTrig(divide.Left, k)?.Select(t => t with { Coefficient = t.Coefficient / divide.Right }).ToList();
            case PowerExpression { Exponent: ConstantExpression { Value: var m } } power
                when m.IsInteger && m >= 0 && m <= MaxTrigDegree:
                if (ReadTrig(power.Base, k) is not { } factor)
                {
                    return null;
                }

                List<TrigTerm>? product = [new TrigTerm(Expression.Constant(Rational.One), 0, false, null, null)];
                for (int i = 0; i < (int)m.Numerator && product is not null; i++)
                {
                    product = Times(product, factor);
                }

                return product;
            case FunctionExpression { FunctionName: KnownFunctions.Sin or KnownFunctions.Cos } trig:
                if (ReadTrig(trig.Argument, k) is not { } argument || argument.Any(t => t.Frequency is not null || t.Degree > 1))
                {
                    return null;
                }

                Expression Collect(int degree) => Tidy(argument.Where(t => t.Degree == degree)
                    .Aggregate((Expression)Expression.Constant(Rational.Zero), (sum, t) => sum + t.Coefficient));
                return [Wave(Expression.Constant(Rational.One), 0, trig.FunctionName == KnownFunctions.Sin, Collect(1), Collect(0))];
            default:
                return null;
        }
    }

    // a wave with a normalised frequency: a constant if the frequency is 0, else without a leading minus sign
    private static TrigTerm Wave(Expression coefficient, int degree, bool sine, Expression frequency, Expression phase)
    {
        if (frequency is ConstantExpression { Value.IsZero: true })
        {
            var value = sine ? Expression.Sin(phase) : Expression.Cos(phase);
            return new TrigTerm(Tidy(coefficient * value), degree, false, null, null);
        }

        if (frequency is NegateExpression || frequency is ConstantExpression { Value.IsNegative: true }
            || frequency is MultiplyExpression { Left: ConstantExpression { Value.IsNegative: true } })
        {
            frequency = Tidy(-frequency);
            phase = Tidy(-phase);
            if (sine)
            {
                coefficient = -coefficient;
            }
        }

        return new TrigTerm(coefficient, degree, sine, frequency, phase);
    }

    // products of waves become sums by the product-to-sum identities
    private static List<TrigTerm>? Times(List<TrigTerm> left, List<TrigTerm> right)
    {
        if (left.Count * right.Count > MaxTrigTerms)
        {
            return null;
        }

        var result = new List<TrigTerm>();
        foreach (var a in left)
        {
            foreach (var b in right)
            {
                int degree = a.Degree + b.Degree;
                if (degree > MaxTrigDegree)
                {
                    return null;
                }

                var coefficient = a.Coefficient * b.Coefficient;
                if (a.Frequency is null || b.Frequency is null)
                {
                    var wave = a.Frequency is null ? b : a;
                    result.Add(wave with { Coefficient = coefficient, Degree = degree });
                    continue;
                }

                var half = coefficient / 2;
                var (sumF, sumP) = (Tidy(a.Frequency + b.Frequency), Tidy(a.Phase! + b.Phase!));
                var (differenceF, differenceP) = (Tidy(a.Frequency - b.Frequency), Tidy(a.Phase! - b.Phase!));
                bool sine = a.Sine != b.Sine;
                // sin a cos b and cos a sin b are sines, sin a sin b and cos a cos b cosines
                result.Add(Wave(a.Sine && b.Sine ? -half : half, degree, sine, sumF, sumP));
                result.Add(Wave(!a.Sine && b.Sine ? -half : half, degree, sine, differenceF, differenceP));
            }
        }

        return result;
    }

    // x = q pi with a rational q
    private static Rational? PiMultiple(Expression e) => e switch
    {
        FunctionExpression { FunctionName: "pi" } => Rational.One,
        NegateExpression x => -PiMultiple(x.Operand),
        MultiplyExpression { Left: ConstantExpression c } x => c.Value * PiMultiple(x.Right),
        MultiplyExpression { Right: ConstantExpression c } x => c.Value * PiMultiple(x.Left),
        DivideExpression { Right: ConstantExpression { Value.IsZero: false } c } x => PiMultiple(x.Left) / c.Value,
        _ => null,
    };

    // r sqrt(s) with rationals r != 0 and s > 0: algebraic and not 0, hence not a multiple of pi
    private static bool IsNonzeroRadical(Expression e) => e switch
    {
        ConstantExpression { Value.IsZero: false } => true,
        FunctionExpression { FunctionName: KnownFunctions.Sqrt, Argument: ConstantExpression { Value: var s } } => s > 0,
        PowerExpression { Base: ConstantExpression { Value: var s }, Exponent: ConstantExpression } => s > 0,
        NegateExpression x => IsNonzeroRadical(x.Operand),
        MultiplyExpression x => IsNonzeroRadical(x.Left) && IsNonzeroRadical(x.Right),
        DivideExpression x => IsNonzeroRadical(x.Left) && IsNonzeroRadical(x.Right),
        _ => false,
    };

    private static FrequencyKind Kind(Expression frequency)
    {
        if (frequency.GetVariables().Count > 0)
        {
            return FrequencyKind.Symbolic;
        }

        if (PiMultiple(frequency) is { } q)
        {
            return (q / 2).IsInteger ? FrequencyKind.Degenerate : FrequencyKind.Regular;
        }

        return IsNonzeroRadical(frequency) ? FrequencyKind.Regular : FrequencyKind.Unknown;
    }

    // sum_{k=from}^{n} of the terms; frequencies in vanishing are multiples of 2 pi
    private static Expression SumTrigonometric(List<TrigTerm> terms, List<Expression> vanishing, VariableExpression k,
        VariableExpression n, int from)
    {
        var polynomial = new List<Expression>();
        var alternating = new List<Expression>();
        var waves = new List<TrigTerm>();
        foreach (var term in terms)
        {
            var power = Expression.Pow(k, term.Degree);
            if (term.Frequency is null)
            {
                polynomial.Add(term.Coefficient * power);
            }
            else if (vanishing.Contains(term.Frequency) || Kind(term.Frequency) == FrequencyKind.Degenerate)
            {
                // at integers k the wave is the constant sin p or cos p
                var constant = term.Sine ? Expression.Sin(term.Phase!) : Expression.Cos(term.Phase!);
                polynomial.Add(term.Coefficient * constant * power);
            }
            else if (PiMultiple(term.Frequency) is { IsInteger: true })
            {
                // an odd multiple of pi: at integers k the wave is (-1)^k sin p or (-1)^k cos p
                var constant = term.Sine ? Expression.Sin(term.Phase!) : Expression.Cos(term.Phase!);
                alternating.Add(term.Coefficient * constant * power * Expression.Pow(Expression.Constant(-Rational.One), k));
            }
            else
            {
                waves.Add(term);
            }
        }

        Expression result = Expression.Constant(Rational.Zero);
        foreach (var group in waves.GroupBy(t => (t.Sine, t.Frequency!, t.Phase!)))
        {
            var (sine, frequency, phase) = group.Key;
            var coefficients = group.GroupBy(t => t.Degree)
                .Select(g => (Degree: g.Key, Value: Tidy(g.Aggregate((Expression)Expression.Constant(Rational.Zero), (s, t) => s + t.Coefficient))))
                .Where(c => c.Value is not ConstantExpression { Value.IsZero: true })
                .ToList();
            if (coefficients.Count == 0)
            {
                continue;
            }

            var upper = Antidifference(coefficients, sine, frequency, phase, n + 1, j => Tidy(n + new Rational(j + 1, 2)), null);
            var lower = Antidifference(coefficients, sine, frequency, phase, Expression.Constant(from),
                j => Expression.Constant(from + new Rational(j - 1, 2)), from);
            result += upper - lower;
        }

        foreach (var part in new[] { polynomial, alternating }.Where(x => x.Count > 0))
        {
            var sum = ClosedForm(Tidy(part.Aggregate((a, b) => a + b)), k, from, n)
                ?? throw new InvalidOperationException("A polynomial, also times (-1)^k, has a closed sum");
            result += sum.Value;
        }

        return Tidy(result);
    }

    // F(k) = sum_j (-1)^j Delta^j p(k) / (2 sin(f/2))^(j+1) * W(f (k + (j-1)/2) + phase - (j+1) pi/2) with F(k+1) - F(k) = p(k) W(fk + phase),
    // W = sin or cos; position(j) is k + (j-1)/2 at the point of evaluation
    private static Expression Antidifference(List<(int Degree, Expression Value)> p, bool sine, Expression frequency, Expression phase,
        Expression point, Func<int, Expression> position, int? number)
    {
        var half = Tidy(2 * Expression.Sin(frequency / 2));
        var differences = p.Select(c => Polynomial.Monomial(Rational.One, c.Degree)).ToList();
        Expression result = Expression.Constant(Rational.Zero);
        for (int j = 0; differences.Any(d => !d.IsZero); j++)
        {
            Expression weight = Expression.Constant(Rational.Zero);
            for (int i = 0; i < p.Count; i++)
            {
                if (differences[i].IsZero)
                {
                    continue;
                }

                var at = number is { } x
                    ? Expression.Constant(differences[i].Evaluate(new Rational(x)))
                    : Tidy(differences[i].ToExpression(Expression.Variable("k")).Substitute(Expression.Variable("k"), point));
                weight += p[i].Value * at;
            }

            var angle = Tidy(frequency * position(j) + phase);
            // W(angle - (j+1) pi/2) by the quarter turns
            int turn = (j + 1) % 4;
            bool toSine = turn % 2 == 0 ? sine : !sine;
            bool negate = sine ? turn is 1 or 2 : turn is 2 or 3;
            var wave = toSine ? Expression.Sin(angle) : Expression.Cos(angle);
            var term = weight * wave / Expression.Pow(half, j + 1);
            result = (j % 2 == 1) ^ negate ? result - term : result + term;
            for (int i = 0; i < differences.Count; i++)
            {
                differences[i] = Difference(differences[i]);
            }
        }

        return result;
    }

    // p(k+1) - p(k)
    private static Poly Difference(Poly p)
    {
        var shifted = Polynomial.Of(Rational.Zero);
        var step = Polynomial.Of(Rational.One, Rational.One);
        for (int i = p.Degree; i >= 0; i--)
        {
            shifted = shifted * step + Polynomial.Of(p[i]);
        }

        return shifted - p;
    }
}
