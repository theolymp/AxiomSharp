using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Astronomy;

/// <summary>
/// Position and velocity of the orbiting body in the plane of its orbit. The origin is the central body at the focus, the
/// $x$ axis points to the periapsis and the $y$ axis in the direction of the motion at the periapsis.
/// </summary>
public sealed record OrbitPoint
{
    internal OrbitPoint(Expression trueAnomaly, Expression radius, Expression x, Expression y, Expression vx, Expression vy,
        Expression speed, bool isExact)
    {
        TrueAnomaly = new(trueAnomaly);
        Radius = new(radius);
        X = new(x);
        Y = new(y);
        VelocityX = new(vx);
        VelocityY = new(vy);
        Speed = new(speed);
        IsExact = isExact;
    }

    /// <summary>The angle from the periapsis, seen from the central body.</summary>
    public SiResult<Angle> TrueAnomaly { get; }

    /// <summary>The distance from the central body.</summary>
    public SiResult<Length> Radius { get; }

    /// <summary>The coordinate toward the periapsis.</summary>
    public SiResult<Length> X { get; }

    /// <summary>The coordinate perpendicular to <see cref="X"/>.</summary>
    public SiResult<Length> Y { get; }

    /// <summary>The velocity component along <see cref="X"/>.</summary>
    public SiResult<Speed> VelocityX { get; }

    /// <summary>The velocity component along <see cref="Y"/>.</summary>
    public SiResult<Speed> VelocityY { get; }

    /// <summary>The magnitude of the velocity.</summary>
    public SiResult<Speed> Speed { get; }

    /// <summary>False when the values are rounded to the requested digits, because Kepler's equation was solved numerically.</summary>
    public bool IsExact { get; }
}
