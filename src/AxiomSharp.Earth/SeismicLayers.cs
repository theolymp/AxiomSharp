namespace AxiomSharp.Earth;

/// <summary>The kind of seismic wave.</summary>
public enum SeismicWave
{
    /// <summary>The compression wave.</summary>
    P = 1,

    /// <summary>The shear wave, which liquids do not carry.</summary>
    S = 2,
}

/// <summary>The path of a wave in a layered earth.</summary>
public enum SeismicPath
{
    /// <summary>Straight through the top layer.</summary>
    Direct = 1,

    /// <summary>Down to an interface and back.</summary>
    Reflected = 2,

    /// <summary>Along an interface at the speed of the layer below it (refracted at the critical angle).</summary>
    Head = 3,
}

/// <summary>Whether a wave reaches a distance.</summary>
public enum ArrivalStatus
{
    /// <summary>No head wave: a layer above the interface is at least as fast as the layer below it.</summary>
    NoCriticalRefraction,

    /// <summary>The distance is shorter than the critical distance of the head wave.</summary>
    BeforeCriticalDistance,

    /// <summary>A layer on the path does not carry this wave.</summary>
    NotCarried,

    /// <summary>The wave arrives.</summary>
    Arrives,
}

/// <summary>A wave at a distance from the source.</summary>
/// <param name="Status">Whether it arrives.</param>
/// <param name="Path">The path.</param>
/// <param name="Along">The layer at whose top the wave is reflected or runs; null for the direct wave.</param>
/// <param name="Time">The travel time; null if the wave does not arrive.</param>
/// <param name="RayParameter">The ray parameter $p = \sin i / v$ in s/m, the same along the whole ray; null if the wave does not arrive.</param>
/// <param name="IsExact">False for a time found numerically.</param>
/// <param name="Conditions">What the letters must satisfy.</param>
public sealed record SeismicArrival(ArrivalStatus Status, SeismicPath Path, SeismicLayer? Along, SiResult<Duration>? Time,
    Expression? RayParameter, bool IsExact, ImmutableArray<Condition> Conditions)
{
    /// <summary>A short text of the result.</summary>
    public override string ToString() => Time is { } time ? $"{Path} wave after {time.Value} s" : $"{Path} wave: {Status}";
}

/// <summary>The distance at which the head wave overtakes the direct wave.</summary>
/// <param name="Status">Whether there is a crossover.</param>
/// <param name="Distance">The distance; null without one.</param>
public sealed record SeismicCrossover(ArrivalStatus Status, SiResult<Length>? Distance);

/// <summary>A flat layer of rock with constant wave speeds. Layers are identified as objects.</summary>
public sealed class SeismicLayer
{
    private SeismicLayer(Expression? thickness, Si<Speed> pSpeed, Si<Speed> sSpeed)
    {
        Thickness = thickness is null ? null : new SiResult<Length>(thickness);
        var p = Inputs.Positive(pSpeed.Value, "P speed");
        var s = Inputs.NotNegative(sSpeed.Value, "S speed");
        var excess = (3 * p * p - 4 * s * s).Simplify();
        if (EarthMath.IsNumber(excess) && excess.Evaluate(60).Sign <= 0)
        {
            throw new ArgumentException($"P speed {p} and S speed {s} give no positive bulk modulus: 3 vP^2 > 4 vS^2 is needed.", nameof(sSpeed));
        }

        (PSpeed, SSpeed) = (new(p), new(s));
    }

    /// <summary>The thickness; null for the half space at the bottom.</summary>
    public SiResult<Length>? Thickness { get; }

    /// <summary>$v_P$.</summary>
    public SiResult<Speed> PSpeed { get; }

    /// <summary>$v_S$; 0 for a liquid.</summary>
    public SiResult<Speed> SSpeed { get; }

    /// <summary>A layer: <c>SeismicLayer.Of(30.Kilometers(), 6000, 3500)</c>; plain speeds are m/s.</summary>
    public static SeismicLayer Of(Si<Length> thickness, Si<Speed> pSpeed, Si<Speed> sSpeed) =>
        new(Inputs.Positive(thickness.Value, "thickness"), pSpeed, sSpeed);

    /// <summary>The half space below the last layer.</summary>
    public static SeismicLayer HalfSpace(Si<Speed> pSpeed, Si<Speed> sSpeed) => new(null, pSpeed, sSpeed);

    /// <summary>The speed of a wave.</summary>
    public SiResult<Speed> SpeedOf(SeismicWave wave) => wave switch
    {
        SeismicWave.P => PSpeed,
        SeismicWave.S => SSpeed,
        _ => throw new ArgumentOutOfRangeException(nameof(wave), $"{wave} is no seismic wave: P or S."),
    };

    /// <inheritdoc/>
    public override string ToString() => $"{(Thickness is null ? "half space" : $"{Thickness.Value} m")}: vP = {PSpeed.Value}, vS = {SSpeed.Value} m/s";
}

/// <summary>
/// Flat layers over a half space, source and receivers at the surface. Distances along the surface, travel times of the direct,
/// reflected and head waves. With constant speeds in each layer, these are all first arrivals.
/// </summary>
public sealed class LayeredEarth
{
    private LayeredEarth(ImmutableArray<SeismicLayer> layers) => Layers = layers;

    /// <summary>The layers from the surface downwards; the last one is the half space.</summary>
    public ImmutableArray<SeismicLayer> Layers { get; }

    /// <summary><c>LayeredEarth.Of(crust, mantle)</c>: at least one layer, then the half space.</summary>
    public static LayeredEarth Of(params ReadOnlySpan<SeismicLayer> layers)
    {
        if (layers.Length < 2)
        {
            throw new ArgumentException("A layered earth needs at least one layer over a half space.", nameof(layers));
        }

        for (int i = 0; i < layers.Length; i++)
        {
            var layer = layers[i] ?? throw new ArgumentNullException(nameof(layers));
            if (layer.Thickness is null != (i == layers.Length - 1))
            {
                throw new ArgumentException("The half space stands last and only there.", nameof(layers));
            }

            if (layers[..i].Contains(layer))
            {
                throw new ArgumentException($"The layer {layer} appears twice: make a layer of its own for each depth.", nameof(layers));
            }
        }

        return new([.. layers]);
    }

    // the number of layers above the interface at the top of the given layer
    private int Above(SeismicLayer? along)
    {
        if (along is null)
        {
            return 1;
        }

        int index = Layers.IndexOf(along);
        return index > 0 ? index
            : throw new ArgumentException($"The layer {along} has no interface above it in this earth.", nameof(along));
    }

    private static Expression Distance(Si<Length> distance) => Inputs.NotNegative(distance.Value, "distance");

    private static Expression Speed(SeismicLayer layer, SeismicWave wave) => layer.SpeedOf(wave).Value;

    private bool Carried(int count, SeismicWave wave) =>
        Layers.Take(count).All(l => !(EarthMath.IsNumber(Speed(l, wave)) && Speed(l, wave).Evaluate(30).Sign == 0));

    private static SeismicArrival Missing(ArrivalStatus status, SeismicPath path, SeismicLayer? along) =>
        new(status, path, along, null, null, true, []);

    /// <summary>The direct wave $t = x/v_1$.</summary>
    public SeismicArrival Direct(Si<Length> distance, SeismicWave wave = SeismicWave.P)
    {
        var x = Distance(distance);
        if (!Carried(1, wave))
        {
            return Missing(ArrivalStatus.NotCarried, SeismicPath.Direct, null);
        }

        var v = Speed(Layers[0], wave);
        return new(ArrivalStatus.Arrives, SeismicPath.Direct, null, new((x / v).Simplify()), (1 / v).Simplify(), true, []);
    }

    /// <summary>
    /// The wave reflected at the top of a layer (by default the first interface). Through one layer
    /// $t = \sqrt{x^2 + 4h^2}/v$ exactly; through several layers the ray parameter solves
    /// $x = \sum 2 h_i p v_i / \sqrt{1 - p^2 v_i^2}$ numerically, which needs numbers.
    /// </summary>
    public SeismicArrival Reflected(Si<Length> distance, SeismicLayer? at = null, SeismicWave wave = SeismicWave.P, int digits = 30)
    {
        var x = Distance(distance);
        int count = Above(at);
        var along = Layers[count];
        int work = EarthMath.Work(digits);
        if (!Carried(count, wave))
        {
            return Missing(ArrivalStatus.NotCarried, SeismicPath.Reflected, along);
        }

        if (count == 1)
        {
            var h = Layers[0].Thickness!.Value;
            var v = Speed(Layers[0], wave);
            var path = Fn.Sqrt((x * x + 4 * h * h).Simplify()).Simplify();
            var time = (path / v).Simplify();
            Steps.Add("image source below the interface", time, "t = sqrt(x^2 + 4 h^2)/v");
            return new(ArrivalStatus.Arrives, SeismicPath.Reflected, along, new(time), (x / (v * path)).Simplify(), true, []);
        }

        var target = EarthMath.Number(x, work, "distance");
        var thickness = Layers.Take(count).Select(l => EarthMath.Number(l.Thickness!.Value, work, "thickness")).ToArray();
        var speed = Layers.Take(count).Select(l => EarthMath.Number(Speed(l, wave), work, "speed")).ToArray();
        var fastest = speed.Max();

        // the distance grows with q = p vmax from 0 to infinity on [0, 1)
        var (low, high) = (Rational.Zero, Rational.One);
        var q = Rational.Zero;
        if (target.Sign > 0)
        {
            var enough = EarthMath.Tiny(digits + 8);
            for (int i = 0; i < 8 * work && high - low > enough * (1 - low); i++)
            {
                q = EarthMath.R((low + high) / 2, work);
                var reached = Rational.Zero;
                for (int k = 0; k < count; k++)
                {
                    var sin = q * speed[k] / fastest;
                    reached += 2 * thickness[k] * sin / EarthMath.Sqrt(1 - sin * sin, work);
                }

                (low, high) = reached > target ? (low, q) : (q, high);
            }

            q = low;
        }

        var p = q / fastest;
        var t = p * target;
        for (int k = 0; k < count; k++)
        {
            var sin = p * speed[k];
            t += 2 * thickness[k] * EarthMath.Sqrt(1 - sin * sin, work) / speed[k];
        }

        // the time is stationary in p, so it is far more accurate than p
        return new(ArrivalStatus.Arrives, SeismicPath.Reflected, along, new(EarthMath.Rounded(t, digits)), EarthMath.Rounded(p, digits), false, []);
    }

    /// <summary>
    /// The head wave along the top of a layer (by default the first interface):
    /// $t = x/v_n + \sum_{i&lt;n} 2 h_i \sqrt{1/v_i^2 - 1/v_n^2}$ from the critical distance on. It exists only if the layer below
    /// is faster than every layer above.
    /// </summary>
    public SeismicArrival HeadWave(Si<Length> distance, SeismicLayer? along = null, SeismicWave wave = SeismicWave.P)
    {
        var x = Distance(distance);
        int count = Above(along);
        var refractor = Layers[count];
        if (!Carried(count + 1, wave))
        {
            return Missing(ArrivalStatus.NotCarried, SeismicPath.Head, refractor);
        }

        if (Head(count, wave) is not { } head)
        {
            return Missing(ArrivalStatus.NoCriticalRefraction, SeismicPath.Head, refractor);
        }

        var conditions = head.Conditions.ToBuilder();
        var beyond = (x - head.Critical).Simplify();
        if (EarthMath.IsNumber(beyond))
        {
            var value = beyond.Evaluate(60);
            if (value.Sign < 0 && !EarthMath.Negligible(value, 50))
            {
                return Missing(ArrivalStatus.BeforeCriticalDistance, SeismicPath.Head, refractor);
            }
        }
        else
        {
            conditions.Add(new Condition.Relation(beyond, RelationKind.GreaterOrEqual, EarthMath.Constant(Rational.Zero)));
        }

        var p = (1 / Speed(refractor, wave)).Simplify();
        var time = (x * p + head.Intercept).Simplify();
        Steps.Add("refraction at the critical angle, sin i = v_i / v_n", time, "t = x/v_n + sum 2 h_i cos i / v_i");
        return new(ArrivalStatus.Arrives, SeismicPath.Head, refractor, new(time), p, true, conditions.ToImmutable());
    }

    private (Expression Intercept, Expression Critical, ImmutableArray<Condition> Conditions)? Head(int count, SeismicWave wave)
    {
        var below = Speed(Layers[count], wave);
        Expression intercept = EarthMath.Constant(Rational.Zero);
        Expression critical = EarthMath.Constant(Rational.Zero);
        var conditions = ImmutableArray.CreateBuilder<Condition>();
        foreach (var layer in Layers.Take(count))
        {
            var v = Speed(layer, wave);
            var h = layer.Thickness!.Value;
            var gain = (below - v).Simplify();
            if (EarthMath.IsNumber(gain))
            {
                var value = gain.Evaluate(60);
                if (value.Sign <= 0 || EarthMath.Negligible(value, 50))
                {
                    return null;
                }
            }
            else
            {
                conditions.Add(new Condition.Relation(gain, RelationKind.Greater, EarthMath.Constant(Rational.Zero)));
            }

            var root = Fn.Sqrt((below * below - v * v).Simplify()).Simplify();
            intercept += 2 * h * root / (v * below);
            critical += 2 * h * v / root;
        }

        return (intercept.Simplify(), critical.Simplify(), conditions.ToImmutable());
    }

    /// <summary>
    /// The distance from which the head wave along the top of a layer is earlier than the direct wave,
    /// $x = t_0/(1/v_1 - 1/v_n)$ with its intercept time $t_0$; for one layer $2h\sqrt{(v_2+v_1)/(v_2-v_1)}$.
    /// </summary>
    public SeismicCrossover CrossoverDistance(SeismicLayer? along = null, SeismicWave wave = SeismicWave.P)
    {
        int count = Above(along);
        if (!Carried(count + 1, wave))
        {
            return new(ArrivalStatus.NotCarried, null);
        }

        if (Head(count, wave) is not { } head)
        {
            return new(ArrivalStatus.NoCriticalRefraction, null);
        }

        var x = (head.Intercept / (1 / Speed(Layers[0], wave) - 1 / Speed(Layers[count], wave))).Simplify();
        var beyond = (x - head.Critical).Simplify();
        return EarthMath.IsNumber(beyond) && beyond.Evaluate(60) is var value && value.Sign < 0 && !EarthMath.Negligible(value, 50)
            ? new(ArrivalStatus.BeforeCriticalDistance, null)
            : new(ArrivalStatus.Arrives, new(x));
    }

    /// <summary>The earliest of the direct wave and all head waves at a distance; needs numbers.</summary>
    public SeismicArrival FirstArrival(Si<Length> distance, SeismicWave wave = SeismicWave.P)
    {
        var best = Direct(distance, wave);
        foreach (var layer in Layers.Skip(1))
        {
            var head = HeadWave(distance, layer, wave);
            if (head.Status == ArrivalStatus.Arrives
                && (best.Status != ArrivalStatus.Arrives
                    || EarthMath.Number(head.Time!.Value, 60, "time") < EarthMath.Number(best.Time!.Value, 60, "time")))
            {
                best = head;
            }
        }

        return best;
    }
}
