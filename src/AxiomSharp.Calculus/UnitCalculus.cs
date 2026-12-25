#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Solving;

namespace AxiomSharp.Calculus;

/// <summary>
/// Integrals and differential equations with units: <c>v.Integrate(t, 0.Seconds(), 2.Seconds(), g.Is(...))</c> is a length, and
/// <c>Solver.Differential((t, y, dy, d2y) => m * d2y + k * y).For(m.Is(2.Kilograms()), k.Is(...)).At(0.Seconds(), 10.Centimeters(), ...)</c>
/// is a motion whose values carry units.
/// </summary>
public static class UnitCalculus
{
    extension(Expression f)
    {
        /// <summary>
        /// The definite integral with units; the result has the unit of $f$ times the unit of the variable.
        /// </summary>
        /// <exception cref="DimensionalAnalysisException">The units do not fit together.</exception>
        public Quantity Integrate(VariableExpression variable, IQuantityConvertible lower, IQuantityConvertible upper, params Given[] given)
        {
            var (a, b) = (lower.ToQuantity(), upper.ToQuantity());
            _ = UnitSolver.Values([Given.Of(variable, a)]);                     // the declared unit of the variable
            _ = UnitSolver.Values([Given.Of(variable, b)]);
            if (a.Dimensions != b.Dimensions)
            {
                throw new DimensionalAnalysisException($"The limits {a} and {b} have different dimensions.");
            }

            var values = UnitSolver.Values(given);
            if (values.ContainsKey(variable.Symbol))
            {
                throw new ArgumentException($"{variable} is the variable of integration.", nameof(given));
            }

            if (f.GetSymbols().FirstOrDefault(s => s != variable.Symbol && !values.ContainsKey(s)) is { } open)
            {
                throw new ArgumentException($"{open} has no value.", nameof(given));
            }

            var all = new Dictionary<Symbol, Quantity>(values) { [variable.Symbol] = a };
            var dimensions = new UnitInference(all).DimensionsOf(f)!.Value * a.Dimensions;
            var integral = UnitSolver.Insert(f, values).Integrate(variable, Number(a), Number(b));
            return Quantity.FromSI(integral.Evaluate(), dimensions);
        }
    }

    extension(DifferentialSolution solution)
    {
        /// <summary>
        /// The solution for parameters with units: <c>.For(m.Is(2.Kilograms()), k.Is(Quantity.Parse("8 N/m")))</c>.
        /// </summary>
        /// <exception cref="DimensionalAnalysisException">The units do not fit together.</exception>
        public QuantityDifferentialSolution For(params Given[] given)
        {
            if (given.Any(g => g.Condition is not null))
            {
                throw new ArgumentException("Parameters need values, not conditions.", nameof(given));
            }

            var values = UnitSolver.Values(given);
            var inference = Infer(solution.Equation, solution.X, solution.Y, values);
            var numbers = solution.For([.. values.Select(v => new Binding(v.Key.ToString(), v.Value.SIValue, v.Key))]);
            return new(numbers, solution.Equation, values) { Argument = inference.Of(solution.X.Symbol), Result = inference.Of(solution.Y[0].Symbol) };
        }

        /// <summary>The solution with initial values that have units: $x_0$, then $y(x_0), y'(x_0), \dots$</summary>
        /// <exception cref="DimensionalAnalysisException">The units do not fit together.</exception>
        public QuantityDifferentialSolution At(IQuantityConvertible x0, params IQuantityConvertible[] values)
            => new QuantityDifferentialSolution(solution, solution.Equation, []).At(x0, values);
    }

    internal static Expression Number(Quantity q) => UnitSolver.Insert(Marker, new() { [Marker.Symbol] = q });

    private static readonly VariableExpression Marker = new(Symbol.Unnamed());

    /// <summary>Checks an equation whose letters have declared units; the unit of $y^{(k)}$ is that of $y / x^k$.</summary>
    internal static void Check(Expression equation, VariableExpression x, IReadOnlyList<VariableExpression> y)
    {
        if (equation.GetSymbols().Any(s => new VariableExpression(s).DeclaredUnit is not null))
        {
            Infer(equation, x, y, []);
        }
    }

    /// <summary>Checks the system $u_i' = f_i$: $f_i$ has the unit of $u_i / t$.</summary>
    internal static void Check(VariableExpression t, IReadOnlyList<VariableExpression> u, IReadOnlyList<Expression> f)
    {
        if (!f.SelectMany(e => e.GetSymbols()).Any(s => new VariableExpression(s).DeclaredUnit is not null))
        {
            return;
        }

        var inference = new UnitInference(new Dictionary<Symbol, Quantity>());
        for (int i = 0; i < u.Count; i++)
        {
            inference.Equation(u[i] - f[i] * t);
        }
    }

    internal static UnitInference Infer(Expression equation, VariableExpression x, IReadOnlyList<VariableExpression> y, Dictionary<Symbol, Quantity> values)
    {
        var inference = new UnitInference(values);
        for (int k = 1; k < y.Count; k++)
        {
            inference.Equation(y[k] * Expression.Pow(x, k) - y[0]);
        }

        inference.Equation(equation);
        return inference;
    }
}

/// <summary>The solution of a differential equation whose values have units (see <see cref="UnitCalculus"/>).</summary>
public sealed class QuantityDifferentialSolution
{
    private readonly Expression _equation;                       // with the letters, for the check of the units
    private readonly Dictionary<Symbol, Quantity> _values;
    private PhysicalUnit? _unit;

    internal QuantityDifferentialSolution(DifferentialSolution numbers, Expression equation, Dictionary<Symbol, Quantity> values)
        => (Numbers, _equation, _values) = (numbers, equation, values);

    /// <summary>The solution as a function of numbers: argument and value in SI units.</summary>
    public DifferentialSolution Numbers { get; }

    /// <summary>The dimension of the argument, or <c>null</c> while the equation leaves it open.</summary>
    public Dimensions? Argument { get; internal init; }

    /// <summary>The dimension of the function, or <c>null</c> while the equation leaves it open (a linear equation does until the initial values are given).</summary>
    public Dimensions? Result { get; internal init; }

    /// <summary>The solution with initial values: $x_0$, then $y(x_0), y'(x_0), \dots$ Results come in the unit of $y(x_0)$; typed quantities such as <c>10.Centimeters()</c> count as SI values.</summary>
    /// <exception cref="DimensionalAnalysisException">The units do not fit to the equation or to each other.</exception>
    public QuantityDifferentialSolution At(IQuantityConvertible x0, params IQuantityConvertible[] values)
    {
        if (values.Length != Numbers.Order)
        {
            throw new ArgumentException($"An equation of order {Numbers.Order} needs {Numbers.Order} initial value(s).", nameof(values));
        }

        var (start, y) = (x0.ToQuantity(), values.Select(v => v.ToQuantity()).ToArray());
        var all = new Dictionary<Symbol, Quantity>(_values) { [Numbers.X.Symbol] = start };
        for (int k = 0; k < y.Length; k++)
        {
            all[Numbers.Y[k].Symbol] = y[k];
        }

        UnitCalculus.Infer(_equation, Numbers.X, Numbers.Y, all);
        return new(Numbers.At(UnitCalculus.Number(start), [.. y.Select(UnitCalculus.Number)]), _equation, _values)
        {
            Argument = start.Dimensions,
            Result = y[0].Dimensions,
            _unit = y[0].Unit,
        };
    }

    /// <summary>
    /// The value $y(x)$ with its unit; its SI value has an absolute error below $10^{-d}$, $d$ = <paramref name="digits"/>
    /// (see <see cref="DifferentialSolution.ValueAt(Rational, int)"/>).
    /// </summary>
    /// <exception cref="DimensionalAnalysisException"><paramref name="x"/> has another dimension than the argument.</exception>
    /// <exception cref="InvalidOperationException">Initial values or parameters are missing, or the accuracy cannot be confirmed.</exception>
    public Quantity ValueAt(IQuantityConvertible x, int digits = RationalMath.DefaultDigits)
    {
        var at = x.ToQuantity();
        if (Argument is not { } argument || Result is not { } result || _unit is null)
        {
            throw new InvalidOperationException("Give initial values with At(...) first.");
        }

        if (at.Dimensions != argument)
        {
            throw new DimensionalAnalysisException($"The argument has the unit {PhysicalUnit.SI(argument)}, not {at.Unit}.");
        }

        return Quantity.FromSI(Numbers.ValueAt(at.SIValue, digits), result).ConvertTo(_unit);
    }

    /// <inheritdoc/>
    public override string ToString() => Numbers + (Result is { } y && Argument is { } x ? $" (x in {PhysicalUnit.SI(x)}, y in {PhysicalUnit.SI(y)})" : "");
}
