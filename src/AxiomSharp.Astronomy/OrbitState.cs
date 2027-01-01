using AxiomSharp.Physics;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;
using Vector = AxiomSharp.LinearAlgebra.Vector;

namespace AxiomSharp.Astronomy;

/// <summary>
/// Position $\vec r$ (m) and velocity $\vec v$ (m/s) of a small body relative to a central body with gravitational parameter
/// $\mu$, in any fixed frame with the $z$ axis normal to the reference plane.
/// </summary>
public sealed record OrbitState
{
    internal OrbitState(Expression mu, Vector position, Vector velocity)
    {
        Mu = mu;
        Position = position;
        Velocity = velocity;
    }

    private Expression Mu { get; }

    /// <summary>The gravitational parameter of the central body.</summary>
    public SiResult<GravitationalParameter> GravitationalParameter => new(Mu);

    /// <summary>The position in metres.</summary>
    public Vector Position { get; }

    /// <summary>The velocity in metres per second.</summary>
    public Vector Velocity { get; }

    /// <summary>A state from vector quantities: a length and a speed with three components each.</summary>
    /// <exception cref="ArgumentException">A vector has not three components or the position is zero.</exception>
    /// <exception cref="DimensionalAnalysisException">A vector has the wrong dimension.</exception>
    /// <exception cref="ArgumentOutOfRangeException">$\mu$ is not positive.</exception>
    public static OrbitState From(Si<GravitationalParameter> mu, VectorQuantity position, VectorQuantity velocity)
    {
        var r = Components(position, "m", nameof(position));
        var v = Components(velocity, "m/s", nameof(velocity));
        if (r.Elements.All(x => x.IsZero))
        {
            throw new ArgumentException("The position must not be the central body itself.", nameof(position));
        }

        var m = mu.Value.Simplify();
        if (Orbit.SignOf(m) <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(mu), $"The gravitational parameter of an orbit must be positive, not {m}.");
        }

        return new(m, r, v);
    }

    private static Vector Components(VectorQuantity quantity, string unit, string name)
    {
        ArgumentNullException.ThrowIfNull(quantity, name);
        var expected = PhysicalUnit.Parse(unit).Dimensions;
        if (quantity.Dimensions != expected)
        {
            throw new DimensionalAnalysisException($"The {name} must be given in {unit}, not in {quantity.Unit}.");
        }

        if (quantity.Count != 3)
        {
            throw new ArgumentException($"The {name} needs three components.", name);
        }

        return new Vector([.. quantity.Components.Select(Expression.Constant)]);
    }

    /// <summary>Every component and $\mu$ evaluated to <paramref name="digits"/> decimal places.</summary>
    /// <exception cref="ArgumentException">There are letters.</exception>
    public OrbitState Evaluate(int digits = RationalMath.DefaultDigits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, Orbit.DigitLimit);
        // a number that needed no rounding stays exact, the others are marked
        Expression Component(Expression x)
        {
            var rounded = RationalMath.Round(x.Evaluate(digits + 5), digits);
            return x.Simplify() is ConstantExpression { IsApproximate: false } c && c.Value == rounded ? c : ConstantExpression.Approximately(rounded);
        }

        Vector Round(Vector w) => new([.. w.Elements.Select(Component)]);
        return new(Mu, Round(Position), Round(Velocity));
    }

    /// <summary>
    /// The orbital elements. Which type comes back says what is degenerate: <see cref="RadialElements"/> for
    /// $\vec r\times\vec v = 0$, otherwise <see cref="InclinedElements"/>, <see cref="CircularInclinedElements"/>,
    /// <see cref="EquatorialElements"/> or <see cref="CircularEquatorialElements"/>. Only an exact zero is degenerate.
    /// </summary>
    /// <exception cref="NotSupportedException">A component is not rational, $\mu$ contains letters, or a sign that decides the
    /// kind of elements cannot be determined.</exception>
    public OrbitalElements ToElements() => ElementsFromState.Of(Mu, Numbers(Position), Numbers(Velocity));

    private static Rational[] Numbers(Vector vector)
        => [.. vector.Elements.Select(x => x.Simplify() is ConstantExpression { Value: var c }
            ? c
            : throw new NotSupportedException("Elements need rational components; call Evaluate first."))];
}
