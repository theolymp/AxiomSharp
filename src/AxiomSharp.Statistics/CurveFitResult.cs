using System.Globalization;
using AxiomSharp.Units.Core;

namespace AxiomSharp.Statistics;

/// <summary>
/// The result of <see cref="CurveFit.Of"/>. The parameters are measured values with their covariance, so a quantity derived from them
/// propagates directly: <c>(Fn.Ln(2) / k).Propagate(k.Is(fit[k]))</c>.
/// </summary>
public sealed class CurveFitResult
{
    private readonly FitProblem _problem;
    private readonly FitSolution _solution;
    private readonly ImmutableArray<PhysicalUnit> _units;
    private readonly PhysicalUnit _yUnit;
    private readonly Dimensions _xDimensions;
    private readonly Measured?[] _parameters;
    private readonly Rational? _variance;

    internal CurveFitResult(FitProblem problem, FitSolution solution, Dimensions xDimensions, Dimensions yDimensions, ImmutableArray<PhysicalUnit> units)
    {
        (_problem, _solution, _units, _xDimensions) = (problem, solution, units, xDimensions);
        _yUnit = PhysicalUnit.SI(yDimensions);
        var data = problem.Data;
        int n = data.Count, m = problem.Parameters.Length;
        Parameters = [.. problem.Parameters.Select(p => p.Variable)];
        Unidentifiable = [.. Parameters.Where((_, j) => !solution.Identified[j])];

        var model = problem.Model;
        for (int j = 0; j < m; j++)
        {
            model = model.Substitute(Parameters[j], Constant(solution.Parameters[j]));
        }

        Model = model.Simplify();

        var residuals = ImmutableArray.CreateBuilder<Rational>(n);
        bool exact = solution.IsExact;
        var squares = Rational.Zero;
        var weighted = Rational.Zero;
        var weights = Rational.Zero;
        var mean = Rational.Zero;
        for (int i = 0; i < n; i++)
        {
            var (fit, fine) = FitProblem.Value(Model, problem.X, data.X[i]);
            exact &= fine || !solution.IsExact;
            var r = data.Y[i] - fit;
            residuals.Add(r);
            var w = problem.Weight(i);
            squares += r * r;
            weighted += w * r * r;
            weights += w;
            mean += w * data.Y[i];
        }

        mean /= weights;
        var total = Rational.Zero;
        for (int i = 0; i < n; i++)
        {
            total += problem.Weight(i) * (data.Y[i] - mean) * (data.Y[i] - mean);
        }

        IsExact = exact;
        Residuals = residuals.MoveToImmutable();
        SumOfSquares = squares;
        int rank = solution.Rank ?? m - Enumerable.Range(0, m).Count(j => solution.AtBound[j] || solution.Inverse[j, j] is null);
        DegreesOfFreedom = n - rank;
        RSquared = total.IsZero ? null : Rational.One - weighted / total;

        bool known = !data.Uncertainties.IsEmpty;
        if (known)
        {
            ChiSquared = weighted;
            _variance = Rational.One;
            if (DegreesOfFreedom > 0)
            {
                ChiSquaredProbability = new ChiSquaredDistribution(DegreesOfFreedom)
                    .SurvivalProbability(Rational.FromDouble(weighted.ToDouble()));
            }
        }
        else if (DegreesOfFreedom > 0)
        {
            _variance = squares / DegreesOfFreedom;
        }

        // information criteria from the Gaussian likelihood, comparable between models of the same data
        int k = rank + (known ? 0 : 1);
        double? deviance = null;
        if (known)
        {
            deviance = weighted.ToDouble() + data.Uncertainties.Sum(s => Math.Log(2 * Math.PI * s.ToDouble() * s.ToDouble()));
        }
        else if (!squares.IsZero)
        {
            deviance = n * (Math.Log(2 * Math.PI * squares.ToDouble() / n) + 1);
        }

        if (deviance is { } d)
        {
            Aic = Rational.FromDouble(d + 2 * k);
            Bic = Rational.FromDouble(d + k * Math.Log(n));
        }

        // the parameters as one joint estimate: a common group, so their degrees of freedom count once
        _parameters = new Measured?[m];
        if (_variance is { } s2)
        {
            var group = new object();
            var sources = new Source?[m];
            for (int j = 0; j < m; j++)
            {
                if (solution.Identified[j] && !solution.AtBound[j] && solution.Inverse[j, j] is { } q)
                {
                    sources[j] = new Source
                    {
                        Variance = Constant(s2 * q),
                        DegreesOfFreedom = known ? null : DegreesOfFreedom,
                        Group = group,
                    };
                }
            }

            var links = ImmutableArray.CreateBuilder<Link>();
            for (int i = 0; i < m; i++)
            {
                for (int j = i + 1; j < m; j++)
                {
                    if (sources[i] is { } a && sources[j] is { } b)
                    {
                        links.Add(new(a, b, Constant(s2 * solution.Inverse[i, j]!.Value)));
                    }
                }
            }

            var all = links.ToImmutable();
            for (int j = 0; j < m; j++)
            {
                if (sources[j] is { } source)
                {
                    _parameters[j] = new Measured(Constant(solution.Parameters[j]), units[j], [new(source, Expression.Constant(Rational.One))], all);
                }
            }
        }
    }

    /// <summary>How the fit ended.</summary>
    public FitStatus Status => _solution.Status;

    /// <summary>Whether the model is linear in its parameters; only then is <see cref="FitStatus.Converged"/> a global minimum.</summary>
    public bool IsLinear => _solution.IsLinear;

    /// <summary>Whether parameters and residuals are exact rationals; otherwise they are rounded.</summary>
    public bool IsExact { get; }

    /// <summary>Number of Levenberg-Marquardt steps; 0 for a linear model.</summary>
    public int Iterations => _solution.Iterations;

    /// <summary>The parameters in the order given.</summary>
    public ImmutableArray<VariableExpression> Parameters { get; }

    /// <summary>The parameters that the data do not determine.</summary>
    public ImmutableArray<VariableExpression> Unidentifiable { get; }

    /// <summary>The model with the fitted parameters, an expression in x (SI units).</summary>
    public Expression Model { get; }

    /// <summary>$y_i-f(x_i)$ in SI units.</summary>
    public ImmutableArray<Rational> Residuals { get; }

    /// <summary>$SS_E=\sum(y_i-f(x_i))^2$.</summary>
    public Rational SumOfSquares { get; }

    /// <summary>$\chi^2=\sum\left((y_i-f(x_i))/\sigma_i\right)^2$; <c>null</c> without uncertainties of the data.</summary>
    public Rational? ChiSquared { get; }

    /// <summary>The probability of a larger $\chi^2$ if model and uncertainties are right; <c>null</c> without uncertainties or degrees of freedom.</summary>
    public Rational? ChiSquaredProbability { get; }

    /// <summary>$n$ minus the number of determined parameters off the bounds.</summary>
    public int DegreesOfFreedom { get; }

    /// <summary>$R^2=1-\chi^2/\chi^2_0$ against the (weighted) mean; <c>null</c> for constant data. Rounded if <see cref="IsExact"/> is false.</summary>
    public Rational? RSquared { get; }

    /// <summary>Akaike's criterion $-2\ln L+2k$ (rounded); smaller is better. <c>null</c> for a perfect fit without uncertainties.</summary>
    public Rational? Aic { get; }

    /// <summary>The Bayesian criterion $-2\ln L+k\ln n$ (rounded).</summary>
    public Rational? Bic { get; }

    /// <summary>The fitted parameter as a measured value, correlated with the other parameters.</summary>
    /// <exception cref="InvalidOperationException">Its uncertainty is not defined: not determined, on a bound, or no degree of freedom and no uncertainties of the data.</exception>
    public Measured this[VariableExpression parameter]
    {
        get
        {
            int j = Index(parameter);
            return _parameters[j] ?? throw new InvalidOperationException(
                !_solution.Identified[j] ? $"The data do not determine {parameter}."
                : _solution.AtBound[j] ? $"{parameter} is on its bound, so the fit gives it no uncertainty."
                : $"There is no degree of freedom and no uncertainty of the data, so {parameter} has none; Value gives the number.");
        }
    }

    /// <summary>The fitted value of a parameter in SI units.</summary>
    /// <exception cref="InvalidOperationException">The data do not determine it.</exception>
    public Quantity Value(VariableExpression parameter)
    {
        int j = Index(parameter);
        return _solution.Identified[j]
            ? new Quantity(_solution.Parameters[j] / _units[j].FactorValue(), _units[j]) { ApproximateDigits = IsExact ? 0 : 12 }
            : throw new InvalidOperationException($"The data do not determine {parameter}.");
    }

    /// <summary>$\operatorname{cov}(p,q)$ in SI units.</summary>
    public Expression Covariance(VariableExpression first, VariableExpression second) => this[first].Covariance(this[second]);

    /// <summary>The correlation coefficient of two parameters.</summary>
    public Expression Correlation(VariableExpression first, VariableExpression second) => this[first].Correlation(this[second]);

    /// <summary>
    /// The value of the fitted curve at <paramref name="x"/> with the uncertainty that the parameters give it: the band of the mean curve.
    /// </summary>
    /// <exception cref="InvalidOperationException">A parameter has no uncertainty.</exception>
    public Measured Predict(Rational x)
    {
        if (!_xDimensions.IsDimensionless && _problem.Data.XDimensions is not null)
        {
            throw new DimensionalAnalysisException("The x data have a unit: give x as a quantity.");
        }

        return At(x);
    }

    /// <summary>The value of the fitted curve at a quantity.</summary>
    public Measured Predict(IQuantityConvertible x) => At(Read(x));

    /// <summary>
    /// A further observation at <paramref name="x"/>: the uncertainty of the curve and the scatter $s$ of the data around it.
    /// </summary>
    /// <exception cref="InvalidOperationException">The data have uncertainties of their own, so the scatter of a new point is not known.</exception>
    public Measured PredictObservation(Rational x) => Observed(Predict(x));

    /// <summary>A further observation at a quantity.</summary>
    public Measured PredictObservation(IQuantityConvertible x) => Observed(Predict(x));

    /// <summary>The confidence band at <paramref name="x"/>: the curve plus and minus $k\,u$ with the coverage factor of the level.</summary>
    public (Quantity Lower, Quantity Upper) Band(Rational x, Rational confidence) => Band(Predict(x), confidence);

    /// <summary>The confidence band at a quantity.</summary>
    public (Quantity Lower, Quantity Upper) Band(IQuantityConvertible x, Rational confidence) => Band(Predict(x), confidence);

    private static (Quantity, Quantity) Band(Measured at, Rational confidence)
    {
        var half = at.Expanded(at.CoverageFactor(confidence));
        return (Measured.InUnit((at.Value - half).Simplify(), at.Unit, true), Measured.InUnit((at.Value + half).Simplify(), at.Unit, true));
    }

    private Measured Observed(Measured curve)
    {
        if (!_problem.Data.Uncertainties.IsEmpty || _variance is not { } s2)
        {
            throw new InvalidOperationException("The scatter of a new observation follows only from unweighted data with degrees of freedom.");
        }

        // the scatter belongs to the same joint estimate as the parameters
        var group = curve.Terms.IsEmpty ? null : curve.Terms[0].Source.Group;
        var noise = new Source { Variance = Constant(s2), DegreesOfFreedom = DegreesOfFreedom, Group = group };
        return new(curve.Value, curve.Unit, curve.Terms.Add(new(noise, Expression.Constant(Rational.One))), curve.Links);
    }

    private Rational Read(IQuantityConvertible x)
    {
        var (value, unit) = Measured.Read(x);
        return unit.Dimensions == _xDimensions
            ? Measured.Number(value)
            : throw new DimensionalAnalysisException($"x = {x.ToQuantity()} is not of the dimension of the x data.");
    }

    private Measured At(Rational x)
    {
        var terms = new List<(Expression, ImmutableArray<Term>)>();
        ImmutableArray<Link> links = [];
        for (int j = 0; j < Parameters.Length; j++)
        {
            var gradient = _problem.Gradient[j];
            for (int k = 0; k < Parameters.Length; k++)
            {
                gradient = gradient.Substitute(Parameters[k], Constant(_solution.Parameters[k]));
            }

            var (c, _) = FitProblem.Value(gradient, _problem.X, x);
            if (c.IsZero)
            {
                continue;
            }

            var p = this[Parameters[j]];
            terms.Add((Expression.Constant(c), p.Terms));
            links = p.Links;
        }

        var (value, exact) = FitProblem.Value(Model, _problem.X, x);
        return new(exact && IsExact ? Expression.Constant(value) : ConstantExpression.Approximately(value, 12), _yUnit, Measured.Merge([.. terms]), links);
    }

    private Expression Constant(Rational value)
        => _solution.IsExact ? Expression.Constant(value) : ConstantExpression.Approximately(value, 12);

    private int Index(VariableExpression parameter)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        for (int j = 0; j < Parameters.Length; j++)
        {
            if (Parameters[j].Symbol == parameter.Symbol)
            {
                return j;
            }
        }

        throw new KeyNotFoundException($"{parameter} is no parameter of this fit.");
    }

    /// <summary>The status and one line per parameter.</summary>
    public override string ToString()
    {
        var text = new StringBuilder($"{Status}, {DegreesOfFreedom} degrees of freedom");
        for (int j = 0; j < Parameters.Length; j++)
        {
            text.Append(CultureInfo.InvariantCulture, $"\n  {Parameters[j]} = ");
            text.Append(_parameters[j]?.ToString() ?? (_solution.Identified[j] ? Value(Parameters[j]).ToString() : "not determined"));
        }

        return text.ToString();
    }
}
