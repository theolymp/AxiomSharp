namespace AxiomSharp.Earth;

/// <summary>The albedo of a planet as a function of its temperature: constant, or a linear ramp from an icy to an ice-free value.</summary>
public sealed record Albedo
{
    private Albedo(Rational cold, Rational warm, Rational coldTemperature, Rational warmTemperature)
    {
        Cold = cold;
        Warm = warm;
        ColdTemperature = coldTemperature;
        WarmTemperature = warmTemperature;
    }

    /// <summary>The albedo below <see cref="ColdTemperature"/>.</summary>
    public Rational Cold { get; }

    /// <summary>The albedo above <see cref="WarmTemperature"/>.</summary>
    public Rational Warm { get; }

    /// <summary>The temperature in kelvin where the ramp starts.</summary>
    public Rational ColdTemperature { get; }

    /// <summary>The temperature in kelvin where the ramp ends.</summary>
    public Rational WarmTemperature { get; }

    /// <summary>The same albedo at every temperature.</summary>
    public static Albedo Constant(Rational value)
    {
        Check(value, nameof(value));
        return new(value, value, Rational.Zero, Rational.Zero);
    }

    /// <summary>An albedo that falls linearly between two temperatures, as ice melts.</summary>
    /// <param name="cold">The albedo of the cold planet.</param>
    /// <param name="warm">The albedo of the warm planet, at most <paramref name="cold"/>.</param>
    /// <param name="coldTemperature">Below this the albedo is <paramref name="cold"/>.</param>
    /// <param name="warmTemperature">Above this the albedo is <paramref name="warm"/>.</param>
    public static Albedo Ramp(Rational cold, Rational warm, Si<Temperature> coldTemperature, Si<Temperature> warmTemperature)
    {
        Check(cold, nameof(cold));
        Check(warm, nameof(warm));
        var low = EarthMath.Number(Inputs.Positive(coldTemperature.Value, "temperature"), 40, "temperature");
        var high = EarthMath.Number(Inputs.Positive(warmTemperature.Value, "temperature"), 40, "temperature");
        if (warm > cold)
        {
            throw new ArgumentException("The warm planet must not reflect more than the cold one.", nameof(warm));
        }

        if (high <= low)
        {
            throw new ArgumentException("The ramp ends above the temperature where it starts.", nameof(warmTemperature));
        }

        return new(cold, warm, low, high);
    }

    /// <summary>The albedo at a temperature in kelvin.</summary>
    public Rational At(Rational temperature) =>
        Cold == Warm || temperature <= ColdTemperature ? Cold
        : temperature >= WarmTemperature ? Warm
        : Cold - (Slope * (temperature - ColdTemperature));

    // the fall of the albedo per kelvin on the ramp
    internal Rational Slope => Cold == Warm ? Rational.Zero : (Cold - Warm) / (WarmTemperature - ColdTemperature);

    private static void Check(Rational value, string name)
    {
        if (value.Sign < 0 || value >= Rational.One)
        {
            throw new ArgumentOutOfRangeException(name, "An albedo lies in [0, 1).");
        }
    }
}

/// <summary>What happens near an equilibrium temperature after a small disturbance.</summary>
public enum ClimateStability
{
    /// <summary>Not decided: two equilibria touch within the working precision.</summary>
    Undecided,

    /// <summary>The disturbance decays.</summary>
    Stable,

    /// <summary>The disturbance grows.</summary>
    Unstable,
}

/// <summary>A temperature at which absorbed and emitted radiation balance.</summary>
/// <param name="Temperature">The temperature.</param>
/// <param name="IsExact">Whether it is an exact formula; on the ramp it is rounded.</param>
/// <param name="Stability">What happens after a small disturbance.</param>
public sealed record ClimateEquilibrium(SiResult<Temperature> Temperature, bool IsExact, ClimateStability Stability);

/// <summary>A point where the solar constant turns back along the curve of equilibria.</summary>
/// <param name="Temperature">The temperature.</param>
/// <param name="SolarConstant">The solar constant there.</param>
public sealed record ClimateFold(SiResult<Temperature> Temperature, SiResult<Intensity> SolarConstant);

/// <summary>
/// The range of solar constants with a cold and a warm climate. Above <see cref="Upper"/> only the warm one is left, below
/// <see cref="Lower"/> only the cold one.
/// </summary>
/// <param name="Upper">The fold where the cold climate ends.</param>
/// <param name="Lower">The fold where the warm climate ends.</param>
public sealed record HysteresisLoop(ClimateFold Upper, ClimateFold Lower);

/// <summary>
/// The zero-dimensional energy balance of a planet: it absorbs $\frac{S}{4}(1-\alpha(T))$ and emits
/// $\varepsilon\sigma T^4$ per unit area, with the Stefan-Boltzmann constant $\sigma = \frac{2\pi^5k^4}{15h^3c^2}$.
/// </summary>
public sealed record EnergyBalance
{
    /// <summary>The balance.</summary>
    /// <param name="solarConstant">The radiation per area at the distance of the planet, in W/m².</param>
    /// <param name="albedo">The reflected fraction.</param>
    /// <param name="emissivity">The effective emissivity in $(0, 1]$; less than one stands for a greenhouse effect.</param>
    public EnergyBalance(Si<Intensity> solarConstant, Albedo albedo, Rational emissivity)
    {
        ArgumentNullException.ThrowIfNull(albedo);
        if (emissivity.Sign <= 0 || emissivity > Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(emissivity), "The emissivity lies in (0, 1].");
        }

        SolarConstant = new(Inputs.Positive(solarConstant.Value, "solar constant"));
        Albedo = albedo;
        Emissivity = emissivity;
    }

    /// <summary>The solar constant.</summary>
    public SiResult<Intensity> SolarConstant { get; }

    /// <summary>The albedo.</summary>
    public Albedo Albedo { get; }

    /// <summary>The emissivity.</summary>
    public Rational Emissivity { get; }

    /// <summary>The Stefan-Boltzmann constant in W m⁻² K⁻⁴, exact.</summary>
    public static Expression StefanBoltzmannConstant =>
        EarthMath.Constant(2 * Power(PhysicalConstants.Boltzmann, 4) / (15 * Power(PhysicalConstants.Planck, 3) * Power(PhysicalConstants.SpeedOfLight, 2)))
        * Expression.Pow(Expression.Pi, Inputs.Number(5));

    private static Rational Power(Rational value, int exponent)
    {
        var result = Rational.One;
        for (int i = 0; i < exponent; i++)
        {
            result *= value;
        }

        return result;
    }

    // the temperature of a planet with a constant albedo
    private Expression Outer(Rational albedo) => Expression.Pow(
        SolarConstant.Value * EarthMath.Constant(1 - albedo) / (EarthMath.Constant(4 * Emissivity) * StefanBoltzmannConstant),
        EarthMath.Constant(new Rational(1, 4)));

    /// <summary>All equilibrium temperatures, the coldest first.</summary>
    /// <param name="digits">The decimals of kelvin of the temperatures on the ramp, 1 to 100.</param>
    public IReadOnlyList<ClimateEquilibrium> Equilibria(int digits = RationalMath.DefaultDigits)
    {
        int work = EarthMath.Work(digits) + 20;
        var found = new List<ClimateEquilibrium>();
        var cold = Outer(Albedo.Cold);
        if (Albedo.Cold == Albedo.Warm)
        {
            Steps.Add("absorbed radiation S (1 - a) / 4 equals emitted radiation", cold, "energy balance");
            return [new(new(cold), true, ClimateStability.Stable)];
        }

        if (cold.Evaluate(work) <= Albedo.ColdTemperature)
        {
            found.Add(new(new(cold), true, ClimateStability.Stable));
        }

        OnRamp(found, digits, work);
        var warm = Outer(Albedo.Warm);
        if (warm.Evaluate(work) >= Albedo.WarmTemperature)
        {
            found.Add(new(new(warm), true, ClimateStability.Stable));
        }

        Steps.Add("absorbed radiation S (1 - a(T)) / 4 equals emitted radiation", SolarConstant.Value, "energy balance");
        return found;
    }

    // on the ramp the net flux S (c + b T) / 4 - eps sigma T^4 is concave: at most one zero on each side of its maximum
    private void OnRamp(List<ClimateEquilibrium> found, int digits, int work)
    {
        var solar = EarthMath.Number(SolarConstant.Value, work, "solar constant");
        var sigma = EarthMath.R(StefanBoltzmannConstant.Evaluate(work + 10), work + 10);
        var slope = Albedo.Slope;
        var constant = 1 - Albedo.Cold - (slope * Albedo.ColdTemperature);
        var emission = Emissivity * sigma;
        Rational Net(Rational t)
        {
            var square = EarthMath.R(t * t, work);
            return EarthMath.R((solar * (constant + (slope * t)) / 4) - (emission * square * square), work);
        }

        var peak = RationalMath.Round(RationalMath.Root(EarthMath.R(solar * slope / (16 * emission), work), 3, work), work);
        var (low, high) = (Albedo.ColdTemperature, Albedo.WarmTemperature);
        var middle = peak < low ? low : peak > high ? high : peak;
        if (middle > low && middle < high && EarthMath.Negligible(Net(middle), work - 10))
        {
            found.Add(new(new(EarthMath.Rounded(middle, digits)), false, ClimateStability.Undecided));
            return;
        }

        Piece(low, middle, ClimateStability.Unstable);
        Piece(middle, high, ClimateStability.Stable);

        void Piece(Rational from, Rational to, ClimateStability stability)
        {
            if (to <= from || Net(from).Sign * Net(to).Sign >= 0)
            {
                return;
            }

            int sign = Net(from).Sign;
            var width = EarthMath.Tiny(digits + 3);
            while (to - from > width)
            {
                var half = EarthMath.R((from + to) / 2, work);
                (from, to) = Net(half).Sign == sign ? (half, to) : (from, half);
            }

            found.Add(new(new(EarthMath.Rounded((from + to) / 2, digits)), false, stability));
        }
    }

    /// <summary>
    /// The hysteresis of the climate as the solar constant changes, from the albedo and the emissivity alone; null where
    /// every solar constant has one equilibrium.
    /// </summary>
    public HysteresisLoop? Hysteresis()
    {
        var slope = Albedo.Slope;
        if (slope.IsZero)
        {
            return null;
        }

        var constant = 1 - Albedo.Cold - (slope * Albedo.ColdTemperature);
        var start = Albedo.ColdTemperature;

        // S(T) = 4 eps sigma T^4 / (c + b T) falls on the ramp where 4 c + 3 b T < 0
        if ((4 * constant) + (3 * slope * start) >= Rational.Zero)
        {
            return null;
        }

        var turn = -4 * constant / (3 * slope);
        var end = turn < Albedo.WarmTemperature ? turn : Albedo.WarmTemperature;
        ClimateFold Fold(Rational t) => new(new(EarthMath.Constant(t)), new((
            EarthMath.Constant(4 * Emissivity * Power(t, 4) / (1 - Albedo.At(t))) * StefanBoltzmannConstant).Simplify()));
        return new(Fold(start), Fold(end));
    }

    /// <summary>The same planet under another solar constant.</summary>
    public EnergyBalance WithSolarConstant(Si<Intensity> solarConstant) => new(solarConstant, Albedo, Emissivity);
}
