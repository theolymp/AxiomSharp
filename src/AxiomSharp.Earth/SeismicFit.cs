namespace AxiomSharp.Earth;

/// <summary>An observed first arrival: which path, at which distance, after which time.</summary>
public sealed record SeismicPick
{
    private SeismicPick(SeismicPath path, Si<Length> distance, Si<Duration> time)
    {
        Path = path;
        Distance = new(Inputs.Positive(distance.Value, "distance"));
        Time = new(Inputs.Positive(time.Value, "time"));
    }

    /// <summary><see cref="SeismicPath.Direct"/> or <see cref="SeismicPath.Head"/>.</summary>
    public SeismicPath Path { get; }

    /// <summary>The distance from the source.</summary>
    public SiResult<Length> Distance { get; }

    /// <summary>The travel time.</summary>
    public SiResult<Duration> Time { get; }

    /// <summary>A pick of the direct wave.</summary>
    public static SeismicPick Direct(Si<Length> distance, Si<Duration> time) => new(SeismicPath.Direct, distance, time);

    /// <summary>A pick of the head wave.</summary>
    public static SeismicPick Head(Si<Length> distance, Si<Duration> time) => new(SeismicPath.Head, distance, time);
}

/// <summary>What the picks give.</summary>
public enum TwoLayerStatus
{
    /// <summary>The fitted speed below is not larger than the speed above: the picks are no head wave.</summary>
    NotFasterBelow,

    /// <summary>The line of the head wave does not meet the time axis above 0.</summary>
    NoIntercept,

    /// <summary>Every pick lies on the model.</summary>
    Exact,

    /// <summary>The model with the least squared errors of the two straight lines.</summary>
    LeastSquares,
}

/// <summary>One layer over a half space, found from picks.</summary>
/// <param name="Status">Whether a model was found and whether it fits exactly.</param>
/// <param name="Thickness">The thickness of the layer; null without a model.</param>
/// <param name="UpperSpeed">The speed in the layer; null without a model.</param>
/// <param name="LowerSpeed">The speed below; null without a model.</param>
/// <param name="Residuals">Observed minus modelled time for every pick in the given order; empty without a model.</param>
public sealed record TwoLayerFit(TwoLayerStatus Status, SiResult<Length>? Thickness, SiResult<Speed>? UpperSpeed,
    SiResult<Speed>? LowerSpeed, ImmutableArray<SiResult<Duration>> Residuals)
{
    /// <summary>A short text of the result.</summary>
    public override string ToString() => Thickness is { } h ? $"{Status}: {h.Value} m, {UpperSpeed!.Value} m/s over {LowerSpeed!.Value} m/s" : $"{Status}";

    /// <summary>
    /// The inverse of the refraction method: the direct picks lie on $t = x/v_1$, the head picks on $t = x/v_2 + t_0$, and
    /// $h = t_0 v_1 v_2 / (2\sqrt{v_2^2 - v_1^2})$. Both lines are fitted by least squares, exactly for exact data. At least one
    /// direct pick and two head picks at different distances are needed; all values must be numbers.
    /// </summary>
    public static TwoLayerFit Of(params ReadOnlySpan<SeismicPick> picks)
    {
        var data = new (SeismicPath Path, Rational X, Rational T)[picks.Length];
        for (int i = 0; i < picks.Length; i++)
        {
            ArgumentNullException.ThrowIfNull(picks[i], nameof(picks));
            data[i] = (picks[i].Path, EarthMath.Number(picks[i].Distance.Value, 60, "distance"), EarthMath.Number(picks[i].Time.Value, 60, "time"));
        }

        var direct = data.Where(d => d.Path == SeismicPath.Direct).ToArray();
        var head = data.Where(d => d.Path == SeismicPath.Head).ToArray();
        if (direct.Length < 1 || head.Select(d => d.X).Distinct().Count() < 2)
        {
            throw new ArgumentException("At least one direct pick and two head picks at different distances are needed.", nameof(picks));
        }

        var slownessAbove = Sum(direct, d => d.X * d.T) / Sum(direct, d => d.X * d.X);
        var mean = (X: Sum(head, d => d.X) / head.Length, T: Sum(head, d => d.T) / head.Length);
        var slownessBelow = Sum(head, d => (d.X - mean.X) * (d.T - mean.T)) / Sum(head, d => (d.X - mean.X) * (d.X - mean.X));
        var intercept = mean.T - slownessBelow * mean.X;
        if (slownessBelow.Sign <= 0 || slownessBelow >= slownessAbove)
        {
            return new(TwoLayerStatus.NotFasterBelow, null, null, null, []);
        }

        if (intercept.Sign <= 0)
        {
            return new(TwoLayerStatus.NoIntercept, null, null, null, []);
        }

        // h = t0 / (2 sqrt(1/v1^2 - 1/v2^2))
        var thickness = (EarthMath.Constant(intercept)
            / (2 * Fn.Sqrt(EarthMath.Constant(slownessAbove * slownessAbove - slownessBelow * slownessBelow)))).Simplify();
        var residuals = data.Select(d => d.T - (d.Path == SeismicPath.Direct ? slownessAbove * d.X : slownessBelow * d.X + intercept)).ToArray();
        var status = residuals.All(r => r.IsZero) ? TwoLayerStatus.Exact : TwoLayerStatus.LeastSquares;
        return new(status, new(thickness), new(EarthMath.Constant(1 / slownessAbove)), new(EarthMath.Constant(1 / slownessBelow)),
            [.. residuals.Select(r => new SiResult<Duration>(EarthMath.Constant(r)))]);
    }

    private static Rational Sum((SeismicPath, Rational X, Rational T)[] data, Func<(SeismicPath Path, Rational X, Rational T), Rational> of) =>
        data.Aggregate(Rational.Zero, (sum, d) => sum + of(d));
}
