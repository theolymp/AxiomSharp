using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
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
    /// <exception cref="InvalidOperationException">The model is not proper, or <paramref name="order"/> does not exceed the order of the part with poles
    /// outside the unit disc, which is split off and kept exactly.</exception>
    public DiscreteTransferFunction ReduceOrder(int order)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(order, 1);
        if (!IsProper)
        {
            throw new InvalidOperationException("The reduction needs a proper model.");
        }

        if (order >= Order)
        {
            return this;
        }

        if (!IsStable)
        {
            var (stable, rest) = AdditiveDecomposition();
            if (order <= rest.Order)
            {
                throw new InvalidOperationException(
                    $"The part with poles outside the unit disc has order {rest.Order} and is kept, so the order must be larger than {rest.Order}.");
            }

            var sum = stable.ReduceOrder(order - rest.Order)._g + rest._g;
            return new DiscreteTransferFunction(sum.Numerator, sum.Denominator, SampleTime);
        }

        var g = ToHalfPlane().ReduceOrder(order);
        var u = Polynomial.Of(-Rational.One, Rational.One);
        var v = Polynomial.Of(Rational.One, Rational.One);
        int n = g.Order;
        return new DiscreteTransferFunction(
            TransferFunction.SubstituteFraction(g.Numerator, n, u, v), TransferFunction.SubstituteFraction(g.Denominator, n, u, v), SampleTime);
    }

    /// <summary>$H\left(\frac{1+s}{1-s}\right)$: the unit circle becomes the imaginary axis, its interior the left half-plane.</summary>
    /// <summary>
    /// Splits $H = H_s + H_r$ exactly: $H_s$ has all poles inside the unit circle and keeps the direct feedthrough, $H_r$ is strictly proper
    /// with the other poles; see <see cref="TransferFunction.AdditiveDecomposition"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The transfer function is improper.</exception>
    public (DiscreteTransferFunction Stable, DiscreteTransferFunction NotStable) AdditiveDecomposition()
    {
        if (!IsProper)
        {
            throw new InvalidOperationException("The decomposition needs a proper model.");
        }

        var (stable, rest) = TransferFunction.Split(_g, f => new DiscreteTransferFunction(Polynomial.Of(Rational.One), f, SampleTime).IsStable);
        var parts = (new DiscreteTransferFunction(stable.Numerator, stable.Denominator, SampleTime),
            new DiscreteTransferFunction(rest.Numerator, rest.Denominator, SampleTime));
        if (!rest.Numerator.IsZero)
        {
            Steps.AddFormula("Part with all poles inside the unit circle", stable.ToLatex());
            Steps.AddFormula("Part with the other poles, kept exactly", rest.ToLatex());
        }

        return parts;
    }

    internal TransferFunction ToHalfPlane()
    {
        var u = Polynomial.Of(Rational.One, Rational.One);
        var v = Polynomial.Of(Rational.One, -Rational.One);
        int n = Denominator.Degree;
        return new TransferFunction(TransferFunction.SubstituteFraction(Numerator, n, u, v), TransferFunction.SubstituteFraction(Denominator, n, u, v));
    }
}
