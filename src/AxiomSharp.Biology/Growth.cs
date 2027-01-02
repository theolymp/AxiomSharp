using AxiomSharp.Calculus;
using AxiomSharp.Dynamics;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Biology;

/// <summary>
/// Logistic growth $x' = r x (1 - x/K)$ with the solution $x(t) = K/(1 + (K/x_0 - 1) e^{-rt})$. Populations are plain
/// numbers, times are seconds, the rate is per second.
/// </summary>
public sealed class LogisticGrowth
{
    /// <summary>Growth with rate $r$ and capacity $K$ from the initial size $x_0$.</summary>
    /// <param name="rate">$r > 0$ in 1/s.</param>
    /// <param name="capacity">$K > 0$.</param>
    /// <param name="initial">$x_0 > 0$.</param>
    public LogisticGrowth(Si<Frequency> rate, Expression capacity, Expression initial)
    {
        Rate = BiologyMath.Positive(rate.Value, nameof(rate), "The growth rate");
        Capacity = BiologyMath.Positive(capacity, nameof(capacity), "The capacity");
        Initial = BiologyMath.Positive(initial, nameof(initial), "The initial size");
    }

    /// <summary>$r$ in 1/s.</summary>
    public Expression Rate { get; }

    /// <summary>$K$.</summary>
    public Expression Capacity { get; }

    /// <summary>$x_0$.</summary>
    public Expression Initial { get; }

    /// <summary>The differential equation with the given state variable.</summary>
    public DynamicalSystem Equation(VariableExpression size)
    {
        ArgumentNullException.ThrowIfNull(size);
        return new DynamicalSystem((size, Rate * size * (1 - size / Capacity)));
    }

    /// <summary>The size after a time $t \ge 0$.</summary>
    /// <param name="time">Seconds.</param>
    public Expression At(Si<Duration> time)
    {
        var t = BiologyMath.NotNegative(time.Value, nameof(time), "The time");
        var size = (Capacity / (1 + (Capacity / Initial - 1) * Expression.Exp(-Rate * t))).Simplify();
        Steps.Add("separation of variables gives x = K/(1 + (K/x0 - 1) e^(-rt))", size, "logistic growth");
        return size;
    }

    /// <summary>The time at which the size $x$ is reached: $t = \ln\frac{x (K - x_0)}{x_0 (K - x)} / r$.</summary>
    /// <exception cref="ArgumentException">The size is never reached.</exception>
    public SiResult<Duration> TimeTo(Expression size)
    {
        var x = BiologyMath.Positive(size, nameof(size), "The size");
        if (BiologyMath.IsZero(x - Initial))
        {
            return new(0);
        }

        return new((Fn.Ln(Odds(Capacity, Initial, x)) / Rate).Simplify());
    }

    // e^{rt} = x (K - x0) / (x0 (K - x)) > 1 exactly for the sizes after the start and before the capacity
    private static Expression Odds(Expression capacity, Expression initial, Expression size)
    {
        if (BiologyMath.IsZero(size - capacity) || BiologyMath.IsZero(initial - capacity))
        {
            throw new ArgumentException($"The size {size} is never reached from {initial} with capacity {capacity}.", nameof(size));
        }

        var odds = BiologyMath.Normal(size * (capacity - initial) / (initial * (capacity - size)));
        return BiologyMath.Sign(odds - 1) is -1 or 0
            ? throw new ArgumentException($"The size {size} is never reached from {initial} with capacity {capacity}.", nameof(size))
            : odds;
    }

    /// <summary>The growth rate that leads from $x_0$ to $x$ in the time $t$.</summary>
    public static SiResult<Frequency> RateFor(Expression capacity, Expression initial, Si<Duration> time, Expression size)
    {
        var k = BiologyMath.Positive(capacity, nameof(capacity), "The capacity");
        var x0 = BiologyMath.Positive(initial, nameof(initial), "The initial size");
        var t = BiologyMath.Positive(time.Value, nameof(time), "The time");
        var x = BiologyMath.Positive(size, nameof(size), "The size");
        return new((Fn.Ln(Odds(k, x0, x)) / t).Simplify());
    }

    /// <summary>The capacity with which $x_0$ grows to $x$ in the time $t$: $K = x x_0 (1 - E)/(x_0 - x E)$, $E = e^{-rt}$.</summary>
    /// <exception cref="ArgumentException">No positive capacity does: the growth is faster than exponential.</exception>
    public static Expression CapacityFor(Si<Frequency> rate, Expression initial, Si<Duration> time, Expression size)
    {
        var r = BiologyMath.Positive(rate.Value, nameof(rate), "The growth rate");
        var x0 = BiologyMath.Positive(initial, nameof(initial), "The initial size");
        var t = BiologyMath.Positive(time.Value, nameof(time), "The time");
        var x = BiologyMath.Positive(size, nameof(size), "The size");
        var e = Expression.Exp(BiologyMath.Normal(-r * t));
        var denominator = x0 - x * e;
        return denominator.GetVariables().Count == 0 && BiologyMath.Sign(denominator) is not 1
            ? throw new ArgumentException($"No capacity takes {x0} to {x} in {t} s: that is more than exponential growth.", nameof(size))
            : (x * x0 * (1 - e) / denominator).Simplify();
    }

    /// <summary>The initial size that leads to $x$ after the time $t$: $x_0 = x K E/(K - x (1 - E))$, $E = e^{-rt}$.</summary>
    /// <exception cref="ArgumentException">No positive initial size does.</exception>
    public static Expression InitialFor(Si<Frequency> rate, Expression capacity, Si<Duration> time, Expression size)
    {
        var r = BiologyMath.Positive(rate.Value, nameof(rate), "The growth rate");
        var k = BiologyMath.Positive(capacity, nameof(capacity), "The capacity");
        var t = BiologyMath.NotNegative(time.Value, nameof(time), "The time");
        var x = BiologyMath.Positive(size, nameof(size), "The size");
        var e = Expression.Exp(BiologyMath.Normal(-r * t));
        var denominator = k - x * (1 - e);
        return denominator.GetVariables().Count == 0 && BiologyMath.Sign(denominator) is not 1
            ? throw new ArgumentException($"No initial size reaches {x} after {t} s with capacity {k}.", nameof(size))
            : (x * k * e / denominator).Simplify();
    }
}

/// <summary>
/// Prey $x' = \alpha x - \beta x y$ and predator $y' = \delta x y - \gamma y$ of Lotka and Volterra. Along every solution
/// $V = \delta x - \gamma \ln x + \beta y - \alpha \ln y$ is constant, so the orbits around $(\gamma/\delta, \alpha/\beta)$
/// are closed.
/// </summary>
public sealed class PredatorPrey
{
    /// <summary>The model with states $x$ (prey) and $y$ (predator); all rates per second.</summary>
    /// <param name="prey">The number of prey.</param>
    /// <param name="predator">The number of predators.</param>
    /// <param name="preyGrowth">$\alpha$.</param>
    /// <param name="predation">$\beta$, per predator.</param>
    /// <param name="conversion">$\delta$, per prey.</param>
    /// <param name="predatorDeath">$\gamma$.</param>
    public PredatorPrey(VariableExpression prey, VariableExpression predator, Si<Frequency> preyGrowth, Si<Frequency> predation,
        Si<Frequency> conversion, Si<Frequency> predatorDeath)
    {
        ArgumentNullException.ThrowIfNull(prey);
        ArgumentNullException.ThrowIfNull(predator);
        Expression alpha = BiologyMath.Positive(preyGrowth.Value, nameof(preyGrowth), "The growth rate of the prey");
        Expression beta = BiologyMath.Positive(predation.Value, nameof(predation), "The predation rate");
        Expression delta = BiologyMath.Positive(conversion.Value, nameof(conversion), "The conversion rate");
        Expression gamma = BiologyMath.Positive(predatorDeath.Value, nameof(predatorDeath), "The death rate of the predator");
        (Prey, Predator) = (prey, predator);
        Equations = new DynamicalSystem(
            (prey, alpha * prey - beta * prey * predator),
            (predator, delta * prey * predator - gamma * predator));
        Invariant = delta * prey - gamma * Fn.Ln(prey) + beta * predator - alpha * Fn.Ln(predator);
        Equilibrium = (BiologyMath.Normal(gamma / delta), BiologyMath.Normal(alpha / beta));
        _constantRates = !new[] { alpha, beta, delta, gamma }.SelectMany(r => r.GetVariables())
            .Any(name => name == prey.Name || name == predator.Name);
    }

    private readonly bool _constantRates;

    /// <summary>The prey.</summary>
    public VariableExpression Prey { get; }

    /// <summary>The predator.</summary>
    public VariableExpression Predator { get; }

    /// <summary>The differential equations.</summary>
    public DynamicalSystem Equations { get; }

    /// <summary>The function that is constant along every solution; check it with <see cref="Verify"/>.</summary>
    public Expression Invariant { get; }

    /// <summary>The state in which both numbers stay, $(\gamma/\delta, \alpha/\beta)$.</summary>
    public (Expression Prey, Expression Predator) Equilibrium { get; }

    /// <summary>
    /// Differentiates <see cref="Invariant"/> along the flow. The four rates are positive by the model: then
    /// $\partial V/\partial x = \delta - \gamma/x$ vanishes at $x = \gamma/\delta$ only, so $V$ depends on the prey and is a
    /// first integral whenever its derivative along the flow is 0, also with letters for the rates.
    /// </summary>
    public FirstIntegralCheck Verify()
    {
        var check = Equations.Check(Invariant);
        const string Reason = "its derivative along the flow is 0, and with positive rates it depends on the prey and the predator";
        return check is { Verdict: FlowVerdict.Undecided, Rate: ConstantExpression { Value.IsZero: true } } && _constantRates
            ? new(FlowVerdict.Holds, check.Rate, new FirstIntegral(Invariant, Reason), Reason)
            : check;
    }
}
