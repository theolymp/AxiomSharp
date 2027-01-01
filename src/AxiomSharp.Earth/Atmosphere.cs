namespace AxiomSharp.Earth;

/// <summary>
/// A layer of an ideal gas at rest, $dp/dh = -\rho g$, with constant gravity and a temperature that falls linearly,
/// $T = T_b - L(h - h_b)$. Then $p = p_b (T/T_b)^{gM/(RL)}$, and for $L = 0$ (isothermal) $p = p_b e^{-gM(h-h_b)/(RT_b)}$;
/// the density is $\rho = pM/(RT)$. All values are exact formulas.
/// </summary>
public sealed record AtmosphereLayer
{
    /// <summary>The layer given by its values at the base.</summary>
    /// <param name="basePressure">The pressure at the base.</param>
    /// <param name="baseTemperature">The temperature at the base; a plain number is in kelvin.</param>
    /// <param name="lapseRate">The fall of temperature with height, such as <c>6.5m.KelvinsPerKilometer()</c>; zero for an isothermal layer, negative in an inversion.</param>
    /// <param name="molarMass">The molar mass of the gas.</param>
    /// <param name="baseHeight">The height of the base; zero if not given.</param>
    /// <param name="gravity">The acceleration of gravity; standard gravity if not given.</param>
    public AtmosphereLayer(Si<Pressure> basePressure, Si<Temperature> baseTemperature, Si<LapseRate> lapseRate, Si<MolarMass> molarMass,
        Si<Length> baseHeight = default, Si<Acceleration> gravity = default)
    {
        BasePressure = new(Inputs.Positive(basePressure.Value, "pressure"));
        BaseTemperature = new(Inputs.Positive(baseTemperature.Value, "temperature"));
        LapseRate = new(lapseRate.Value.Simplify());
        MolarMass = new(Inputs.Positive(molarMass.Value, "molar mass"));
        BaseHeight = new((baseHeight.ValueOrNull ?? Inputs.Number(0)).Simplify());
        Gravity = new(Inputs.Gravity(gravity));
    }

    /// <summary>The pressure at the base.</summary>
    public SiResult<Pressure> BasePressure { get; }

    /// <summary>The temperature at the base.</summary>
    public SiResult<Temperature> BaseTemperature { get; }

    /// <summary>The lapse rate.</summary>
    public SiResult<LapseRate> LapseRate { get; }

    /// <summary>The molar mass of the gas.</summary>
    public SiResult<MolarMass> MolarMass { get; }

    /// <summary>The height of the base.</summary>
    public SiResult<Length> BaseHeight { get; }

    /// <summary>The acceleration of gravity.</summary>
    public SiResult<Acceleration> Gravity { get; }

    /// <summary>Whether the temperature is the same at every height (a lapse rate with letters counts as not zero).</summary>
    public bool IsIsothermal => LapseRate.Value is var l && EarthMath.IsNumber(l) && EarthMath.Negligible(l.Evaluate(60), 60);

    private Expression Pb => BasePressure.Value;

    private Expression Tb => BaseTemperature.Value;

    private Expression L => LapseRate.Value;

    // g M / R, in K/m
    private Expression Weight => Gravity.Value * MolarMass.Value / Inputs.GasConstant;

    /// <summary>The scale height $RT_b/(gM)$.</summary>
    public SiResult<Length> ScaleHeight => new((Tb / Weight).Simplify());

    /// <summary>The temperature at a height.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The temperature there would not be positive: the layer ends below.</exception>
    public SiResult<Temperature> TemperatureAt(Si<Length> height)
    {
        var temperature = Inputs.Positive(Tb - (L * (height.Value - BaseHeight.Value)), "temperature");
        Steps.Add("the temperature falls linearly with height: T = T_b - L (h - h_b)", temperature, "lapse rate");
        return new(temperature);
    }

    /// <summary>The pressure at a height.</summary>
    public SiResult<Pressure> PressureAt(Si<Length> height)
    {
        var pressure = IsIsothermal
            ? Pb * Fn.Exp(-Weight * (height.Value - BaseHeight.Value) / Tb)
            : Pb * Expression.Pow(TemperatureAt(height).Value / Tb, Weight / L);
        pressure = pressure.Simplify();
        Steps.Add("hydrostatic balance of an ideal gas with a linear temperature", pressure, IsIsothermal ? "barometric formula" : "polytropic layer");
        return new(pressure);
    }

    /// <summary>The density at a height.</summary>
    public SiResult<MassDensity> DensityAt(Si<Length> height)
    {
        var density = (PressureAt(height).Value * MolarMass.Value / (Inputs.GasConstant * TemperatureAt(height).Value)).Simplify();
        Steps.Add("ideal gas: density = p M / (R T)", density, "ideal gas law");
        return new(density);
    }

    /// <summary>The height at which the temperature has a value.</summary>
    /// <exception cref="InvalidOperationException">The layer is isothermal.</exception>
    public SiResult<Length> HeightForTemperature(Si<Temperature> temperature)
    {
        var t = Inputs.Positive(temperature.Value, "temperature");
        if (IsIsothermal)
        {
            throw new InvalidOperationException("In an isothermal layer the temperature does not determine the height.");
        }

        var height = (BaseHeight.Value + ((Tb - t) / L)).Simplify();
        Steps.Add("solve T = T_b - L (h - h_b) for the height", height, "lapse rate");
        return new(height);
    }

    /// <summary>The height at which the pressure has a value.</summary>
    public SiResult<Length> HeightForPressure(Si<Pressure> pressure)
    {
        var ratio = Inputs.Positive(pressure.Value, "pressure") / Pb;
        var height = IsIsothermal
            ? BaseHeight.Value - (Tb / Weight * Fn.Ln(ratio))
            : BaseHeight.Value + (Tb / L * (Inputs.Number(1) - Expression.Pow(ratio, L / Weight)));
        height = height.Simplify();
        Steps.Add("solve the pressure law for the height", height, IsIsothermal ? "barometric formula" : "polytropic layer");
        return new(height);
    }

    /// <summary>The height at which the density has a value.</summary>
    /// <exception cref="InvalidOperationException">The density is the same everywhere: the lapse rate is $gM/R$.</exception>
    public SiResult<Length> HeightForDensity(Si<MassDensity> density)
    {
        var ratio = Inputs.Positive(density.Value, "density") * Inputs.GasConstant * Tb / (Pb * MolarMass.Value);
        if (IsIsothermal)
        {
            var isothermal = (BaseHeight.Value - (Tb / Weight * Fn.Ln(ratio))).Simplify();
            Steps.Add("solve the density law for the height", isothermal, "barometric formula");
            return new(isothermal);
        }

        var rest = (Weight - L).Simplify();
        if (EarthMath.IsNumber(rest) && EarthMath.Negligible(rest.Evaluate(60), 60))
        {
            throw new InvalidOperationException("With the lapse rate g M / R the density is the same at every height.");
        }

        var height = (BaseHeight.Value + (Tb / L * (Inputs.Number(1) - Expression.Pow(ratio, L / rest)))).Simplify();
        Steps.Add("solve the density law for the height", height, "polytropic layer");
        return new(height);
    }

    /// <summary>The layer that starts at a height of this one, with the pressure and temperature reached there.</summary>
    /// <param name="height">The height of the new base.</param>
    /// <param name="lapseRate">The lapse rate from there on.</param>
    public AtmosphereLayer Above(Si<Length> height, Si<LapseRate> lapseRate) =>
        new(PressureAt(height), TemperatureAt(height).Value, lapseRate, MolarMass, height, Gravity);
}

/// <summary>The coefficients of the Magnus formula for the saturation pressure, $\ln(e_s/e_0) = b t/(c + t)$ with the temperature $t$ in degrees Celsius. They are fitted to measurements and come from the caller.</summary>
public sealed record MagnusCoefficients
{
    /// <summary>The coefficients.</summary>
    /// <param name="b">The dimensionless factor $b$.</param>
    /// <param name="c">The temperature $c$, in kelvin.</param>
    public MagnusCoefficients(Rational b, Si<TemperatureInterval> c)
    {
        if (b.Sign <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(b), "The factor b must be positive.");
        }

        B = b;
        C = new(Inputs.Positive(c.Value, "temperature c"));
    }

    /// <summary>The factor $b$.</summary>
    public Rational B { get; }

    /// <summary>The temperature $c$.</summary>
    public SiResult<TemperatureInterval> C { get; }

    private static Expression Zero => EarthMath.Constant(new Rational(27_315, 100));

    // b t / (c + t), refused at and below the pole of the formula
    private Expression Exponent(Si<Temperature> temperature)
    {
        var t = Inputs.Positive(temperature.Value, "temperature") - Zero;
        var denominator = Inputs.Positive(C.Value + t, "temperature above the range of the Magnus formula, c + t,");
        return EarthMath.Constant(B) * t / denominator;
    }

    /// <summary>The dew point of air with a temperature and a relative humidity in $(0, 1]$.</summary>
    public SiResult<Temperature> DewPoint(Si<Temperature> temperature, Expression relativeHumidity)
    {
        var humidity = Inputs.Positive(relativeHumidity, "relative humidity");
        if (EarthMath.IsNumber(humidity) && humidity.Evaluate(60) > Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(relativeHumidity), "The relative humidity is at most 1.");
        }

        var gamma = Fn.Ln(humidity) + Exponent(temperature);
        var denominator = Inputs.Positive(EarthMath.Constant(B) - gamma, "dew point denominator b - gamma");
        var dewPoint = (Zero + (C.Value * gamma / denominator)).Simplify();
        Steps.Add("the Magnus formula gives the dew point c g/(b - g) with g = ln(humidity) + b t/(c + t)", dewPoint, "Magnus formula");
        return new(dewPoint);
    }

    /// <summary>The relative humidity of air with a temperature and a dew point.</summary>
    public Expression RelativeHumidity(Si<Temperature> temperature, Si<Temperature> dewPoint)
    {
        var humidity = Fn.Exp(Exponent(dewPoint) - Exponent(temperature)).Simplify();
        Steps.Add("ratio of the saturation pressures at the dew point and at the temperature", humidity, "Magnus formula");
        return humidity;
    }
}

/// <summary>The horizontal wind in which the Coriolis force balances the pressure gradient.</summary>
/// <param name="East">The speed towards the east, $-\frac{1}{\rho f}\,\partial p/\partial y$.</param>
/// <param name="North">The speed towards the north, $\frac{1}{\rho f}\,\partial p/\partial x$.</param>
/// <param name="Conditions">What was assumed of the letters.</param>
public sealed record WindVector(SiResult<Speed> East, SiResult<Speed> North, IReadOnlyList<string> Conditions)
{
    /// <inheritdoc/>
    public override string ToString() =>
        $"east {East.Value} m/s, north {North.Value} m/s" + (Conditions.Count == 0 ? "" : $" if {string.Join(" and ", Conditions)}");
}

/// <summary>Processes of dry air and the balance of forces in the atmosphere. Measured values come from the caller.</summary>
public static class Atmosphere
{
    /// <summary>The dry adiabatic lapse rate $\Gamma = gM/c_p$.</summary>
    /// <param name="molarMass">The molar mass of the gas.</param>
    /// <param name="heatCapacity">The molar heat capacity at constant pressure.</param>
    /// <param name="gravity">The acceleration of gravity; standard gravity if not given.</param>
    public static SiResult<LapseRate> DryAdiabaticLapseRate(Si<MolarMass> molarMass, Si<MolarHeatCapacity> heatCapacity, Si<Acceleration> gravity = default)
    {
        var rate = (Inputs.Gravity(gravity) * Inputs.Positive(molarMass.Value, "molar mass") / Inputs.Positive(heatCapacity.Value, "heat capacity")).Simplify();
        Steps.Add("rising dry air without heat exchange cools by g M / c_p", rate, "dry adiabatic lapse rate");
        return new(rate);
    }

    /// <summary>The potential temperature $\theta = T (p_0/p)^{R/c_p}$: the temperature after a dry adiabatic change to the pressure $p_0$.</summary>
    public static SiResult<Temperature> PotentialTemperature(Si<Temperature> temperature, Si<Pressure> pressure, Si<Pressure> referencePressure, Si<MolarHeatCapacity> heatCapacity)
    {
        var ratio = Inputs.Positive(referencePressure.Value, "reference pressure") / Inputs.Positive(pressure.Value, "pressure");
        var exponent = Inputs.GasConstant / Inputs.Positive(heatCapacity.Value, "heat capacity");
        var potential = (Inputs.Positive(temperature.Value, "temperature") * Expression.Pow(ratio, exponent)).Simplify();
        Steps.Add("adiabatic change to the reference pressure: T (p_0/p)^(R/c_p)", potential, "Poisson equation");
        return new(potential);
    }

    /// <summary>The temperature at a pressure of air with a potential temperature.</summary>
    public static SiResult<Temperature> TemperatureFromPotential(Si<Temperature> potentialTemperature, Si<Pressure> pressure, Si<Pressure> referencePressure, Si<MolarHeatCapacity> heatCapacity) =>
        PotentialTemperature(potentialTemperature, referencePressure, pressure, heatCapacity);

    /// <summary>The Coriolis parameter $f = 2\Omega\sin\varphi$.</summary>
    /// <param name="latitude">The latitude.</param>
    /// <param name="rotationRate">The angular speed $\Omega$ of the planet.</param>
    public static SiResult<AngularFrequency> CoriolisParameter(Si<Angle> latitude, Si<AngularFrequency> rotationRate)
    {
        var phi = new GeodeticPoint(latitude, 0).Latitude.Value;
        var f = (Inputs.Number(2) * Inputs.Positive(rotationRate.Value, "rotation rate") * Fn.Sin(phi)).Simplify();
        Steps.Add("Coriolis parameter f = 2 Omega sin(latitude)", f, "rotating frame");
        return new(f);
    }

    /// <summary>The latitude with a Coriolis parameter, $\varphi = \arcsin\frac{f}{2\Omega}$.</summary>
    /// <exception cref="ArgumentOutOfRangeException">$|f|$ is larger than $2\Omega$.</exception>
    public static SiResult<Angle> LatitudeForCoriolisParameter(Si<AngularFrequency> parameter, Si<AngularFrequency> rotationRate)
    {
        var ratio = (parameter.Value / (Inputs.Number(2) * Inputs.Positive(rotationRate.Value, "rotation rate"))).Simplify();
        if (EarthMath.IsNumber(ratio) && Rational.Abs(ratio.Evaluate(60)) > Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(parameter), "No latitude has a Coriolis parameter larger than twice the rotation rate.");
        }

        var latitude = Fn.Asin(ratio).Simplify();
        Steps.Add("solve f = 2 Omega sin(latitude) for the latitude", latitude, "rotating frame");
        return new(latitude);
    }

    // the Coriolis parameter and the conditions under which the balance can be divided by it
    private static (Expression F, IReadOnlyList<string> Conditions) Balance(Si<Angle> latitude, Si<AngularFrequency> rotationRate)
    {
        var f = CoriolisParameter(latitude, rotationRate).Value;
        if (!EarthMath.IsNumber(f))
        {
            return (f, [$"{f} is not zero"]);
        }

        return EarthMath.Negligible(f.Evaluate(60), 60)
            ? throw new ArgumentOutOfRangeException(nameof(latitude), "At the equator the Coriolis parameter is zero: there is no geostrophic balance.")
            : (f, []);
    }

    /// <summary>The geostrophic wind of a horizontal pressure gradient.</summary>
    /// <param name="eastGradient">$\partial p/\partial x$, towards the east.</param>
    /// <param name="northGradient">$\partial p/\partial y$, towards the north.</param>
    /// <param name="density">The density of the air.</param>
    /// <param name="latitude">The latitude, not the equator.</param>
    /// <param name="rotationRate">The angular speed of the planet.</param>
    public static WindVector GeostrophicWind(Si<PressureGradient> eastGradient, Si<PressureGradient> northGradient, Si<MassDensity> density,
        Si<Angle> latitude, Si<AngularFrequency> rotationRate)
    {
        var (f, conditions) = Balance(latitude, rotationRate);
        var mass = Inputs.Positive(density.Value, "density") * f;
        var east = (-northGradient.Value / mass).Simplify();
        var north = (eastGradient.Value / mass).Simplify();
        Steps.Add("the Coriolis force balances the pressure gradient", east, "geostrophic balance");
        return new(new(east), new(north), conditions);
    }

    /// <summary>The pressure gradient that balances a wind: $\partial p/\partial x = \rho f v$, $\partial p/\partial y = -\rho f u$.</summary>
    public static (SiResult<PressureGradient> East, SiResult<PressureGradient> North) PressureGradientFor(Si<Speed> eastWind, Si<Speed> northWind,
        Si<MassDensity> density, Si<Angle> latitude, Si<AngularFrequency> rotationRate)
    {
        var mass = Inputs.Positive(density.Value, "density") * CoriolisParameter(latitude, rotationRate).Value;
        return (new((mass * northWind.Value).Simplify()), new((-mass * eastWind.Value).Simplify()));
    }
}
