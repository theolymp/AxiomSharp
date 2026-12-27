using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control;

public sealed partial class DiscreteTransferFunction
{
    /// <summary>The first <paramref name="count"/> moments of $H(z) = \sum_k m_k (z - 1)^k$; the first one is the DC gain.</summary>
    /// <param name="count">The number of moments, 1 to 128.</param>
    /// <exception cref="InvalidOperationException">$z = 1$ is a pole.</exception>
    public ImmutableArray<Rational> Moments(int count) => _g.Moments(count, Rational.One);

    /// <summary>
    /// A model of order $r$ that agrees with this one in $H(\infty)$ and in the first $2r$ moments at $z = 1$; see
    /// <see cref="TransferFunction.MatchMoments(int, Rational)"/>. It is not always stable.
    /// </summary>
    /// <param name="order">The order $r \ge 1$; from the order of this model on, the model itself is returned.</param>
    /// <exception cref="InvalidOperationException">$z = 1$ is a pole, the model is not proper, or no model of exactly this order has these moments.</exception>
    public DiscreteTransferFunction MatchMoments(int order)
    {
        var g = _g.MatchMoments(order, Rational.One);
        return new DiscreteTransferFunction(g.Numerator, g.Denominator, SampleTime);
    }

    /// <summary>
    /// A stable model of order $r$ for low frequencies. It agrees with this one in the first $r$ moments at $z = 1$, so the final value of the step
    /// response is kept, and in the gain $H(-1)$ at the Nyquist frequency.
    /// </summary>
    /// <remarks>This is <see cref="TransferFunction.ReduceOrder(int)"/> after the substitution $z = \frac{1+s}{1-s}$, which keeps stability in both directions.</remarks>
    /// <param name="order">The order $r \ge 1$; from the order of this model on, the model itself is returned.</param>
    /// <exception cref="InvalidOperationException">The model is not stable or not proper.</exception>
    public DiscreteTransferFunction ReduceOrder(int order)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(order, 1);
        if (!IsProper || !IsStable)
        {
            throw new InvalidOperationException("The reduction needs a stable and proper model.");
        }

        if (order >= Order)
        {
            return this;
        }

        var g = ToHalfPlane().ReduceOrder(order);
        var u = Polynomial.Of(-Rational.One, Rational.One);
        var v = Polynomial.Of(Rational.One, Rational.One);
        int n = g.Order;
        return new DiscreteTransferFunction(
            TransferFunction.SubstituteFraction(g.Numerator, n, u, v), TransferFunction.SubstituteFraction(g.Denominator, n, u, v), SampleTime);
    }

    /// <summary>$H\left(\frac{1+s}{1-s}\right)$: the unit circle becomes the imaginary axis, its interior the left half-plane.</summary>
    internal TransferFunction ToHalfPlane()
    {
        var u = Polynomial.Of(Rational.One, Rational.One);
        var v = Polynomial.Of(Rational.One, -Rational.One);
        int n = Denominator.Degree;
        return new TransferFunction(TransferFunction.SubstituteFraction(Numerator, n, u, v), TransferFunction.SubstituteFraction(Denominator, n, u, v));
    }
}
