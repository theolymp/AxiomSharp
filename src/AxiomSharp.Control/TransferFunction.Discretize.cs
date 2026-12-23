using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control;

public sealed partial class TransferFunction
{
    /// <summary>
    /// The Tustin (bilinear) discretisation: substitute $s = \dfrac{2}{T_s}\dfrac{z-1}{z+1}$ and multiply numerator and denominator by
    /// $(z+1)^m$, $m = \max(\deg N, \deg D)$. Exact over $\mathbb{Q}$; stability is preserved and the DC gain is unchanged.
    /// For $G = 1/(s+1)$ and $T_s = 2$ the result is $(z+1)/(2z)$.
    /// </summary>
    /// <exception cref="ArgumentException">The sample time is not positive or the degree exceeds 64.</exception>
    public DiscreteTransferFunction Tustin(Rational sampleTime)
    {
        if (!(sampleTime > Rational.Zero))
        {
            throw new ArgumentException("The sample time must be positive.", nameof(sampleTime));
        }

        int m = Math.Max(Numerator.IsZero ? 0 : Numerator.Degree, Denominator.Degree);
        if (m > 64)
        {
            throw new ArgumentException("The degree is limited to 64.");
        }

        var c = new Rational(2) / sampleTime;
        var zm = Polynomial.Of(-1, 1);
        var zp = Polynomial.Of(1, 1);
        var zpPow = new Polynomial<Rational>[m + 1];
        var zmPow = new Polynomial<Rational>[m + 1];
        zpPow[0] = zmPow[0] = Polynomial.Of(1);
        for (int k = 1; k <= m; k++) { zpPow[k] = zpPow[k - 1] * zp; zmPow[k] = zmPow[k - 1] * zm; }
        Polynomial<Rational> Sub(Polynomial<Rational> p)
        {
            var sum = Polynomial.Of(0);
            var ck = Rational.One;
            for (int k = 0; k <= m; k++, ck *= c)
            {
                if (k <= p.Degree && !p[k].IsZero)
                {
                    sum += (zmPow[k] * zpPow[m - k]).Scale(p[k] * ck);
                }
            }

            return sum;
        }
        Steps.Add($"Substitute s = (2/{sampleTime}) (z - 1)/(z + 1) and clear the denominators");
        return new DiscreteTransferFunction(Sub(Numerator), Sub(Denominator), sampleTime);
    }

    /// <summary>
    /// The zero-order-hold discretisation of a proper transfer function: realise it in controllable canonical form and sample the state space
    /// (see <see cref="StateSpace.ZeroOrderHold"/>). For $G = 1/s$ the result is $T_s/(z-1)$; a pole at $-a$ gives the pole $e^{-aT_s}$,
    /// which is irrational, so the result is then a rational approximation.
    /// </summary>
    /// <exception cref="ArgumentException">The sample time is not positive or the transfer function is improper.</exception>
    public DiscreteTransferFunction ZeroOrderHold(Rational sampleTime)
    {
        if (!(sampleTime > Rational.Zero))
        {
            throw new ArgumentException("The sample time must be positive.", nameof(sampleTime));
        }

        if (Order == 0)
        {
            return new DiscreteTransferFunction(Numerator, Denominator, sampleTime);
        }

        return StateSpace.FromTransferFunction(this).ZeroOrderHold(sampleTime).ToTransferFunction();
    }
}
