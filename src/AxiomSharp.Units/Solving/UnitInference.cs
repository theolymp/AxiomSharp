#nullable enable

using System.Runtime.CompilerServices;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Solving;

/// <summary>The units declared for symbols. The first declaration also switches on the check in <see cref="Problem.Solve"/>.</summary>
internal static class DeclaredUnits
{
    private static readonly ConditionalWeakTable<Symbol, PhysicalUnit> Units = new();

    static DeclaredUnits() => Problem.Check = static (equations, conditions, objective) =>
    {
        var expressions = objective is null ? equations : [.. equations, objective];
        // without a declared unit there is nothing to check
        if (!expressions.SelectMany(e => e.GetSymbols()).Concat(conditions.SelectMany(c => c.Symbols)).Any(s => Of(s) is not null))
        {
            return;
        }

        var none = new Dictionary<Symbol, Quantity>();
        OffsetTemperatures.Require(equations, conditions, none);
        var inference = new UnitInference(none);
        foreach (var e in equations)
        {
            inference.Equation(e);
        }

        foreach (var c in conditions)
        {
            inference.Condition(c);
        }

        if (objective is not null)
        {
            inference.DimensionsOf(objective);
        }
    };

    public static void Declare(Symbol symbol, PhysicalUnit unit) => Units.AddOrUpdate(symbol, unit);

    public static PhysicalUnit? Of(Symbol symbol) => Units.TryGetValue(symbol, out var unit) ? unit : null;
}

/// <summary>
/// A bare number next to a single temperature on an offset scale is ambiguous, because it would be read in kelvin: <c>Tc &gt; 0</c> accepts
/// $-5\ ^\circ\mathrm{C}$. Differences such as <c>Tc - Ta &gt; 0</c> do not depend on the zero of the scale and stay valid.
/// </summary>
internal static class OffsetTemperatures
{
    public static void Require(IEnumerable<Expression> equations, IEnumerable<Condition> conditions, IReadOnlyDictionary<Symbol, Quantity> values)
    {
        foreach (var e in equations)
        {
            var terms = Terms(e.Simplify(), 1).ToList();
            if (IsPoint(terms, values))
            {
                throw Error(e.ToString()!);
            }
        }

        foreach (var c in conditions)
        {
            Require(c, values);
        }
    }

    public static DimensionalAnalysisException Error(string what)
        => new($"{what}: a number without a unit next to a temperature in °C or °F is ambiguous (it would be read in kelvin); state the unit, for example as a given value in °C or K.");

    private static void Require(Condition condition, IReadOnlyDictionary<Symbol, Quantity> values)
    {
        switch (condition)
        {
            case Condition.Relation r:
                var (left, right) = (Terms(r.Left.Simplify(), 1).ToList(), Terms(r.Right.Simplify(), 1).ToList());
                if ((left.Count == 0 && IsPoint(right, values)) || (right.Count == 0 && IsPoint(left, values)))
                {
                    throw Error($"Cannot compare {r.Left} with {r.Right}");
                }

                break;
            case Condition.Conjunction c: Require(c.Left, values); Require(c.Right, values); break;
            case Condition.Disjunction d: Require(d.Left, values); Require(d.Right, values); break;
            case Condition.Negation n: Require(n.Operand, values); break;
        }
    }

    // the summands that are not plain numbers, with their signs
    private static IEnumerable<(int Sign, Expression Term)> Terms(Expression e, int sign) => e switch
    {
        AddExpression a => Terms(a.Left, sign).Concat(Terms(a.Right, sign)),
        SubtractExpression s => Terms(s.Left, sign).Concat(Terms(s.Right, -sign)),
        NegateExpression n => Terms(n.Operand, -sign),
        MultiplyExpression { Left: ConstantExpression c } m => Terms(m.Right, sign * c.Value.Numerator.Sign),
        MultiplyExpression { Right: ConstantExpression c } m => Terms(m.Left, sign * c.Value.Numerator.Sign),
        DivideExpression { Right: ConstantExpression c } d => Terms(d.Left, sign * c.Value.Numerator.Sign),
        _ => e.GetSymbols().Count == 0 ? [] : [(sign, e)],
    };

    // temperatures of one sign are a point on the scale (a temperature, a sum, a mean), both signs a difference or a relation
    private static bool IsPoint(List<(int Sign, Expression Term)> terms, IReadOnlyDictionary<Symbol, Quantity> values)
        => terms.Count > 0 && terms.All(t => t.Sign == terms[0].Sign && IsPoint(t.Term, values));

    private static bool IsPoint(Expression term, IReadOnlyDictionary<Symbol, Quantity> values) => term switch
    {
        VariableExpression v => values.TryGetValue(v.Symbol, out var q) ? q.Unit.IsAffine : DeclaredUnits.Of(v.Symbol) is { IsAffine: true },
        MultiplyExpression m => IsPoint(m.Left, values) || IsPoint(m.Right, values),
        DivideExpression d => IsPoint(d.Left, values) != IsPoint(d.Right, values),          // a ratio of temperatures is a number
        PowerExpression p => IsPoint(p.Base, values),
        FunctionExpression { FunctionName: KnownFunctions.Abs or KnownFunctions.Sqrt or KnownFunctions.Cbrt } f => IsPoint(f.Argument, values),
        AddExpression or SubtractExpression or NegateExpression => IsPoint([.. Terms(term, 1)], values),
        _ => false,
    };
}

/// <summary>
/// Finds the dimensions of the symbols of equations. Every sum, comparison and function argument gives a linear equation between the
/// exponents of the dimensions; a contradiction is a <see cref="DimensionalAnalysisException"/>.
/// </summary>
internal sealed class UnitInference
{
    // the dimension of a term: a known part and unknown dimensions of symbols with their exponents
    private sealed record Form(Dimensions Known, Dictionary<Symbol, Rational> Open)
    {
        public Form Power(Rational k) => k.IsZero ? Number : new(Known.Power(k), Open.ToDictionary(p => p.Key, p => p.Value * k));

        public Form Times(Form other, Rational power)
        {
            var open = new Dictionary<Symbol, Rational>(Open);
            foreach (var (s, k) in other.Open)
            {
                var sum = open.GetValueOrDefault(s) + k * power;
                if (sum.IsZero)
                {
                    open.Remove(s);
                }
                else
                {
                    open[s] = sum;
                }
            }
            return new(Known * other.Known.Power(power), open);
        }
    }

    private static readonly Form Number = new(Dimensions.Dimensionless, []);

    private readonly IReadOnlyDictionary<Symbol, Quantity> _values;
    private readonly Dictionary<Symbol, Form> _solved = [];

    public UnitInference(IReadOnlyDictionary<Symbol, Quantity> values) => _values = values;

    /// <summary>The dimension of a symbol, or <c>null</c> if the equations leave it open.</summary>
    public Dimensions? Of(Symbol symbol) => Resolve(OfSymbol(symbol)) is { Open.Count: 0 } f ? f.Known : null;

    /// <summary>The dimension of an expression, or <c>null</c> if it is left open. Zero has every dimension and counts as a number.</summary>
    public Dimensions? DimensionsOf(Expression expression)
        => Analyse(expression) is not { } form ? Dimensions.Dimensionless : Resolve(form) is { Open.Count: 0 } f ? f.Known : null;

    public void Equation(Expression zero) => Analyse(zero);

    public void Condition(Condition condition)
    {
        switch (condition)
        {
            case Condition.Relation r: Same(r.Left, r.Right, "compare"); break;
            case Condition.Conjunction c: Condition(c.Left); Condition(c.Right); break;
            case Condition.Disjunction d: Condition(d.Left); Condition(d.Right); break;
            case Condition.Negation n: Condition(n.Operand); break;
        }
    }

    private Form OfSymbol(Symbol symbol)
        => _values.TryGetValue(symbol, out var q) ? new(q.Dimensions, [])
            : DeclaredUnits.Of(symbol) is { } unit ? new(unit.Dimensions, [])
            : new(Dimensions.Dimensionless, new() { [symbol] = 1 });

    private Form Resolve(Form form)
    {
        var result = new Form(form.Known, []);
        foreach (var (s, k) in form.Open)
        {
            result = result.Times(_solved.TryGetValue(s, out var f) ? f : new(Dimensions.Dimensionless, new() { [s] = 1 }), k);
        }

        return result;
    }

    // null: the term is 0 and fits every dimension
    private Form? Analyse(Expression e)
    {
        switch (e)
        {
            case ConstantExpression c: return c.Value.IsZero ? null : Number;
            case VariableExpression v: return OfSymbol(v.Symbol);
            case AddExpression a: return Same(a.Left, a.Right, "add");
            case SubtractExpression s: return Same(s.Left, s.Right, "subtract");
            case NegateExpression n: return Analyse(n.Operand);
            case MultiplyExpression m:
                {
                    var (l, r) = (Analyse(m.Left), Analyse(m.Right));
                    return l is null || r is null ? null : l.Times(r, 1);
                }
            case DivideExpression d:
                {
                    var (l, r) = (Analyse(d.Left), Analyse(d.Right));
                    return l is null || r is null ? null : l.Times(r, -1);
                }
            case PowerExpression p:
                {
                    RequireNumber(p.Exponent, "the exponent");
                    if (Analyse(p.Base) is not { } b)
                    {
                        return null;
                    }

                    if (ExponentValue(p.Exponent) is { } k)
                    {
                        return b.Power(k);
                    }

                    Join(b, Number, () => $"{p}: the exponent is no fixed number, so the base {p.Base} must be a number, not {Text(b)}.");
                    return Number;
                }
            case FunctionExpression { FunctionName: KnownFunctions.Abs } f: return Analyse(f.Argument);
            case FunctionExpression { FunctionName: KnownFunctions.Sqrt } f: return Analyse(f.Argument)?.Power(new Rational(1, 2));
            case FunctionExpression { FunctionName: KnownFunctions.Cbrt } f: return Analyse(f.Argument)?.Power(new Rational(1, 3));
            case FunctionExpression { FunctionName: KnownFunctions.Sign or "sgn" } f: Analyse(f.Argument); return Number;
            default:
                foreach (var child in e.GetChildren())
                {
                    RequireNumber(child, $"the argument of {e}");
                }

                return Number;
        }
    }

    private Rational? ExponentValue(Expression exponent)
    {
        foreach (var s in exponent.GetSymbols())
        {
            if (!_values.TryGetValue(s, out var q))
            {
                return null;
            }

            exponent = exponent.Substitute(new VariableExpression(s), Expression.Constant(q.SIValue));
        }
        return exponent.Simplify() is ConstantExpression c ? c.Value : null;
    }

    private Form? Same(Expression left, Expression right, string verb)
    {
        var (l, r) = (Analyse(left), Analyse(right));
        if (l is null || r is null)
        {
            return l ?? r;
        }

        Join(l, r, () => $"Cannot {verb} {left} {Text(l)} and {right} {Text(r)}: the units do not fit together.");
        return l;
    }

    private void RequireNumber(Expression e, string role)
    {
        if (Analyse(e) is { } f)
        {
            Join(f, Number, () => $"{role}: {e} must be a number without a unit, not {Text(f)}.");
        }
    }

    private void Join(Form a, Form b, Func<string> message)
    {
        var rest = Resolve(a.Times(b, -1));
        if (rest.Open.Count == 0)
        {
            if (!rest.Known.IsDimensionless)
            {
                throw new DimensionalAnalysisException(message());
            }

            return;
        }
        // solve for one symbol and put the result into the others
        var (symbol, power) = rest.Open.First();
        rest.Open.Remove(symbol);
        var value = rest.Power(-1 / power);
        foreach (var s in _solved.Keys.ToList())
        {
            if (_solved[s].Open.Remove(symbol, out var k))
            {
                _solved[s] = _solved[s].Times(value, k);
            }
        }

        _solved[symbol] = value;
    }

    private string Text(Form form) => Resolve(form) is not { Open.Count: 0 } f ? "[?]" : f.Known.IsDimensionless ? "[number]" : $"[{PhysicalUnit.SI(f.Known)}]";
}
