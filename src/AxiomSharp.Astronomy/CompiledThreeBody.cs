namespace AxiomSharp.Astronomy;

/// <summary>
/// The zero-velocity function $C(x,y) = x^2+y^2+2(1-\mu)/r_1+2\mu/r_2$ of the restricted three-body problem and its
/// gradient in the floating point type <typeparamref name="T"/>, for level curves and pictures; made by
/// <see cref="RestrictedThreeBody.Compile{T}"/>. A call allocates nothing.
/// </summary>
/// <remarks>
/// All terms of $C$ are positive, so its relative error is a few machine epsilons $\varepsilon$, except close to a
/// body, where the distance $r_i$ carries the relative error $\varepsilon / r_i$ of the subtraction. In the gradient
/// the terms cancel near the Lagrange points; there the error is absolute, about $\varepsilon$ times the largest term.
/// At a body itself the results are infinite or not a number.
/// </remarks>
public sealed class CompiledThreeBody<T>
    where T : IFloatingPointIeee754<T>
{
    private readonly T _mu, _rest;

    internal CompiledThreeBody(Rational mu) => (_mu, _rest) = (T.CreateChecked(mu), T.CreateChecked(Rational.One - mu));

    /// <summary>$C(x,y)$, the Jacobi constant of a body at rest at $(x, y)$.</summary>
    public T ZeroVelocity(T x, T y)
    {
        var r1 = T.Hypot(x + _mu, y);
        var r2 = T.Hypot(x - _rest, y);
        return x * x + y * y + T.CreateChecked(2) * (_rest / r1 + _mu / r2);
    }

    /// <summary>The gradient of $C$.</summary>
    public (T X, T Y) Gradient(T x, T y)
    {
        var r1 = T.Hypot(x + _mu, y);
        var r2 = T.Hypot(x - _rest, y);
        var c1 = _rest / (r1 * r1 * r1);
        var c2 = _mu / (r2 * r2 * r2);
        var two = T.CreateChecked(2);
        return (two * (x - c1 * (x + _mu) - c2 * (x - _rest)), two * y * (T.One - c1 - c2));
    }
}
