namespace AxiomSharp.Earth;

/// <summary>A limiting form of the dispersion relation and its error for a given wave.</summary>
/// <param name="Length">The length the limit gives for the period.</param>
/// <param name="PhaseSpeed">The phase speed of the limit.</param>
/// <param name="RelativeError">The limit divided by the true value, minus one, for length and phase speed.
/// Both limits are at least the true value ($\tanh x\le\min(1,x)$ for $x\ge0$), so this is never negative: a difference
/// below the precision of the length comes out as 0.</param>
public sealed record WaveLimit(SiResult<Length> Length, SiResult<Speed> PhaseSpeed, Rational RelativeError);

/// <summary>
/// A linear (small-amplitude) gravity wave on water of constant depth $h$: $\omega^2 = gk\tanh kh$ with
/// $k = 2\pi/L$ and $\omega = 2\pi/T$. Without a depth the water is deep, $\omega^2 = gk$.
/// </summary>
public sealed record WaterWave
{
    private WaterWave(Expression length, Expression period, Expression? depth, Expression gravity, bool isExact)
    {
        Length = new(length.Simplify());
        Period = new(period.Simplify());
        Depth = depth is null ? null : new SiResult<Length>(depth);
        Gravity = new(gravity);
        IsExact = isExact;
        Steps.Add("dispersion relation of linear water waves", AngularFrequency.Value, depth is null ? "omega^2 = g k" : "omega^2 = g k tanh(k h)");
    }

    /// <summary>The wavelength $L$.</summary>
    public SiResult<Length> Length { get; }

    /// <summary>The period $T$.</summary>
    public SiResult<Duration> Period { get; }

    /// <summary>The depth $h$; null for deep water.</summary>
    public SiResult<Length>? Depth { get; }

    /// <summary>The acceleration of gravity.</summary>
    public SiResult<Acceleration> Gravity { get; }

    /// <summary>Whether all values are exact formulas; a length found from a period is rounded.</summary>
    public bool IsExact { get; }

    private static Expression TwoPi => Inputs.Number(2) * Expression.Pi;

    /// <summary>The wavenumber $2\pi/L$, in 1/m.</summary>
    public Expression Wavenumber => (TwoPi / Length.Value).Simplify();

    /// <summary>The angular frequency $2\pi/T$.</summary>
    public SiResult<AngularFrequency> AngularFrequency => new((TwoPi / Period.Value).Simplify());

    /// <summary>The phase speed $L/T$.</summary>
    public SiResult<Speed> PhaseSpeed => new((Length.Value / Period.Value).Simplify());

    /// <summary>The group speed $\frac{c}{2}\left(1 + \frac{2kh}{\sinh 2kh}\right)$, in deep water $c/2$.</summary>
    public SiResult<Speed> GroupSpeed
    {
        get
        {
            var half = PhaseSpeed.Value / Inputs.Number(2);
            if (Depth is null)
            {
                return new(half.Simplify());
            }

            var x = Inputs.Number(2) * Wavenumber * Depth.Value;

            // beyond this the correction is far below any precision that can be asked for
            if (EarthMath.IsNumber(x) && x.Evaluate(30) > 1000)
            {
                return new(half.Simplify());
            }

            return new((half * (Inputs.Number(1) + (x / Fn.Sinh(x)))).Simplify());
        }
    }

    // tanh k h, or 1 where the water is deep
    private static Expression Tanh(Expression k, Expression depth)
    {
        var x = (k * depth).Simplify();
        return EarthMath.IsNumber(x) && x.Evaluate(30) > 500 ? Inputs.Number(1) : Fn.Tanh(x);
    }

    /// <summary>The wave with a length, exact.</summary>
    /// <param name="length">The wavelength.</param>
    /// <param name="depth">The depth of the water.</param>
    /// <param name="gravity">The acceleration of gravity; standard gravity if not given.</param>
    public static WaterWave FromLength(Si<Length> length, Si<Length> depth, Si<Acceleration> gravity = default)
    {
        var l = Inputs.Positive(length.Value, "length");
        var h = Inputs.Positive(depth.Value, "depth");
        var g = Inputs.Gravity(gravity);
        var k = TwoPi / l;
        return new(l, TwoPi / Fn.Sqrt(g * k * Tanh(k, h)), h, g, true);
    }

    /// <summary>The deep-water wave with a length, $T = \sqrt{2\pi L/g}$.</summary>
    public static WaterWave DeepFromLength(Si<Length> length, Si<Acceleration> gravity = default)
    {
        var l = Inputs.Positive(length.Value, "length");
        var g = Inputs.Gravity(gravity);
        return new(l, Fn.Sqrt(TwoPi * l / g), null, g, true);
    }

    /// <summary>The deep-water wave with a period, $L = gT^2/(2\pi)$.</summary>
    public static WaterWave DeepFromPeriod(Si<Duration> period, Si<Acceleration> gravity = default)
    {
        var t = Inputs.Positive(period.Value, "period");
        var g = Inputs.Gravity(gravity);
        return new(g * t * t / TwoPi, t, null, g, true);
    }

    /// <summary>The wave with a period on water of a depth: the length solves the dispersion relation.</summary>
    /// <param name="period">The period.</param>
    /// <param name="depth">The depth of the water.</param>
    /// <param name="gravity">The acceleration of gravity; standard gravity if not given.</param>
    /// <param name="digits">The decimals of $kh$ and of the length in metres, 1 to 100.</param>
    public static WaterWave FromPeriod(Si<Duration> period, Si<Length> depth, Si<Acceleration> gravity = default, int digits = RationalMath.DefaultDigits)
    {
        int work = EarthMath.Work(digits) + 10;
        var t = Inputs.Positive(period.Value, "period");
        var h = Inputs.Positive(depth.Value, "depth");
        var g = Inputs.Gravity(gravity);
        var time = EarthMath.Number(t, work, "period");
        var water = EarthMath.Number(h, work, "depth");
        var omega = EarthMath.R(2 * RationalMath.Pi(work) / time, work);
        var a = EarthMath.R(omega * omega * water / EarthMath.Number(g, work, "gravity"), work);
        if (a < EarthMath.Tiny(digits / 2 + 6) || a > 1_000_000)
        {
            throw new ArgumentOutOfRangeException(nameof(period), "The period is too extreme for this depth: use a limit of the dispersion relation or more digits.");
        }

        var x = Solve(a, work);
        var length = 2 * RationalMath.Pi(work) * water / x;
        return new(EarthMath.Rounded(length, digits), t, h, g, false);
    }

    // x tanh x = a; the root lies between a and a + sqrt(a)
    private static Rational Solve(Rational a, int work)
    {
        var low = a;
        var high = EarthMath.R(a + EarthMath.Sqrt(a, work) + EarthMath.Tiny(work - 8), work);
        var x = a > 1 ? a : EarthMath.Sqrt(a, work);
        for (int i = 0; i < 20 * work; i++)
        {
            var tanh = x > 3 * work ? Rational.One : RationalMath.Tanh(x, work);
            var value = EarthMath.R((x * tanh) - a, work);
            (low, high) = value.Sign < 0 ? (x, high) : (low, x);
            var next = EarthMath.R(x - (value / (tanh + (x * (1 - (tanh * tanh))))), work);
            if (next <= low || next >= high)
            {
                next = EarthMath.R((low + high) / 2, work);
            }

            if (EarthMath.Negligible((next - x) / (1 + a), work))
            {
                return next;
            }

            x = next;
        }

        throw new InvalidOperationException("The wavelength did not converge.");
    }

    /// <summary>The depth on which a wave of a period has a length, $h = \operatorname{artanh}(\omega^2/(gk))/k$.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The length is at least the deep-water length or more than it allows.</exception>
    public static SiResult<Length> DepthFor(Si<Duration> period, Si<Length> length, Si<Acceleration> gravity = default)
    {
        var k = TwoPi / Inputs.Positive(length.Value, "length");
        var omega = TwoPi / Inputs.Positive(period.Value, "period");
        var ratio = (omega * omega / (Inputs.Gravity(gravity) * k)).Simplify();
        if (EarthMath.IsNumber(ratio) && ratio.Evaluate(60) >= Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(length), "No depth gives this length: it is not shorter than the deep-water length of the period.");
        }

        var depth = (Fn.Atanh(ratio) / k).Simplify();
        Steps.Add("solve omega^2 = g k tanh(k h) for the depth", depth, "dispersion relation");
        return new(depth);
    }

    /// <summary>What the deep-water relation would give for the period.</summary>
    /// <param name="digits">The decimals of the error.</param>
    public WaveLimit DeepWaterLimit(int digits = RationalMath.DefaultDigits) =>
        Limit(Gravity.Value * Period.Value * Period.Value / TwoPi, digits);

    /// <summary>What the shallow-water relation, $c = \sqrt{gh}$, would give for the period.</summary>
    /// <param name="digits">The decimals of the error.</param>
    /// <exception cref="InvalidOperationException">The wave is on deep water.</exception>
    public WaveLimit ShallowWaterLimit(int digits = RationalMath.DefaultDigits) =>
        Depth is null
            ? throw new InvalidOperationException("A deep-water wave has no depth for the shallow-water limit.")
            : Limit(Period.Value * Fn.Sqrt(Gravity.Value * Depth.Value), digits);

    private WaveLimit Limit(Expression length, int digits)
    {
        int work = EarthMath.Work(digits);
        var error = (EarthMath.Number(length, work, "limit") / EarthMath.Number(Length.Value, work, "length")) - 1;
        var limit = length.Simplify();
        Steps.Add("length of the limiting form of the dispersion relation for this period", limit, "limit");
        return new(new(limit), new((length / Period.Value).Simplify()), RationalMath.Round(error.Sign < 0 ? Rational.Zero : error, digits));
    }
}
