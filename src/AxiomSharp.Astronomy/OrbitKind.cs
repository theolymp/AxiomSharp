namespace AxiomSharp.Astronomy;

/// <summary>The conic section of an orbit, decided by the exact sign of $e - 1$.</summary>
public enum OrbitKind
{
    /// <summary>The sign of $e - 1$ is not decided, for example because the eccentricity is a letter.</summary>
    Undecided = 0,

    /// <summary>$0 \le e &lt; 1$: a circle or an ellipse, a bound orbit.</summary>
    Ellipse,

    /// <summary>$e = 1$: a parabola, the orbit with zero energy.</summary>
    Parabola,

    /// <summary>$e &gt; 1$: a branch of a hyperbola, an unbound orbit.</summary>
    Hyperbola,
}
