using System.Globalization;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Compilation;
using AxiomSharp.LinearAlgebra;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Solving;

namespace AxiomSharp.Statistics;

/// <summary>Whether the linear propagation of uncertainty can be used at the point.</summary>
public enum PropagationStatus
{
    /// <summary>Not a status.</summary>
    Unspecified,

    /// <summary>The first-order formula gives the uncertainty.</summary>
    Linear,

    /// <summary>
    /// Every first derivative with respect to an uncertain input vanishes at the point although the formula depends on the input
    /// (as $x^2$ at 0): the linear formula would say 0, which is wrong. Use the second-order terms or Monte Carlo.
    /// </summary>
    FirstDerivativesVanish,

    /// <summary>
    /// A first derivative does not exist at the point (as of $|x|$ at 0) or its formula has no value there. Use Monte Carlo.
    /// </summary>
    NotDifferentiable,
}

/// <summary>A stated correlation coefficient between two directly measured values: <c>Correlation.Between(x, y, 0.5m)</c>.</summary>
public sealed record Correlation
{
    private Correlation(Measured first, Measured second, Rational coefficient) => (First, Second, Coefficient) = (first, second, coefficient);

    /// <summary>The first measurement.</summary>
    public Measured First { get; }

    /// <summary>The second measurement.</summary>
    public Measured Second { get; }

    /// <summary>$r\in[-1,1]$.</summary>
    public Rational Coefficient { get; }

    /// <summary>The correlation $r$ of two measurements.</summary>
    /// <exception cref="ArgumentException">$|r|&gt;1$, the same measurement twice, or a value that was computed rather than measured.</exception>
    public static Correlation Between(Measured first, Measured second, Rational coefficient)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        if (Rational.Abs(coefficient) > Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(coefficient), $"A correlation coefficient lies in [-1, 1], not {coefficient}.");
        }

        if (!IsMeasurement(first) || !IsMeasurement(second) || ReferenceEquals(first.Terms[0].Source, second.Terms[0].Source))
        {
            throw new ArgumentException("A correlation is stated between two different direct measurements; computed values carry their correlations themselves.", nameof(first));
        }

        return new(first, second, coefficient);
    }

    private static bool IsMeasurement(Measured m)
        => m.Terms is [var t] && t.Sensitivity is ConstantExpression { Value: var a } && a == Rational.One;
}

/// <summary>
/// What a variable of a formula stands for: a measured value, an exact value with a unit, or, as a further argument, a stated
/// correlation. <c>u.Is(voltage)</c>, <c>g.Is(9.81m.MetersPerSecondSquared())</c>, <c>k.Is(2)</c>.
/// </summary>
public readonly record struct MeasuredInput
{
    internal VariableExpression? Variable { get; private init; }

    internal Measured? Value { get; private init; }

    internal Quantity? Exact { get; private init; }

    internal Correlation? Correlation { get; private init; }

    internal static MeasuredInput Of(VariableExpression variable, Measured value)
        => new() { Variable = variable, Value = value ?? throw new ArgumentNullException(nameof(value), $"No value is given for {variable}.") };

    /// <summary>An exact value with a unit.</summary>
    public static implicit operator MeasuredInput(Given given) => given.Symbol is { } symbol
        ? new() { Variable = new VariableExpression(symbol), Exact = given.Value }
        : throw new ArgumentException("A condition cannot be an input of an uncertainty propagation.", nameof(given));

    /// <summary>An exact value without a unit.</summary>
    public static implicit operator MeasuredInput(Binding binding) => (Given)binding;

    /// <summary>A correlation between two inputs.</summary>
    public static implicit operator MeasuredInput(Correlation correlation)
        => new() { Correlation = correlation ?? throw new ArgumentNullException(nameof(correlation)) };
}

/// <summary>The share of one input in the combined uncertainty.</summary>
/// <param name="Variable">The variable of the formula.</param>
/// <param name="Input">Its measured value.</param>
/// <param name="Sensitivity">$c_i=\partial f/\partial x_i$ at the values (SI units).</param>
/// <param name="Contribution">$c_i\,u_i$ (SI unit of the result, with its sign).</param>
/// <param name="Share">$c_i\sum_j c_j\operatorname{cov}(x_i,x_j)/u^2$; the shares add up to 1 and may be negative with correlations.</param>
public sealed record BudgetLine(VariableExpression Variable, Measured Input, Expression Sensitivity, Expression Contribution, Expression Share);

/// <summary>The second-order terms for normally distributed inputs.</summary>
/// <param name="Bias">$\tfrac12\sum H_{ij}\Sigma_{ij}$: how far the mean of $f$ lies from $f$ at the means.</param>
/// <param name="Mean">$f(\mu)$ plus the bias.</param>
/// <param name="Variance">$g^{\mathsf T}\Sigma g+\tfrac12\operatorname{tr}(H\Sigma H\Sigma)+\sum g_i\Sigma_{ik}T_{klm}\Sigma_{lm}$.</param>
public sealed record SecondOrderUncertainty(Expression Bias, Expression Mean, Expression Variance)
{
    /// <summary>$\sqrt{\text{Variance}}$.</summary>
    public Expression StandardUncertainty => Measured.Root(Variance);
}

/// <summary>
/// A Monte Carlo simulation of the formula. It samples in floating point, so the numbers are rounded; the seed makes a run
/// reproducible.
/// </summary>
/// <param name="Mean">Mean of the formula values (SI unit).</param>
/// <param name="StandardDeviation">Their standard deviation.</param>
/// <param name="Lower">The 2.5 % quantile.</param>
/// <param name="Upper">The 97.5 % quantile.</param>
/// <param name="Samples">Number of samples that gave a finite value.</param>
/// <param name="Rejected">Number of samples at which the formula had no finite value.</param>
/// <param name="Seed">The seed.</param>
public sealed record MonteCarloUncertainty(Rational Mean, Rational StandardDeviation, Rational Lower, Rational Upper, int Samples, int Rejected, int Seed);

/// <summary>The result of propagating uncertainties through a formula.</summary>
public sealed class PropagationResult
{
    private readonly Measured? _result;
    private readonly Expression _formula;
    private readonly ImmutableArray<(VariableExpression Variable, Measured Value)> _inputs;
    private readonly ImmutableArray<(VariableExpression Variable, Expression Value)> _exact;
    private readonly ImmutableArray<Link> _links;

    internal PropagationResult(PropagationStatus status, Expression value, Measured? result, ImmutableArray<BudgetLine> budget, Expression formula,
        ImmutableArray<(VariableExpression, Measured)> inputs, ImmutableArray<(VariableExpression, Expression)> exact, ImmutableArray<Link> links)
        => (Status, Value, _result, Budget, _formula, _inputs, _exact, _links) = (status, value, result, budget, formula, inputs, exact, links);

    /// <summary>Whether the linear formula holds.</summary>
    public PropagationStatus Status { get; }

    /// <summary>The value of the formula at the input values (SI unit).</summary>
    public Expression Value { get; }

    /// <summary>One line per uncertain input; empty unless <see cref="Status"/> is <see cref="PropagationStatus.Linear"/>.</summary>
    public ImmutableArray<BudgetLine> Budget { get; }

    /// <summary>The line of a variable.</summary>
    /// <exception cref="KeyNotFoundException">The variable is no uncertain input.</exception>
    public BudgetLine this[VariableExpression variable] => Budget.FirstOrDefault(b => b.Variable.Symbol == variable.Symbol)
        ?? throw new KeyNotFoundException($"{variable} has no line in the budget.");

    /// <summary>The result as a measured value, which can be used further and keeps its correlation with the inputs.</summary>
    /// <exception cref="InvalidOperationException">The linear formula does not hold (<see cref="Status"/>).</exception>
    public Measured Result => _result ?? throw new InvalidOperationException(Status == PropagationStatus.NotDifferentiable
        ? "The formula has no derivative at these values: use MonteCarlo."
        : "All first derivatives vanish at these values, so the linear formula does not give the uncertainty: use SecondOrder or MonteCarlo.");

    /// <summary>The combined standard uncertainty; see <see cref="Result"/>.</summary>
    public Expression StandardUncertainty => Result.StandardUncertainty;

    /// <summary>The second-order terms (normally distributed inputs).</summary>
    /// <exception cref="InvalidOperationException">A derivative does not exist, or the truncated series gives a negative variance.</exception>
    public SecondOrderUncertainty SecondOrder
    {
        get
        {
            int n = _inputs.Length;
            var sigma = new Expression[n, n];
            var g = new Expression[n];
            var first = new Expression[n];
            for (int i = 0; i < n; i++)
            {
                first[i] = _formula.Differentiate(_inputs[i].Variable).Simplify();
                g[i] = At(first[i]);
                for (int j = 0; j < n; j++)
                {
                    sigma[i, j] = Measured.Covariance(_inputs[i].Value.Terms, _inputs[j].Value.Terms, _links);
                }
            }

            var second = new Expression[n, n];
            var h = new Expression[n, n];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    second[i, j] = first[i].Differentiate(_inputs[j].Variable).Simplify();
                    h[i, j] = At(second[i, j]);
                }
            }

            var zero = Expression.Constant(Rational.Zero);
            var t = new Expression[n];
            for (int k = 0; k < n; k++)
            {
                Expression sum = zero;
                for (int l = 0; l < n; l++)
                {
                    for (int m = 0; m < n; m++)
                    {
                        if (!IsZero(sigma[l, m]))
                        {
                            sum += At(second[l, m].Differentiate(_inputs[k].Variable).Simplify()) * sigma[l, m];
                        }
                    }
                }

                t[k] = sum.Simplify();
            }

            var hs = new Expression[n, n];
            Expression bias = zero, linear = zero, trace = zero, cross = zero;
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    Expression sum = zero;
                    for (int k = 0; k < n; k++)
                    {
                        sum += h[i, k] * sigma[k, j];
                    }

                    hs[i, j] = sum.Simplify();
                    bias += h[i, j] * sigma[i, j];
                    linear += g[i] * sigma[i, j] * g[j];
                    cross += g[i] * sigma[i, j] * t[j];
                }
            }

            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    trace += hs[i, j] * hs[j, i];
                }
            }

            var half = Expression.Constant(new Rational(1, 2));
            var shift = (half * bias).Simplify();
            var variance = (linear + half * trace + cross).Simplify();
            if (Measured.Number(variance) < Rational.Zero)
            {
                throw new InvalidOperationException("The series up to second order gives a negative variance here: use MonteCarlo.");
            }

            return new(shift, (Value + shift).Simplify(), variance);
        }
    }

    /// <summary>
    /// Samples the inputs (normal, rectangular or triangular as stated; correlated inputs jointly normal) and evaluates the formula.
    /// Readings are sampled normally with their standard uncertainty.
    /// </summary>
    public MonteCarloUncertainty MonteCarlo(int samples, int seed)
    {
        if (samples is < 2 or > 10_000_000)
        {
            throw new ArgumentOutOfRangeException(nameof(samples), $"2 to 10 000 000 samples, not {samples}.");
        }

        var formula = _formula;
        foreach (var (variable, value) in _exact)
        {
            formula = formula.Substitute(variable, value);
        }

        var compiled = CompiledFunction.Create<double>([formula], [.. _inputs.Select(i => (Expression)i.Variable)]);
        var sources = _inputs.SelectMany(i => i.Value.Terms.Select(t => t.Source)).Distinct(ReferenceEqualityComparer.Instance).Cast<Source>().ToArray();
        int count = sources.Length, n = _inputs.Length;

        var sensitivity = new double[n, count];
        var center = new double[n];
        for (int i = 0; i < n; i++)
        {
            center[i] = Measured.Number(_inputs[i].Value.Value).ToDouble();
            foreach (var term in _inputs[i].Value.Terms)
            {
                sensitivity[i, Array.IndexOf(sources, term.Source)] = Measured.Number(term.Sensitivity).ToDouble();
            }
        }

        var linked = new bool[count];
        var covariance = new double[count, count];
        foreach (var link in _links)
        {
            int a = Array.IndexOf(sources, link.First), b = Array.IndexOf(sources, link.Second);
            if (a >= 0 && b >= 0)
            {
                linked[a] = linked[b] = true;
                covariance[a, b] = covariance[b, a] = Measured.Number(link.Covariance).ToDouble();
            }
        }

        var deviation = new double[count];
        for (int s = 0; s < count; s++)
        {
            covariance[s, s] = Measured.Number(sources[s].Variance).ToDouble();
            deviation[s] = Math.Sqrt(covariance[s, s]);
        }

        // correlated sources: x = V sqrt(S) z, with C = V S V^T from the singular value decomposition
        var joint = Enumerable.Range(0, count).Where(s => linked[s]).ToArray();
        double[,]? root = null;
        if (joint.Length > 0)
        {
            var c = new double[joint.Length, joint.Length];
            for (int a = 0; a < joint.Length; a++)
            {
                for (int b = 0; b < joint.Length; b++)
                {
                    // normalised, so that sources of very different sizes keep their precision
                    var scale = deviation[joint[a]] * deviation[joint[b]];
                    c[a, b] = scale == 0 ? 0 : covariance[joint[a], joint[b]] / scale;
                }
            }

            var svd = new Matrix<double>(c).SVD();
            root = new double[joint.Length, joint.Length];
            for (int a = 0; a < joint.Length; a++)
            {
                for (int b = 0; b < joint.Length; b++)
                {
                    root[a, b] = deviation[joint[a]] * svd.V[a, b] * Math.Sqrt(svd.S[b]);
                }
            }
        }

        var random = new Random(seed);
        double Normal() => Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
        var delta = new double[count];
        var z = new double[joint.Length];
        var x = new double[n];
        var values = new double[samples];
        int kept = 0;
        for (int sample = 0; sample < samples; sample++)
        {
            for (int s = 0; s < count; s++)
            {
                if (!linked[s])
                {
                    delta[s] = sources[s].Shape switch
                    {
                        ToleranceShape.Rectangular => deviation[s] * Math.Sqrt(3) * (2 * random.NextDouble() - 1),
                        ToleranceShape.Triangular => deviation[s] * Math.Sqrt(6) * (random.NextDouble() + random.NextDouble() - 1),
                        _ => deviation[s] * Normal(),
                    };
                }
            }

            for (int a = 0; a < joint.Length; a++)
            {
                z[a] = Normal();
            }

            for (int a = 0; a < joint.Length; a++)
            {
                double sum = 0;
                for (int b = 0; b < joint.Length; b++)
                {
                    sum += root![a, b] * z[b];
                }

                delta[joint[a]] = sum;
            }

            for (int i = 0; i < n; i++)
            {
                double sum = center[i];
                for (int s = 0; s < count; s++)
                {
                    sum += sensitivity[i, s] * delta[s];
                }

                x[i] = sum;
            }

            var y = compiled.Invoke(x);
            if (double.IsFinite(y))
            {
                values[kept++] = y;
            }
        }

        if (kept < 2)
        {
            throw new InvalidOperationException("The formula has no finite value at the sampled points.");
        }

        var finite = values.AsSpan(0, kept);
        double mean = 0, squares = 0;
        for (int i = 0; i < finite.Length; i++)
        {
            var d = finite[i] - mean;
            mean += d / (i + 1);
            squares += d * (finite[i] - mean);
        }

        finite.Sort();
        return new(Rational.FromDouble(mean), Rational.FromDouble(Math.Sqrt(squares / (kept - 1))), Rational.FromDouble(finite[(int)(0.025 * (kept - 1))]),
            Rational.FromDouble(finite[(int)Math.Ceiling(0.975 * (kept - 1))]), kept, samples - kept, seed);
    }

    // the derivative (or formula) at the input values
    private Expression At(Expression e) => UncertaintyPropagation.Insert(e, _inputs, _exact);

    private static bool IsZero(Expression e) => e is ConstantExpression { Value.IsZero: true };

    /// <summary>The result, followed by the budget, one line per input.</summary>
    public override string ToString()
    {
        if (_result is null)
        {
            return $"{Value} ({Status})";
        }

        var text = new StringBuilder(_result.ToString());
        foreach (var line in Budget)
        {
            text.Append(CultureInfo.InvariantCulture, $"\n  {line.Variable}: c = {line.Sensitivity}, share = {Measured.Number(line.Share).ToDouble():P1}");
        }

        return text.ToString();
    }
}

/// <summary>
/// Propagation of uncertainty through a formula by exact partial derivatives:
/// $u^2(f)=\sum_{i,j}c_i\,c_j\operatorname{cov}(x_i,x_j)$ with $c_i=\partial f/\partial x_i$.
/// </summary>
public static class UncertaintyPropagation
{
    extension(Expression formula)
    {
        /// <summary>
        /// <c>(u / i).Propagate(u.Is(voltage), i.Is(current))</c>: value, combined uncertainty and the budget of every input.
        /// Units are checked before anything is computed; values are taken in coherent SI units.
        /// </summary>
        /// <exception cref="ArgumentException">A variable has no value, has two, or an input does not occur in the formula.</exception>
        /// <exception cref="DimensionalAnalysisException">The units do not fit together.</exception>
        public PropagationResult Propagate(params ReadOnlySpan<MeasuredInput> inputs) => Run(formula, inputs);
    }

    extension(VariableExpression variable)
    {
        /// <summary>The variable has this measured value.</summary>
        public MeasuredInput Is(Measured value) => MeasuredInput.Of(variable, value);
    }

    internal static Expression Insert(Expression e, ImmutableArray<(VariableExpression Variable, Measured Value)> inputs,
        ImmutableArray<(VariableExpression Variable, Expression Value)> exact)
    {
        foreach (var (variable, value) in inputs)
        {
            e = e.Substitute(variable, value.Value);
        }

        foreach (var (variable, value) in exact)
        {
            e = e.Substitute(variable, value);
        }

        return e.Simplify();
    }

    // The derivative of |g| is sgn(g) g', and sgn(0) = 0 is neither of the two slopes at a kink g = 0. The derivative exists there
    // only if the slopes from both sides agree, as for x|x| at 0.
    private static bool HasKink(Expression derivative, ImmutableArray<(VariableExpression Variable, Measured Value)> inputs,
        ImmutableArray<(VariableExpression Variable, Expression Value)> exact)
    {
        bool found = false;
        var right = OneSided(derivative, Expression.Constant(Rational.One));
        return found && Measured.Number(Insert(right, inputs, exact))
            != Measured.Number(Insert(OneSided(derivative, Expression.Constant(-Rational.One)), inputs, exact));

        Expression OneSided(Expression e, Expression side)
        {
            var children = e.GetChildren();
            if (children.Count == 0)
            {
                return e;
            }

            if (e is FunctionExpression { FunctionName: "sgn" or KnownFunctions.Sign } sign
                && Measured.Number(Insert(sign.Argument, inputs, exact)).IsZero)
            {
                found = true;
                return side;
            }

            return e.WithChildren([.. children.Select(c => OneSided(c, side))]);
        }
    }

    private static PropagationResult Run(Expression formula, ReadOnlySpan<MeasuredInput> given)
    {
        ArgumentNullException.ThrowIfNull(formula);
        var occurring = formula.GetSymbols().ToHashSet();
        var seen = new HashSet<Symbol>();
        var inputs = ImmutableArray.CreateBuilder<(VariableExpression, Measured)>();
        var exact = ImmutableArray.CreateBuilder<(VariableExpression, Expression)>();
        var quantities = new Dictionary<Symbol, Quantity>();
        var correlations = new List<Correlation>();
        foreach (var input in given)
        {
            if (input.Correlation is { } correlation)
            {
                correlations.Add(correlation);
                continue;
            }

            var variable = input.Variable ?? throw new ArgumentException("An input is missing (default value).", nameof(given));
            if (!occurring.Contains(variable.Symbol))
            {
                throw new ArgumentException($"{variable} does not occur in {formula}.", nameof(given));
            }

            if (!seen.Add(variable.Symbol))
            {
                throw new ArgumentException($"{variable} has two values.", nameof(given));
            }

            Quantity quantity;
            if (input.Value is { } measured)
            {
                inputs.Add((variable, measured));
                quantity = Units.Core.Quantity.FromSI(Measured.Number(measured.Value), measured.Unit.Dimensions);
            }
            else
            {
                quantity = input.Exact!;
                exact.Add((variable, AxiomSharp.Units.Quantities.SiReading.Of(quantity)));
            }

            if (DeclaredUnits.Of(variable.Symbol) is { } declared && declared.Dimensions != quantity.Dimensions)
            {
                throw new DimensionalAnalysisException($"{variable} is declared in {declared}, so it cannot be a value in {quantity.Unit}.");
            }

            quantities.Add(variable.Symbol, quantity);
        }

        if (occurring.FirstOrDefault(s => !seen.Contains(s)) is { } open)
        {
            throw new ArgumentException($"{open} has no value.", nameof(given));
        }

        var dimensions = new UnitInference(quantities).DimensionsOf(formula)
            ?? throw new DimensionalAnalysisException($"The unit of {formula} does not follow from the inputs.");
        var measurements = inputs.ToImmutable();
        var constants = exact.ToImmutable();
        var links = Links(correlations, measurements);
        var value = Insert(formula, measurements, constants);
        _ = Measured.Number(value); // a value that does not exist (division by zero, ...) is an error here

        // correlations that the measurements bring with them (parameters of a fit, say) count as well
        foreach (var (_, m) in measurements)
        {
            links = Measured.Union(links, m.Links);
        }

        var derivatives = new Expression[measurements.Length];
        var gradient = new Expression[measurements.Length];
        var status = PropagationStatus.Linear;
        using var section = Steps.Section("Propagation of uncertainty");
        Steps.AddFormula("Linear propagation", @"u^2(f)=\sum_{i,j} c_i c_j\,\mathrm{cov}(x_i,x_j),\quad c_i=\frac{\partial f}{\partial x_i}", "law of propagation");
        for (int i = 0; i < measurements.Length && status == PropagationStatus.Linear; i++)
        {
            derivatives[i] = formula.Differentiate(measurements[i].Item1).Simplify();
            try
            {
                if (HasKink(derivatives[i], measurements, constants))
                {
                    status = PropagationStatus.NotDifferentiable;
                    break;
                }

                gradient[i] = Insert(derivatives[i], measurements, constants);
                _ = Measured.Number(gradient[i]);
            }
            catch (ArithmeticException)
            {
                status = PropagationStatus.NotDifferentiable;
                break;
            }

            Steps.AddFormula($"Sensitivity to {measurements[i].Item1}",
                $@"c = \frac{{\partial f}}{{\partial {measurements[i].Item1.ToLatex()}}} = {derivatives[i].ToLatex()} = {gradient[i].ToLatex()}", "partial derivative");
        }

        if (status != PropagationStatus.Linear)
        {
            return new(status, value, null, [], formula, measurements, constants, links);
        }

        var terms = Measured.Merge([.. measurements.Select((m, i) => (gradient[i], m.Item2.Terms))]);
        var result = new Measured(value, PhysicalUnit.SI(dimensions), terms, links);
        bool vanishes = true, depends = false;
        for (int i = 0; i < measurements.Length; i++)
        {
            if (Measured.Number(measurements[i].Item2.Variance).IsZero)
            {
                continue;
            }

            vanishes &= Measured.Number(gradient[i]).IsZero;
            depends |= derivatives[i] is not ConstantExpression { Value.IsZero: true };
        }

        if (vanishes && depends)
        {
            return new(PropagationStatus.FirstDerivativesVanish, value, null, [], formula, measurements, constants, links);
        }

        var total = result.Variance;
        var certain = Measured.Number(total).IsZero;
        var budget = ImmutableArray.CreateBuilder<BudgetLine>(measurements.Length);
        for (int i = 0; i < measurements.Length; i++)
        {
            var (variable, m) = measurements[i];
            Expression mixed = Expression.Constant(Rational.Zero);
            for (int j = 0; j < measurements.Length; j++)
            {
                mixed += gradient[j] * Measured.Covariance(m.Terms, measurements[j].Item2.Terms, links);
            }

            var share = certain ? Expression.Constant(Rational.Zero) : (gradient[i] * mixed / total).Simplify();
            budget.Add(new(variable, m, gradient[i], (gradient[i] * m.StandardUncertainty).Simplify(), share));
        }

        Steps.AddFormula("Combined standard uncertainty", $@"u = \sqrt{{{total.ToLatex()}}} = {result.StandardUncertainty.ToLatex()}", "combined uncertainty");
        return new(PropagationStatus.Linear, value, result, budget.MoveToImmutable(), formula, measurements, constants, links);
    }

    private static ImmutableArray<Link> Links(List<Correlation> correlations, ImmutableArray<(VariableExpression Variable, Measured Value)> inputs)
    {
        if (correlations.Count == 0)
        {
            return [];
        }

        var links = ImmutableArray.CreateBuilder<Link>();
        var sources = new List<Source>();
        int Index(Source s)
        {
            int i = sources.IndexOf(s);
            if (i < 0)
            {
                sources.Add(s);
                i = sources.Count - 1;
            }

            return i;
        }

        var entries = new List<(int, int, Rational)>();
        foreach (var c in correlations)
        {
            if (!inputs.Any(i => ReferenceEquals(i.Value, c.First)) || !inputs.Any(i => ReferenceEquals(i.Value, c.Second)))
            {
                throw new ArgumentException("A correlation refers to a measurement that is not an input.", nameof(correlations));
            }

            var (a, b) = (c.First.Terms[0].Source, c.Second.Terms[0].Source);
            var covariance = (Expression.Constant(c.Coefficient) * Measured.Root((a.Variance * b.Variance).Simplify())).Simplify();
            if (links.Any(l => ReferenceEquals(l.First, a) && ReferenceEquals(l.Second, b) || ReferenceEquals(l.First, b) && ReferenceEquals(l.Second, a)))
            {
                throw new ArgumentException("A pair of measurements has two correlations.", nameof(correlations));
            }

            links.Add(new(a, b, covariance));
            entries.Add((Index(a), Index(b), c.Coefficient));
        }

        // the matrix of the coefficients must be positive semidefinite: exact elimination
        int n = sources.Count;
        var r = new Rational[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                r[i, j] = i == j ? Rational.One : Rational.Zero;
            }
        }

        foreach (var (i, j, v) in entries)
        {
            r[i, j] = r[j, i] = v;
        }

        for (int k = 0; k < n; k++)
        {
            if (r[k, k] < Rational.Zero || r[k, k].IsZero && Enumerable.Range(k, n - k).Any(j => !r[k, j].IsZero))
            {
                throw new ArgumentException("The stated correlations contradict each other (the correlation matrix is not positive semidefinite).", nameof(correlations));
            }

            for (int i = k + 1; i < n && !r[k, k].IsZero; i++)
            {
                var factor = r[i, k] / r[k, k];
                for (int j = k + 1; j < n; j++)
                {
                    r[i, j] -= factor * r[k, j];
                }
            }
        }

        return links.ToImmutable();
    }
}
