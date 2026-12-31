namespace AxiomSharp.Colors;

/// <summary>The Porter-Duff operators and the additive <c>Lighter</c>.</summary>
public enum CompositeOperator
{
    /// <summary>Nothing.</summary>
    Clear,

    /// <summary>The source only.</summary>
    Source,

    /// <summary>The destination only.</summary>
    Destination,

    /// <summary>Source over destination, the usual painting.</summary>
    SourceOver,

    /// <summary>Destination over source.</summary>
    DestinationOver,

    /// <summary>Source where the destination is.</summary>
    SourceIn,

    /// <summary>Destination where the source is.</summary>
    DestinationIn,

    /// <summary>Source where the destination is not.</summary>
    SourceOut,

    /// <summary>Destination where the source is not.</summary>
    DestinationOut,

    /// <summary>Source on top, inside the destination.</summary>
    SourceAtop,

    /// <summary>Destination on top, inside the source.</summary>
    DestinationAtop,

    /// <summary>Where exactly one of both is.</summary>
    Xor,

    /// <summary>Sum of both, limited to 1.</summary>
    Lighter,
}

/// <summary>
/// Alpha compositing: $\alpha_o = \alpha_s F_s + \alpha_d F_d$ and $\alpha_o c_o = \alpha_s F_s c_s + \alpha_d F_d c_d$ with the
/// factors of the operator. Exact for rational values. The components are used as given: encoded sRGB, as browsers do, or
/// linear values if you pass linear ones. A fully transparent result has the colour 0.
/// </summary>
public static class Compositing
{
    /// <summary>Composites <paramref name="source"/> with <paramref name="destination"/>.</summary>
    public static Rgba<T> Composite<T>(Rgba<T> source, Rgba<T> destination, CompositeOperator op = CompositeOperator.SourceOver)
        where T : struct, INumber<T>
    {
        ColorMath<T>.Require(source.R, source.G, source.B);
        ColorMath<T>.Require(destination.R, destination.G, destination.B);
        ColorMath<T>.RequireUnit(source.A, "alpha");
        ColorMath<T>.RequireUnit(destination.A, "alpha");
        var (s, d, one, zero) = (source.A, destination.A, T.One, T.Zero);
        var (fs, fd) = op switch
        {
            CompositeOperator.Clear => (zero, zero),
            CompositeOperator.Source => (one, zero),
            CompositeOperator.Destination => (zero, one),
            CompositeOperator.SourceOver => (one, one - s),
            CompositeOperator.DestinationOver => (one - d, one),
            CompositeOperator.SourceIn => (d, zero),
            CompositeOperator.DestinationIn => (zero, s),
            CompositeOperator.SourceOut => (one - d, zero),
            CompositeOperator.DestinationOut => (zero, one - s),
            CompositeOperator.SourceAtop => (d, one - s),
            CompositeOperator.DestinationAtop => (one - d, s),
            CompositeOperator.Xor => (one - d, one - s),
            CompositeOperator.Lighter => (one, one),
            _ => throw new ArgumentOutOfRangeException(nameof(op)),
        };
        var alpha = T.Min(one, (s * fs) + (d * fd));
        T Channel(T cs, T cd)
        {
            var premultiplied = (s * fs * cs) + (d * fd * cd);
            if (op == CompositeOperator.Lighter)
            {
                premultiplied = T.Min(premultiplied, one);
            }

            return alpha == zero ? zero : premultiplied / alpha;
        }

        return new(Channel(source.R, destination.R), Channel(source.G, destination.G), Channel(source.B, destination.B), alpha);
    }
}
