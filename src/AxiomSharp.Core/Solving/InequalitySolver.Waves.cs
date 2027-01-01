using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

public static partial class InequalitySolver
{
    // a F(p x + q) + b R 0 with one trigonometric F: the ends are arcsin, arccos, arctan or arccot of c = -b/a and the
    // poles of F, so no root has to be searched. null: some inequality is not of this form (or nothing repeats), and the
    // general method decides.
    private static InequalityResult? SolveWaves(List<Inequality> list, string variable)
    {
        // a single inequality of this kind that holds nowhere or everywhere stays with the general method
        if (CommonPeriod(list, variable) is not { } period)
        {
            return null;
        }

        try
        {
            var lines = new List<string>();
            PeriodicIntervalSet? all = null;
            foreach (var q in list)
            {
                if (SolveWave(q, variable, lines) is not { } set)
                {
                    return null;
                }

                all = all is null ? set : all.Intersect(set);
            }

            if (all is null)
            {
                return null;
            }

            var found = new InequalityResult(IntervalSet.Empty, true, InequalityMethod.EquationSolver, []);
            if (all.IsEmpty || all.IsAll)
            {
                found = found with { Solution = all.IsEmpty ? IntervalSet.Empty : IntervalSet.All };
            }
            else
            {
                found = found with { Periodic = all };
            }

            lines.Add($"The inequality repeats with the period {period}; one period gives the set: {all}");
            foreach (var line in lines)
            {
                Steps.Add(line, null, "periodicity");
            }

            return found with { Steps = [.. lines] };
        }
        catch (Exception e) when (e is NotSupportedException or ArithmeticException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    private static PeriodicIntervalSet? SolveWave(Inequality q, string variable, List<string> lines)
    {
        var difference = q.Left - q.Right;
        if (Approximation.In(difference) || Affine(difference, variable) is not var (factor, wave, shift) || wave is null || factor.IsZero
            || DefinitionOfEquation.Parts(wave.Argument, real: true).Any(p => p.Condition.Left.GetVariables().Contains(variable))
            || WavePeriod(wave, variable) is not { } own)
        {
            return null;
        }

        // F(u) R c
        var c = Mute(() => (-shift / Expression.Constant(factor)).Simplify());
        var kind = factor.IsNegative ? Flip(q.Kind) : q.Kind;
        int? Against(Rational value) => EquationSolver.SignOfConstant(c - Expression.Constant(value));
        if (Against(Rational.One) is not { } upper || Against(-Rational.One) is not { } lower)
        {
            return null;
        }

        var name = wave.FunctionName;
        if (name is KnownFunctions.Sin or KnownFunctions.Cos && (upper > 0 || lower < 0))
        {
            return null;        // holds everywhere or nowhere
        }

        var pi = Expression.Pi;
        var zero = C(Rational.Zero);
        var half = pi / 2;
        Expression Value(Expression e) => Mute(() => e.Simplify());
        // where F(u) > c (open intervals), where F(u) = c and where F has a pole, all within one period of F
        var above = new List<(Expression From, Expression To)>();
        var level = new List<Expression>();
        var poles = new List<Expression>();
        switch (name)
        {
            case KnownFunctions.Sin:
                {
                    var s = Value(Expression.Function("arcsin", c));
                    above.Add((s, pi - s));
                    level.AddRange([s, pi - s]);
                    break;
                }

            case KnownFunctions.Cos:
                {
                    var t = Value(Expression.Function("arccos", c));
                    above.Add((-t, t));
                    level.AddRange([-t, t]);
                    break;
                }

            case KnownFunctions.Tan:
                {
                    var t = Value(Expression.Function("arctan", c));
                    above.Add((t, half));
                    level.Add(t);
                    poles.Add(half);
                    break;
                }

            case KnownFunctions.Cot:
                {
                    // arccot(c) = pi/2 - arctan(c) gives the multiples of pi that arccot alone does not simplify to
                    var tangent = Value(Expression.Function("arctan", c));
                    var t = Inverts(tangent) ? Value(Expression.Function("arccot", c)) : Value(half - tangent);
                    above.Add((zero, t));
                    level.Add(t);
                    poles.Add(zero);
                    break;
                }

            case KnownFunctions.Sec:
                {
                    poles.AddRange([-half, half]);
                    if (upper < 0 && lower > 0)                     // |c| < 1: sec u > c where cos u > 0
                    {
                        above.Add((-half, half));
                        break;
                    }

                    var t = Value(Expression.Function("arccos", Value(1 / c)));
                    level.AddRange([-t, t]);
                    if (upper >= 0)                                 // 0 < cos u < 1/c
                    {
                        above.Add((t, half));
                        above.Add((-half, -t));
                    }
                    else                                            // cos u > 0 or cos u < 1/c
                    {
                        above.Add((-half, half));
                        above.Add((t, 2 * pi - t));
                    }

                    break;
                }

            case KnownFunctions.Csc:
                {
                    poles.AddRange([zero, pi]);
                    if (upper < 0 && lower > 0)
                    {
                        above.Add((zero, pi));
                        break;
                    }

                    var s = Value(Expression.Function("arcsin", Value(1 / c)));
                    level.AddRange([s, pi - s]);
                    if (upper >= 0)                                 // 0 < sin u < 1/c
                    {
                        above.Add((zero, s));
                        above.Add((pi - s, pi));
                    }
                    else                                            // sin u > 0 or sin u < 1/c
                    {
                        above.Add((zero, pi));
                        above.Add((pi - s, 2 * pi + s));
                    }

                    break;
                }

            default:
                return null;
        }

        var coefficients = PolynomialSolver.Coefficients(wave.Argument.Simplify(), variable)!;
        var slope = coefficients[1].Simplify();
        var offset = coefficients.GetValueOrDefault(0, zero);
        if (EquationSolver.SignOfConstant(slope) is not { } direction || direction == 0)
        {
            return null;
        }

        var length = own.OfPi ? (C(own.Factor) * pi).Simplify() : C(own.Factor);
        // x = (u - offset) / slope term by term; with a slope r * pi the factor pi is cancelled in every term
        var ofPi = !own.OfPi;
        var divisor = ofPi ? Value(OverPi(slope)) : slope;
        Expression Term(Expression t) => Value(Value(ofPi ? OverPi(t) : t) / divisor);
        Expression X(Expression u)
        {
            if (divisor.Equals((Expression)1) && !ofPi)
            {
                return offset.IsZero ? u : Value(u - offset);
            }

            var terms = Terms(u, false).Concat(Terms(offset, true)).Where(t => !t.Term.IsZero)
                .Select(t => (t.Negative, Term: Term(t.Term))).ToList();
            if (terms.Count == 0)
            {
                return zero;
            }

            var sum = terms[0].Negative ? Value(-terms[0].Term) : terms[0].Term;
            foreach (var (negative, term) in terms.Skip(1))
            {
                sum = negative ? sum - term : sum + term;
            }

            return Value(sum);
        }

        PeriodicIntervalSet Points(IEnumerable<Expression> us)
            => PeriodicIntervalSet.Of(length, us.Select(X).Select(x => new RealInterval(x, true, x, true)));

        var open = above.Select(i => (From: Value(i.From), To: Value(i.To))).Where(i => RealOrder.Compare(i.From, i.To) < 0)
            .Select(i => direction > 0 ? new RealInterval(X(i.From), false, X(i.To), false) : new RealInterval(X(i.To), false, X(i.From), false));
        var greater = PeriodicIntervalSet.Of(length, open);
        var result = kind switch
        {
            InequalityKind.Greater => greater,
            InequalityKind.GreaterOrEqual => greater.Union(Points(level)),
            InequalityKind.Less => greater.Union(Points(level)).Union(Points(poles)).Complement(),
            InequalityKind.LessOrEqual => greater.Union(Points(poles)).Complement(),
            _ => Points(level).Union(Points(poles)).Complement(),
        };

        lines.Add($"{name}({wave.Argument}) {Symbol(kind)} {c}: the ends are the solutions of {name}({wave.Argument}) = {c}"
            + (poles.Count > 0 ? $" and the poles of {name}" : "") + $", in closed form: {result}");
        return result;
    }

    private static bool Inverts(Expression e)
        => e is FunctionExpression { FunctionName: "arctan" } || e.GetChildren().Any(Inverts);

    private static IEnumerable<(bool Negative, Expression Term)> Terms(Expression e, bool negative) => e switch
    {
        AddExpression a => Terms(a.Left, negative).Concat(Terms(a.Right, negative)),
        SubtractExpression s => Terms(s.Left, negative).Concat(Terms(s.Right, !negative)),
        NegateExpression n => Terms(n.Operand, !negative),
        _ => [(negative, e)],
    };

    // e / pi, with the factor pi cancelled where e is visibly a multiple of it
    private static Expression OverPi(Expression e)
    {
        return Cancel(e) ?? e / Expression.Pi;

        static Expression? Cancel(Expression x) => x switch
        {
            _ when x.Equals(Expression.Pi) => 1,
            MultiplyExpression m => Cancel(m.Left) is { } l ? l * m.Right : Cancel(m.Right) is { } r ? m.Left * r : null,
            DivideExpression d => Cancel(d.Left) is { } n ? n / d.Right : null,
            NegateExpression n => Cancel(n.Operand) is { } o ? -o : null,
            _ => null,
        };
    }

    // e = factor * wave + shift with a rational factor and a shift without the variable; null if e is not of this form
    private static (Rational Factor, FunctionExpression? Wave, Expression Shift)? Affine(Expression e, string variable)
    {
        var zero = C(Rational.Zero);
        if (!e.GetVariables().Contains(variable))
        {
            return e.GetVariables().IsEmpty ? (Rational.Zero, null, e) : null;
        }

        if (IsWave(e, variable))
        {
            return (Rational.One, (FunctionExpression)e, zero);
        }

        switch (e)
        {
            case AddExpression a: return Sum(a.Left, a.Right, Rational.One);
            case SubtractExpression s: return Sum(s.Left, s.Right, -Rational.One);
            case NegateExpression n:
                return Affine(n.Operand, variable) is var (f, w, b) ? (-f, w, -b) : null;
            case MultiplyExpression m when Number(m.Left) is { } k:
                return Scale(m.Right, k);
            case MultiplyExpression m when Number(m.Right) is { } k:
                return Scale(m.Left, k);
            case DivideExpression d when Number(d.Right) is { IsZero: false } k:
                return Scale(d.Left, Rational.One / k);
            default: return null;
        }

        static Rational? Number(Expression x)
            => x is ConstantExpression { IsApproximate: false, Value: var v } ? v : null;

        (Rational, FunctionExpression?, Expression)? Scale(Expression inner, Rational k)
            => !k.IsZero && Affine(inner, variable) is var (f, w, b) ? (f * k, w, C(k) * b) : null;

        (Rational, FunctionExpression?, Expression)? Sum(Expression left, Expression right, Rational sign)
        {
            if (Affine(left, variable) is not var (f, w, b) || Affine(right, variable) is not var (g, v, d)
                || (w is not null && v is not null && !w.Equals(v)))
            {
                return null;
            }

            return (f + (sign * g), w ?? v, sign.IsOne ? b + d : b - d);
        }
    }
}
