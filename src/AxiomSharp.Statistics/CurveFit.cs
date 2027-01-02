using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Solving;

namespace AxiomSharp.Statistics;

/// <summary>How a fit ended.</summary>
public enum FitStatus
{
    /// <summary>Not a status.</summary>
    Unspecified,

    /// <summary>A minimum of the sum of squares. For a model that is linear in its parameters it is the global one.</summary>
    Converged,

    /// <summary>The minimum within the bounds has at least one parameter on a bound.</summary>
    AtBound,

    /// <summary>The data do not determine every parameter (the Jacobian is singular).</summary>
    NotIdentifiable,

    /// <summary>The iteration could not reduce the sum of squares further and did not reach a minimum.</summary>
    NoProgress,

    /// <summary>As many parameters as points: the curve goes through them and no degree of freedom is left to judge it.</summary>
    ExactlyDetermined,
}

/// <summary>
/// The data of a fit: points $(x_i, y_i)$, optionally with the standard uncertainty $\sigma_i$ of every $y_i$, which weighs the
/// point with $1/\sigma_i^2$. Quantities keep their units, plain numbers have none (or mean the coherent SI unit of a declared variable).
/// </summary>
public sealed class FitData
{
    private FitData(ImmutableArray<Rational> x, ImmutableArray<Rational> y, ImmutableArray<Rational> sigma, Dimensions? xDimensions, Dimensions? yDimensions)
        => (X, Y, Uncertainties, XDimensions, YDimensions) = (x, y, sigma, xDimensions, yDimensions);

    /// <summary>The $x_i$ in coherent SI units.</summary>
    public ImmutableArray<Rational> X { get; }

    /// <summary>The $y_i$ in coherent SI units.</summary>
    public ImmutableArray<Rational> Y { get; }

    /// <summary>The $\sigma_i$ in coherent SI units; empty without uncertainties.</summary>
    public ImmutableArray<Rational> Uncertainties { get; }

    // null: plain numbers
    internal Dimensions? XDimensions { get; }

    internal Dimensions? YDimensions { get; }

    /// <summary>Number of points.</summary>
    public int Count => X.Length;

    /// <summary>Points without units.</summary>
    public static FitData Of(ReadOnlySpan<Rational> x, ReadOnlySpan<Rational> y) => Create([.. x], [.. y], [], null, null);

    /// <summary>Points without units, each $y_i$ with its standard uncertainty.</summary>
    public static FitData Of(ReadOnlySpan<Rational> x, ReadOnlySpan<Rational> y, ReadOnlySpan<Rational> uncertainties)
        => Create([.. x], [.. y], Checked([.. uncertainties], y.Length), null, null);

    /// <summary>Points with units.</summary>
    public static FitData Of<TX, TY>(ReadOnlySpan<TX> x, ReadOnlySpan<TY> y)
        where TX : IQuantityConvertible
        where TY : IQuantityConvertible
    {
        var (xs, xd) = Column(x, "x");
        var (ys, yd) = Column(y, "y");
        return Create(xs, ys, [], xd, yd);
    }

    /// <summary>Points with units and one standard uncertainty for all $y_i$.</summary>
    public static FitData Of<TX, TY>(ReadOnlySpan<TX> x, ReadOnlySpan<TY> y, IQuantityConvertible uncertainty)
        where TX : IQuantityConvertible
        where TY : IQuantityConvertible
    {
        ArgumentNullException.ThrowIfNull(uncertainty);
        var each = new IQuantityConvertible[y.Length];
        Array.Fill(each, uncertainty);
        return Of<TX, TY, IQuantityConvertible>(x, y, each);
    }

    /// <summary>Points with units, each $y_i$ with its standard uncertainty.</summary>
    public static FitData Of<TX, TY, TUncertainty>(ReadOnlySpan<TX> x, ReadOnlySpan<TY> y, ReadOnlySpan<TUncertainty> uncertainties)
        where TX : IQuantityConvertible
        where TY : IQuantityConvertible
        where TUncertainty : IQuantityConvertible
    {
        var (xs, xd) = Column(x, "x");
        var (ys, yd) = Column(y, "y");
        var sigma = ImmutableArray.CreateBuilder<Rational>(uncertainties.Length);
        foreach (var u in uncertainties)
        {
            var q = u.ToQuantity();
            if (q.Dimensions != yd)
            {
                throw new DimensionalAnalysisException($"The uncertainty {q} is not of the dimension of the y values.");
            }

            sigma.Add(Measured.Number(AxiomSharp.Units.Quantities.SiReading.Of(q with { Unit = q.Unit with { Offset = Rational.Zero } })));
        }

        return Create(xs, ys, Checked(sigma.MoveToImmutable(), y.Length), xd, yd);
    }

    /// <summary>Points whose $y_i$ are measured values; their uncertainties weigh the points (their correlations are not used).</summary>
    public static FitData Of(ReadOnlySpan<Rational> x, ReadOnlySpan<Measured> y)
    {
        var (ys, sigma, yd) = Column(y);
        return Create([.. x], ys, sigma, null, yd.IsDimensionless ? null : yd);
    }

    /// <summary>Points with units whose $y_i$ are measured values.</summary>
    public static FitData Of<TX>(ReadOnlySpan<TX> x, ReadOnlySpan<Measured> y) where TX : IQuantityConvertible
    {
        var (xs, xd) = Column(x, "x");
        var (ys, sigma, yd) = Column(y);
        return Create(xs, ys, sigma, xd, yd);
    }

    private static FitData Create(ImmutableArray<Rational> x, ImmutableArray<Rational> y, ImmutableArray<Rational> sigma, Dimensions? xd, Dimensions? yd)
    {
        if (x.Length != y.Length)
        {
            throw new ArgumentException($"{x.Length} x values and {y.Length} y values.", nameof(y));
        }

        return x.Length > 0 ? new(x, y, sigma, xd, yd) : throw new ArgumentException("A fit needs data.", nameof(x));
    }

    private static ImmutableArray<Rational> Checked(ImmutableArray<Rational> sigma, int count)
    {
        if (sigma.Length != count)
        {
            throw new ArgumentException($"{sigma.Length} uncertainties for {count} points.", "uncertainties");
        }

        foreach (var s in sigma)
        {
            if (s <= Rational.Zero)
            {
                throw new ArgumentOutOfRangeException("uncertainties", $"The uncertainty of a point must be positive, not {s}.");
            }
        }

        return sigma;
    }

    private static (ImmutableArray<Rational>, Dimensions) Column<T>(ReadOnlySpan<T> values, string name) where T : IQuantityConvertible
    {
        var result = ImmutableArray.CreateBuilder<Rational>(values.Length);
        Dimensions? dimensions = null;
        foreach (var value in values)
        {
            var q = value.ToQuantity();
            if (dimensions is { } d && d != q.Dimensions)
            {
                throw new DimensionalAnalysisException($"The {name} value {q} is not of the dimension of the first.");
            }

            dimensions = q.Dimensions;
            result.Add(Measured.Number(AxiomSharp.Units.Quantities.SiReading.Of(q)));
        }

        return (result.MoveToImmutable(), dimensions ?? Dimensions.Dimensionless);
    }

    private static (ImmutableArray<Rational>, ImmutableArray<Rational>, Dimensions) Column(ReadOnlySpan<Measured> values)
    {
        var y = ImmutableArray.CreateBuilder<Rational>(values.Length);
        var sigma = ImmutableArray.CreateBuilder<Rational>(values.Length);
        Dimensions? dimensions = null;
        foreach (var m in values)
        {
            ArgumentNullException.ThrowIfNull(m, nameof(values));
            if (dimensions is { } d && d != m.Unit.Dimensions)
            {
                throw new DimensionalAnalysisException($"The y value {m} is not of the dimension of the first.");
            }

            dimensions = m.Unit.Dimensions;
            y.Add(Measured.Number(m.Value));
            sigma.Add(StatSteps.Sqrt(Measured.Number(m.Variance), 30));
        }

        return (y.MoveToImmutable(), Checked(sigma.MoveToImmutable(), values.Length), dimensions ?? Dimensions.Dimensionless);
    }
}

/// <summary>A start value or bound of a parameter: a quantity or a plain number in the coherent SI unit of the parameter.</summary>
internal readonly record struct FitValue(Rational Number, Dimensions? Dimensions)
{
    public static FitValue Of(IQuantityConvertible value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var q = value.ToQuantity();
        return new(Measured.Number(AxiomSharp.Units.Quantities.SiReading.Of(q)), q.Dimensions);
    }
}

/// <summary>
/// A parameter of a fit, with an optional start value and bounds: <c>[a, k.Starting(0.5m).Within(0, 2)]</c>. A variable alone is a
/// parameter without either.
/// </summary>
public sealed record FitParameter
{
    private FitParameter(VariableExpression variable) => Variable = variable ?? throw new ArgumentNullException(nameof(variable));

    /// <summary>The variable of the model.</summary>
    public VariableExpression Variable { get; }

    internal FitValue? Start { get; private init; }

    internal FitValue? Lower { get; private init; }

    internal FitValue? Upper { get; private init; }

    /// <summary>The variable as a parameter.</summary>
    public static implicit operator FitParameter(VariableExpression variable) => new(variable);

    /// <summary>The iteration starts at this value.</summary>
    public FitParameter Starting(Rational value) => this with { Start = new FitValue(value, null) };

    /// <summary>The iteration starts at this quantity.</summary>
    public FitParameter Starting(IQuantityConvertible value) => this with { Start = FitValue.Of(value) };

    /// <summary>The parameter stays within these bounds.</summary>
    public FitParameter Within(Rational lower, Rational upper) => Bounded(new(lower, null), new(upper, null));

    /// <summary>The parameter stays within these quantities.</summary>
    public FitParameter Within(IQuantityConvertible lower, IQuantityConvertible upper) => Bounded(FitValue.Of(lower), FitValue.Of(upper));

    /// <summary>The parameter is at least this.</summary>
    public FitParameter AtLeast(Rational lower) => Bounded(new(lower, null), Upper);

    /// <summary>The parameter is at least this.</summary>
    public FitParameter AtLeast(IQuantityConvertible lower) => Bounded(FitValue.Of(lower), Upper);

    /// <summary>The parameter is at most this.</summary>
    public FitParameter AtMost(Rational upper) => Bounded(Lower, new(upper, null));

    /// <summary>The parameter is at most this.</summary>
    public FitParameter AtMost(IQuantityConvertible upper) => Bounded(Lower, FitValue.Of(upper));

    private FitParameter Bounded(FitValue? lower, FitValue? upper)
        => lower is { } lo && upper is { } hi && lo.Number >= hi.Number
            ? throw new ArgumentException($"The bounds of {Variable} are empty: {lo.Number} to {hi.Number}.")
            : this with { Lower = lower, Upper = upper };
}

/// <summary>Start values and bounds for fit parameters.</summary>
public static class FitParameters
{
    extension(VariableExpression variable)
    {
        /// <summary>The variable as a fit parameter with a start value.</summary>
        public FitParameter Starting(Rational value) => ((FitParameter)variable).Starting(value);

        /// <summary>The variable as a fit parameter with a start value.</summary>
        public FitParameter Starting(IQuantityConvertible value) => ((FitParameter)variable).Starting(value);

        /// <summary>The variable as a bounded fit parameter.</summary>
        public FitParameter Within(Rational lower, Rational upper) => ((FitParameter)variable).Within(lower, upper);

        /// <summary>The variable as a bounded fit parameter.</summary>
        public FitParameter Within(IQuantityConvertible lower, IQuantityConvertible upper) => ((FitParameter)variable).Within(lower, upper);

        /// <summary>The variable as a fit parameter with a lower bound.</summary>
        public FitParameter AtLeast(Rational lower) => ((FitParameter)variable).AtLeast(lower);

        /// <summary>The variable as a fit parameter with an upper bound.</summary>
        public FitParameter AtMost(Rational upper) => ((FitParameter)variable).AtMost(upper);
    }
}

/// <summary>
/// Least-squares fitting of a curve $y=f(x;p_1,\dots,p_m)$ to data.
/// </summary>
/// <remarks>
/// <para>
/// The sum $\chi^2=\sum_i\left((y_i-f(x_i))/\sigma_i\right)^2$ is minimised ($\sigma_i=1$ without uncertainties). A model that is
/// linear in its parameters, $f=f_0(x)+\sum_j p_j g_j(x)$, is recognised from its derivatives and solved by the normal equations
/// $G^{\mathsf T}WG\,p=G^{\mathsf T}W(y-f_0)$ in exact arithmetic: exact data and rational $g_j(x_i)$ give exact parameters, and the
/// minimum is global. Other models are solved by the method of Levenberg and Marquardt in floating point with the symbolic
/// Jacobian: the result is a local minimum, which need not be the global one.
/// </para>
/// <para>
/// The covariance of the parameters is $(J^{\mathsf T}WJ)^{-1}$ with the Jacobian $J$ at the minimum. Without uncertainties of the
/// data it is multiplied with the estimate $s^2=SS_E/(n-m)$ and the parameters have $n-m$ degrees of freedom.
/// </para>
/// </remarks>
public static partial class CurveFit
{
    /// <summary>
    /// <c>CurveFit.Of(a * Fn.Exp(-k * t), t, [a, k], data)</c>. Units of data and parameters are checked before anything is computed.
    /// Start values may be left out for models linear in the parameters and for $a\,e^{kx}$, $a\,x^{b}$ and $a\,x/(b+x)$.
    /// </summary>
    /// <exception cref="ArgumentException">The model does not match the parameters, or a needed start value is missing.</exception>
    /// <exception cref="DimensionalAnalysisException">The units do not fit together.</exception>
    public static CurveFitResult Of(Expression model, VariableExpression x, ReadOnlySpan<FitParameter> parameters, FitData data)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(data);
        if (parameters.IsEmpty)
        {
            throw new ArgumentException("A fit needs at least one parameter.", nameof(parameters));
        }

        var list = parameters.ToArray();
        var symbols = new HashSet<Symbol> { x.Symbol };
        var occurring = model.GetSymbols().ToHashSet();
        foreach (var p in list)
        {
            ArgumentNullException.ThrowIfNull(p, nameof(parameters));
            if (!symbols.Add(p.Variable.Symbol))
            {
                throw new ArgumentException($"{p.Variable} is listed twice or is the x of the model.", nameof(parameters));
            }

            if (!occurring.Contains(p.Variable.Symbol))
            {
                throw new ArgumentException($"The parameter {p.Variable} does not occur in {model}.", nameof(parameters));
            }
        }

        if (occurring.FirstOrDefault(s => !symbols.Contains(s)) is { } open)
        {
            throw new ArgumentException($"{open} in the model is neither x nor a parameter.", nameof(model));
        }

        var (xDimensions, yDimensions, units) = Units(model, x, list, data);
        using var section = Steps.Section("Least-squares curve fit");
        var problem = new FitProblem(model, x, list, data);
        var solution = problem.Linear() ?? problem.Nonlinear();
        return new CurveFitResult(problem, solution, xDimensions, yDimensions, units);
    }

    // the dimensions of x, y and of every parameter, checked against the declared units and the given values
    private static (Dimensions X, Dimensions Y, ImmutableArray<PhysicalUnit>) Units(Expression model, VariableExpression x, FitParameter[] parameters, FitData data)
    {
        var values = new Dictionary<Symbol, Quantity>();
        void Known(Symbol symbol, Dimensions d, string what)
        {
            if (DeclaredUnits.Of(symbol) is { } declared && declared.Dimensions != d)
            {
                throw new DimensionalAnalysisException($"{symbol} is declared in {declared}, but {what} has another dimension.");
            }

            if (values.TryGetValue(symbol, out var old) && old.Dimensions != d)
            {
                throw new DimensionalAnalysisException($"The values given for {symbol} have different dimensions.");
            }

            values[symbol] = Quantity.FromSI(Rational.One, d);
        }

        var xd = data.XDimensions ?? DeclaredUnits.Of(x.Symbol)?.Dimensions ?? Dimensions.Dimensionless;
        Known(x.Symbol, xd, "the x data");
        foreach (var p in parameters)
        {
            foreach (var given in new[] { p.Start, p.Lower, p.Upper })
            {
                if (given is { Dimensions: { } d })
                {
                    Known(p.Variable.Symbol, d, "a start value or bound");
                }
            }

            if (DeclaredUnits.Of(p.Variable.Symbol) is { } declared)
            {
                Known(p.Variable.Symbol, declared.Dimensions, "its unit");
            }
        }

        // y is a symbol of its own with the dimension of the data; model = y fixes the open parameters
        var y = new VariableExpression(Symbol.Unnamed());
        var yd = data.YDimensions;
        var united = data.XDimensions is not null || data.YDimensions is not null || values.Values.Any(q => !q.Dimensions.IsDimensionless);
        if (yd is { } known)
        {
            values[y.Symbol] = Quantity.FromSI(Rational.One, known);
        }

        var inference = new UnitInference(values);
        inference.Equation(yd is null && united ? model : model - y);
        var model_ = inference.DimensionsOf(model);
        var yDimensions = yd ?? model_ ?? Dimensions.Dimensionless;
        var units = ImmutableArray.CreateBuilder<PhysicalUnit>(parameters.Length);
        foreach (var p in parameters)
        {
            var symbol = p.Variable.Symbol;
            var d = values.TryGetValue(symbol, out var q) ? q.Dimensions : inference.Of(symbol);
            units.Add(DeclaredUnits.Of(symbol) is { Factor: var f, IsAffine: false } declared && f == Rational.One ? declared
                : d is { } found ? PhysicalUnit.SI(found)
                : !united ? PhysicalUnit.One
                : throw new DimensionalAnalysisException($"The unit of {p.Variable} does not follow from the data: give it a start value with a unit."));
        }

        return (xd, yDimensions, units.MoveToImmutable());
    }
}
