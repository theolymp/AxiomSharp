using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Simplification;

namespace AxiomSharp.Core.Solving;

public static partial class InequalitySolver
{
    // a common period longer than this many of the shortest one is not searched
    private const int MaxWaves = 64;

    // bounds of the work, counted in oscillations per period (roughly the degree in the sine and cosine of the period):
    // more are refused, and above the second bound the ends are not searched for closed forms
    private const int MaxDegree = 64;
    private const int MaxFormulaDegree = 8;

    // Where x occurs only as sin(px + q), cos(px + q), ... with commensurable p, the inequalities and their domain repeat
    // with a common period T: they are solved on a window around [0, T) and the part in [0, T) is the whole answer.
    private static InequalityResult? SolvePeriodic(List<Inequality> list, string variable, EvaluationContext? context)
    {
        if (CommonPeriod(list, variable) is not { } period)
        {
            return null;
        }

        if (list.Any(q => Oscillations(q.Left - q.Right, variable, period, factors: false) > MaxDegree))
        {
            throw new NotSupportedException($"The inequality repeats with the period {period} but oscillates too often in one period to be solved; add inequalities that bound {variable} from below and from above.");
        }

        var x = Expression.Variable(variable);
        var length = RealOrder.Value(period);
        // the ends of the window must not be critical points: they are fractions with a large prime denominator, which also
        // stay so after the margin of the root search; a second window is tried if the first one is not decided
        foreach (var (left, right, denominator) in new[] { (new Rational(3, 8), new Rational(11, 8), 1009), (new Rational(5, 17), new Rational(23, 17), 7919) })
        {
            var parts = new Rational(denominator);
            var low = -(Rational.Floor(length * left * parts) + Rational.One) / parts;
            var high = (Rational.Floor(length * right * parts) + Rational.One) / parts;
            InequalityResult found;
            try
            {
                found = SolveBounded([.. list, new(x, InequalityKind.Greater, Expression.Constant(low)), new(x, InequalityKind.Less, Expression.Constant(high))],
                    variable, context, period);
            }
            catch (NotSupportedException)
            {
                continue;
            }

            var cells = found.Solution.Intersect(IntervalSet.Of(RealInterval.ClosedOpen(Expression.Constant(Rational.Zero), period)));
            var set = PeriodicIntervalSet.Of(period, cells.Intervals);
            if (set.IsEmpty || set.IsAll)
            {
                return found with { Solution = set.IsEmpty ? IntervalSet.Empty : IntervalSet.All };
            }

            return found with
            {
                Solution = IntervalSet.Empty,
                Periodic = set,
                Steps = found.Steps.Add($"The inequality repeats with the period {period}; one period gives the set: {set}"),
            };
        }

        return null;
    }

    private static Expression? CommonPeriod(List<Inequality> list, string variable)
    {
        var periods = new List<(Rational Factor, bool OfPi)>();
        if (!list.All(q => Collect(q.Left) && Collect(q.Right)) || periods.Count == 0 || periods.Any(p => p.OfPi != periods[0].OfPi))
        {
            return null;
        }

        var numerator = periods.Aggregate(System.Numerics.BigInteger.One,
            (all, p) => all / System.Numerics.BigInteger.GreatestCommonDivisor(all, p.Factor.Numerator) * p.Factor.Numerator);
        var denominator = periods.Aggregate(System.Numerics.BigInteger.Zero,
            (all, p) => System.Numerics.BigInteger.GreatestCommonDivisor(all, p.Factor.Denominator));
        var common = new Rational(numerator, denominator);
        if (common / periods.Min(p => p.Factor) > MaxWaves)
        {
            return null;
        }

        var factor = Expression.Constant(common);
        return periods[0].OfPi ? (factor * Expression.Pi).Simplify() : factor;

        bool Collect(Expression e)
        {
            if (!e.GetVariables().Contains(variable))
            {
                return true;
            }

            if (IsWave(e, variable))
            {
                if (WavePeriod((FunctionExpression)e, variable) is not { } own)
                {
                    return false;
                }

                periods.Add(own);
                return true;
            }

            // pointwise operations only: other nodes may depend on x in ways their children do not show
            return e is AddExpression or SubtractExpression or MultiplyExpression or DivideExpression or NegateExpression
                    or PowerExpression or FunctionExpression
                && e.GetChildren() is { Count: > 0 } children && children.All(Collect);
        }
    }

    /// <summary>
    /// Why periodic parts without letters have no periodic description, as a further sentence of a refusal: the quotient of
    /// two of their periods is not a rational number that is found. Empty if this is not the obstacle.
    /// </summary>
    internal static string PeriodReason(IEnumerable<Expression> sides, string variable)
    {
        var waves = new List<FunctionExpression>();
        foreach (var side in sides)
        {
            Visit(side);
        }

        var slopes = new List<(FunctionExpression Wave, Expression Slope)>();
        foreach (var wave in waves)
        {
            if (!IsWave(wave, variable) || wave.GetVariables().Any(v => v != variable && v != "i"))
            {
                return string.Empty;
            }

            slopes.Add((wave, PolynomialSolver.Coefficients(wave.Argument.Simplify(), variable)![1].Simplify()));
        }

        foreach (var (wave, slope) in slopes.Skip(1))
        {
            var quotient = (slope / slopes[0].Slope).Simplify();
            if (quotient is not ConstantExpression && !Approximation.In(quotient) && RationalQuotient(quotient) is null)
            {
                return $" The periods of {slopes[0].Wave} and {wave} have the quotient {quotient}, which is not a rational number that is found: the parts do not repeat together, so there is no periodic description. Add inequalities that bound {variable} from below and from above.";
            }
        }

        return string.Empty;

        void Visit(Expression e)
        {
            if (IsTrigonometric(e, out var wave) && wave.Argument.GetVariables().Contains(variable))
            {
                waves.Add(wave);
            }

            foreach (var child in e.GetChildren())
            {
                Visit(child);
            }
        }

        static Rational? RationalQuotient(Expression q)
        {
            var near = RealOrder.Value(q);
            var margin = Rational.Abs(near) / new Rational(1_000_000_000_000_000_000L);
            var ratio = CertifiedRoots.Simplest(near - margin, near + margin);
            return RealOrder.Compare(q, Expression.Constant(ratio)) == 0 ? ratio : null;
        }
    }

    // sin(px + q), ... with a polynomial argument of degree 1
    private static bool IsWave(Expression e, string variable)
        => e is FunctionExpression
        {
            FunctionName: KnownFunctions.Sin or KnownFunctions.Cos or KnownFunctions.Tan
            or KnownFunctions.Cot or KnownFunctions.Sec or KnownFunctions.Csc
        } wave
        && PolynomialSolver.Coefficients(wave.Argument.Simplify(), variable) is { } c
        && c.Keys.All(k => k is 0 or 1) && c.TryGetValue(1, out var slope) && !slope.GetVariables().Contains(variable);

    // sin(px) has the period 2π/|p|, tan(px) the period π/|p|; null if p is neither rational nor a rational multiple of π
    private static (Rational Factor, bool OfPi)? WavePeriod(FunctionExpression wave, string variable)
    {
        var slope = PolynomialSolver.Coefficients(wave.Argument.Simplify(), variable)![1];
        var turns = new Rational(wave.FunctionName is KnownFunctions.Tan or KnownFunctions.Cot ? 1 : 2);
        if (slope.Simplify() is ConstantExpression { IsApproximate: false, Value: { IsZero: false } p })
        {
            return (turns / Rational.Abs(p), true);
        }

        return !Approximation.In(slope) && RadicalReduction.PiMultiple(slope.Simplify()) is { IsZero: false } r
            ? (turns / Rational.Abs(r), false)
            : null;
    }

    // waves per period: added along products and powers, the largest one along sums; with factors the parts of a product
    // count separately, since their zeros are found one by one
    private static int Oscillations(Expression e, string variable, Expression period, bool factors)
    {
        const int Many = 1_000_000;
        if (!e.GetVariables().Contains(variable))
        {
            return 0;
        }

        if (IsWave(e, variable))
        {
            if (WavePeriod((FunctionExpression)e, variable) is not { } own)
            {
                return 0;
            }

            var length = own.OfPi ? own.Factor * RealOrder.Value(Expression.Pi) : own.Factor;
            var count = Rational.Floor((RealOrder.Value(period) / length) + Rational.Half);
            return count > Many ? Many : count.IsZero ? 1 : (int)count.Numerator;
        }

        switch (e)
        {
            case MultiplyExpression or DivideExpression:
                var parts = e.GetChildren().Select(c => Oscillations(c, variable, period, factors)).ToList();
                return factors ? parts.Max() : Math.Min(Many, parts.Sum());
            case PowerExpression { Exponent: ConstantExpression { Value: { IsInteger: true } n } } power:
                var one = Oscillations(power.Base, variable, period, factors);
                return factors ? one : (int)Math.Min(Many, one * Math.Min(Many, Math.Abs((double)n.Numerator)));
            default:
                var below = factors && e is NegateExpression;
                return e.GetChildren().Select(c => Oscillations(c, variable, period, below)).DefaultIfEmpty(0).Max();
        }
    }
}
