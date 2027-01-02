#nullable enable

using System.Runtime.CompilerServices;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Units.Solving;

/// <summary>
/// What is known when solving with units: the value of a variable with its unit (<c>v.Is(72.KilometersPerHour())</c>), a plain number
/// (<c>n.Is(3)</c>) or a condition (<c>t &gt; 0</c>). All three convert implicitly.
/// </summary>
public readonly record struct Given
{
    internal Symbol? Symbol { get; private init; }

    internal Quantity? Value { get; private init; }

    internal Condition? Condition { get; private init; }

    /// <summary>The variable has this value.</summary>
    public static Given Of(Expression variable, Quantity value) => variable is VariableExpression v
        ? new Given { Symbol = v.Symbol, Value = value }
        : throw new InvalidOperationException($"Only variables can have a value, not '{variable}'.");

    /// <summary>A condition that the solution must satisfy.</summary>
    public static implicit operator Given(Condition condition) => new() { Condition = condition };

    /// <summary>A value without a unit.</summary>
    public static implicit operator Given(Binding binding) => new() { Symbol = binding.Symbol ?? new VariableExpression(binding.Name).Symbol, Value = new(binding.Value, PhysicalUnit.One) };
}

/// <summary>
/// Units for variables and expressions: <c>scope.Variable(out var t, PhysicalUnit.Second)</c> declares the unit of a variable, and
/// <c>v.Is(72.KilometersPerHour())</c> gives a value with a unit to the solver (<see cref="UnitSolver"/>).
/// </summary>
public static class VariableUnits
{
    extension(SymbolScope scope)
    {
        /// <summary>
        /// Creates a variable that carries a unit and is named after the C# variable: <c>scope.Variable(out var t, PhysicalUnit.Second)</c>.
        /// A domain holds for the number in this unit: with <c>PhysicalUnit.Parse("min")</c> and <c>Domain.Integers</c> the values are whole minutes.
        /// </summary>
        public VariableExpression Variable(out VariableExpression variable, PhysicalUnit unit, Domain? domain = null,
            [CallerArgumentExpression(nameof(variable))] string? declaration = null)
        {
            scope.Variable(out variable, domain, declaration);
            DeclaredUnits.Declare(variable.Symbol, unit);
            return variable;
        }
    }

    extension(Expression expression)
    {
        /// <summary>Gives this variable a value with a unit: <c>v.Is(72.KilometersPerHour())</c>.</summary>
        public Given Is(IQuantityConvertible value) => Given.Of(expression, value.ToQuantity());

        /// <summary>
        /// The value with its unit: <c>(m * v * v / 2).Evaluate(m.Is(2.Kilograms()), v.Is(3.MetersPerSecond()))</c> is 9 J. The same holds for a
        /// derivative: <c>s.Differentiate(t).Evaluate(...)</c>. Irrational results have the default number
        /// of correct digits whatever their size: an error below $10^{-30}$ and below $10^{-30}$ times the value.
        /// </summary>
        /// <exception cref="DimensionalAnalysisException">The units do not fit together.</exception>
        public Quantity Evaluate(params Given[] given)
        {
            if (given.Any(g => g.Condition is not null))
            {
                throw new ArgumentException("A value needs no conditions.", nameof(given));
            }

            var values = UnitSolver.Values(given);
            if (expression.GetSymbols().FirstOrDefault(s => !values.ContainsKey(s)) is { } open)
            {
                throw new ArgumentException($"{open} has no value.", nameof(given));
            }

            var dimensions = new UnitInference(values).DimensionsOf(expression)!.Value;
            return Quantity.FromSI(UnitSolver.Value(UnitSolver.Insert(expression, values)), dimensions);
        }

        /// <summary>The declared unit of this variable, or <c>null</c>.</summary>
        public PhysicalUnit? DeclaredUnit => expression is VariableExpression v ? DeclaredUnits.Of(v.Symbol) : null;

        /// <summary>
        /// The dimension of this expression from the declared units of its variables, or <c>null</c> if they leave it open.
        /// </summary>
        /// <exception cref="DimensionalAnalysisException">The units do not fit together, for example a length plus a time.</exception>
        public Dimensions? InferDimensions() => new UnitInference(new Dictionary<Symbol, Quantity>()).DimensionsOf(expression);
    }
}

/// <summary>
/// The common solver with units: <c>Solver.Solve(v * t - s, t, v.Is(72.KilometersPerHour()), s.Is(36.Kilometers()))</c> gives
/// $t = 1800\ \mathrm{s}$. Units that do not fit together are an error before anything is computed. The unit of an unknown is
/// the declared one; without a declaration it follows from the equations.
/// </summary>
public static class UnitSolver
{
    extension(Solver)
    {
        /// <summary>Solves the equation <c>zero = 0</c>; <paramref name="given"/> holds values with units and conditions.</summary>
        /// <exception cref="DimensionalAnalysisException">The units do not fit together, or the unit of an unknown stays open.</exception>
        public static QuantitySolution Solve(Expression zero, VariableList unknowns, params Given[] given)
            => Run([zero], null, false, unknowns, given);

        /// <summary>Solves several equations: <c>Solver.Solve([(s, v * t)], [t], v.Is(...), s.Is(...))</c>.</summary>
        /// <exception cref="DimensionalAnalysisException">The units do not fit together, or the unit of an unknown stays open.</exception>
        public static QuantitySolution Solve((Expression Left, Expression Right)[] equations, VariableList unknowns, params Given[] given)
            => Run([.. equations.Select(e => e.Left - e.Right)], null, false, unknowns, given);

        /// <summary>Finds the smallest value of an expression with units.</summary>
        /// <exception cref="DimensionalAnalysisException">The units do not fit together, or the unit of an unknown stays open.</exception>
        public static QuantitySolution Minimize(Expression objective, VariableList unknowns, params Given[] given)
            => Run([], objective, false, unknowns, given);

        /// <summary>Finds the largest value of an expression with units.</summary>
        /// <exception cref="DimensionalAnalysisException">The units do not fit together, or the unit of an unknown stays open.</exception>
        public static QuantitySolution Maximize(Expression objective, VariableList unknowns, params Given[] given)
            => Run([], objective, true, unknowns, given);
    }

    /// <summary>The given values by symbol, checked against declared units and domains.</summary>
    internal static Dictionary<Symbol, Quantity> Values(Given[] given)
    {
        var values = new Dictionary<Symbol, Quantity>();
        foreach (var g in given)
        {
            if (g.Symbol is not { } symbol)
            {
                continue;
            }

            if (DeclaredUnits.Of(symbol) is { IsAffine: true } scale && g.Value!.Dimensions.IsDimensionless)
            {
                throw OffsetTemperatures.Error($"{symbol} is declared in {scale}, so it cannot be {g.Value}");
            }

            if (DeclaredUnits.Of(symbol) is { } declared && declared.Dimensions != g.Value!.Dimensions)
            {
                throw new DimensionalAnalysisException($"{symbol} is declared in {declared}, so it cannot be {g.Value}.");
            }
            // the domain holds for the number in the declared unit: whole minutes, not whole seconds
            _ = Binding.Checked(new VariableExpression(symbol), g.Value!.ConvertTo(DeclaredUnits.Of(symbol) ?? PhysicalUnit.SI(g.Value.Dimensions)).Value);
            if (!values.TryAdd(symbol, g.Value!))
            {
                throw new ArgumentException($"{symbol} has two values.", nameof(given));
            }
        }
        return values;
    }

    /// <summary>Puts the SI values in, exactly: 30° becomes $\pi/6$.</summary>
    internal static Expression Insert(Expression e, Dictionary<Symbol, Quantity> values)
    {
        foreach (var (symbol, q) in values)
        {
            var number = q.IsApproximate ? ConstantExpression.Approximately(q.Value, q.ApproximateDigits) : Expression.Constant(q.Value);
            e = e.Substitute(new VariableExpression(symbol), SIValue(number, q.Unit));
        }

        return e;
    }

    private static QuantitySolution Run(Expression[] equations, Expression? objective, bool maximum, VariableList unknowns, Given[] given)
    {
        var values = Values(given);
        foreach (var x in unknowns)
        {
            if (values.ContainsKey(x.Symbol))
            {
                throw new ArgumentException($"{x} is an unknown and has a value.", nameof(given));
            }
        }

        var conditions = given.Where(g => g.Condition is not null).Select(g => g.Condition!).ToArray();
        OffsetTemperatures.Require(equations, conditions, values);
        var inference = new UnitInference(values);
        foreach (var e in equations)
        {
            inference.Equation(e);
        }

        foreach (var c in conditions)
        {
            inference.Condition(c);
        }

        Dimensions? goal = objective is null ? null : inference.DimensionsOf(objective);

        var units = new Dictionary<Symbol, PhysicalUnit>();
        foreach (var x in unknowns)
        {
            units[x.Symbol] = DeclaredUnits.Of(x.Symbol) ?? (inference.Of(x.Symbol) is { } d ? PhysicalUnit.SI(d)
                : throw new DimensionalAnalysisException($"The unit of {x} does not follow from the equations: declare it with scope.Variable(out var {x}, unit)."));
        }

        var captured = Steps.Capture(() =>
        {
            foreach (var (symbol, q) in values)
            {
                if (!q.Dimensions.IsDimensionless)
                {
                    Steps.Add($"{symbol} = {q}" + (q.Unit.Symbol == PhysicalUnit.SI(q.Dimensions).Symbol ? "" : $" = {q.ToSI()}"), rule: "SI units");
                }
            }

            foreach (var x in unknowns)
            {
                Steps.Add($"{x} has the unit {units[x.Symbol]}", rule: "units");
            }

            var problem = new Problem().Find(unknowns);
            foreach (var e in equations)
            {
                problem.Equation(ToNumbers(e));
            }

            foreach (var c in conditions)
            {
                Solver.Add(problem, ToNumeric(c));
            }

            if (objective is not null)
            {
                _ = maximum ? problem.Maximize(ToNumbers(objective)) : problem.Minimize(ToNumbers(objective));
            }
            // only numbers are left: SI values, and the unknowns in their own unit. The units are already checked
            var solution = problem.SolveUnchecked();
            foreach (var step in solution.Steps)
            {
                Steps.Add(step);
            }

            return solution;
        });
        return new(captured.Value, units, goal) { Steps = captured.Steps };

        Expression ToNumbers(Expression e)
        {
            e = Insert(e, values);
            foreach (var x in unknowns)
            {
                if (units[x.Symbol] is var unit && (unit.Factor != 1 || unit.PiPower != 0 || unit.IsAffine))
                {
                    e = e.Substitute(x, SIValue(x, unit));
                }
            }

            return e;
        }

        Condition ToNumeric(Condition condition) => condition switch
        {
            Condition.Relation r => new Condition.Relation(ToNumbers(r.Left), r.Kind, ToNumbers(r.Right)),
            Condition.Conjunction c => new Condition.Conjunction(ToNumeric(c.Left), ToNumeric(c.Right)),
            Condition.Disjunction d => new Condition.Disjunction(ToNumeric(d.Left), ToNumeric(d.Right)),
            Condition.Negation n => new Condition.Negation(ToNumeric(n.Operand)),
            _ => condition,
        };
    }

    // The number of a quantity: accurate relative to its size, so the digits do not depend on the unit it is expressed in.
    internal static Rational Value(Expression e) => BallEvaluator.EvaluateRelative(e, EvaluationContext.Empty);

    private static Expression SIValue(Expression number, PhysicalUnit unit) => ((number + unit.Offset) * unit.FactorExpression).Simplify();
}

/// <summary>A solution with units: <c>solution[t]</c> is the value of $t$ as a <see cref="Quantity"/>.</summary>
public sealed class QuantitySolution
{
    private readonly IReadOnlyDictionary<Symbol, PhysicalUnit> _units;
    private readonly Dimensions? _goal;

    internal QuantitySolution(ProblemSolution numbers, IReadOnlyDictionary<Symbol, PhysicalUnit> units, Dimensions? goal)
        => (Numbers, _units, _goal) = (numbers, units, goal);

    /// <summary>The solution as numbers without units: every unknown in its declared unit or in SI units, an optimum in SI units.</summary>
    public ProblemSolution Numbers { get; }

    /// <summary>Whether all solutions are known (see <see cref="SolutionStatus"/>).</summary>
    public SolutionStatus Status => Numbers.Status;

    /// <summary>The worked solution, starting with the conversion to SI units.</summary>
    public Derivation Steps { get; init; } = new();

    /// <summary>The value of an unknown, in its declared unit or in SI units. There must be exactly one solution.</summary>
    /// <exception cref="InvalidOperationException">There is no solution or more than one: use <see cref="All"/>.</exception>
    public Quantity this[VariableExpression unknown] => All(unknown) is [var one] ? one
        : throw new InvalidOperationException($"There are {Numbers.Points.Length} solutions: use All({unknown}).");

    /// <summary>The values of an unknown in all solutions.</summary>
    /// <exception cref="InvalidOperationException">A solution contains letters, for example the number of periods $k$: use <see cref="Exact"/> or add conditions.</exception>
    public IReadOnlyList<Quantity> All(VariableExpression unknown)
        => Numbers.Points.FirstOrDefault(p => p[unknown].GetSymbols().Count > 0) is { } open
            ? throw new InvalidOperationException($"{unknown} = {open[unknown]} contains letters: use Exact({unknown}) or add conditions.")
            : [.. Numbers.Points.Select(p => new Quantity(UnitSolver.Value(p[unknown]), UnitOf(unknown)))];

    /// <summary>
    /// The exact values of an unknown in its declared unit or in SI units, for example $\sqrt 2\ \mathrm{m}$. Letters without a value stand for
    /// numbers in SI units.
    /// </summary>
    public IReadOnlyList<Quantity<Expression>> Exact(VariableExpression unknown)
        => [.. Numbers.Points.Select(p => new Quantity<Expression>(p[unknown], UnitOf(unknown)))];

    /// <summary>The smallest or largest value, in SI units; <c>null</c> without an objective or without an optimum.</summary>
    public Quantity? Value => Numbers.Value is { } v && _goal is { } d ? Quantity.FromSI(UnitSolver.Value(v), d) : null;

    private PhysicalUnit UnitOf(VariableExpression unknown) => _units.TryGetValue(unknown.Symbol, out var unit) ? unit
        : throw new ArgumentException($"{unknown} is not an unknown of the problem.", nameof(unknown));

    /// <inheritdoc/>
    public override string ToString()
    {
        if (Numbers.Points.IsEmpty)
        {
            return Numbers.ToString();
        }

        var points = Numbers.Points.Select((_, i) => string.Join(", ", Numbers.Unknowns.Select(x => Text(x, i))));
        return string.Join("; ", points) + (Value is { } v ? $" with the value {Short(v)}" : "")
            + (Status == SolutionStatus.Partial ? " (others may exist)" : "");
    }

    private string Text(VariableExpression x, int point)
    {
        var exact = Exact(x)[point];
        return exact.Value.GetSymbols().Count > 0 ? $"{x} = {exact}" : $"{x} {(exact.Value.Simplify() is ConstantExpression ? "=" : "≈")} {Short(All(x)[point])}";
    }

    // long fractions as decimals
    private static string Short(Quantity q)
        => q.Value.ToString().Length <= 12 ? q.ToString() : $"{q.Value.ToDouble().ToString("G6", System.Globalization.CultureInfo.InvariantCulture)} {q.Unit}";
}
