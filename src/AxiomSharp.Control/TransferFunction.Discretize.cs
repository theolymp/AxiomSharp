using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control;

public sealed partial class TransferFunction
{
    /// <summary>The same with the times given with their unit, such as <c>100.Milliseconds()</c>.</summary>
    public DiscreteTransferFunction Tustin(DurationValue sampleTime) =>
        Tustin(sampleTime.Seconds);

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

    /// <summary>The same with the times given with their unit, such as <c>100.Milliseconds()</c>.</summary>
    public DiscreteTransferFunction ZeroOrderHold(DurationValue sampleTime) =>
        ZeroOrderHold(sampleTime.Seconds);

    /// <summary>
    /// The zero-order-hold discretisation of a proper transfer function: realise it in controllable canonical form and sample the state space
    /// (see <see cref="StateSpace.ZeroOrderHold(Rational)"/>). For $G = 1/s$ the result is $T_s/(z-1)$; a pole at $-a$ gives the pole $e^{-aT_s}$,
    /// which is irrational, so the result is then a rational approximation (about 15 digits; use
    /// <see cref="ZeroOrderHold(Rational, int)"/> for more).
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

    /// <summary>The same with the times given with their unit, such as <c>100.Milliseconds()</c>.</summary>
    public DiscreteTransferFunction ZeroOrderHold(DurationValue sampleTime, int digits) =>
        ZeroOrderHold(sampleTime.Seconds, digits);

    /// <summary>
    /// The zero-order-hold discretisation with every numerator and denominator coefficient correct to <paramref name="digits"/> decimal places
    /// (monic denominator). It is the transfer function of <see cref="StateSpace.ZeroOrderHold(Rational, int)"/> of the controllable canonical form,
    /// with the working precision raised by a bound on the error that the coefficients inherit from the matrices: with
    /// $\chi_M(z) = \det(zI - M)$ the denominator is $\chi_{A_d}$ and the numerator $\chi_{A_d - B_dC} + (D-1)\,\chi_{A_d}$, sums of principal
    /// minors. An eigenvalue $z = 1$ of an integrator stays an exact pole. A static gain and a nilpotent $A$ (integrator chains) give the exact result.
    /// </summary>
    /// <param name="sampleTime">The sample time, positive.</param>
    /// <param name="digits">The decimal places, at least 1.</param>
    /// <exception cref="ArgumentException">The sample time is not positive, the transfer function is improper or its order exceeds 16.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="digits"/> is not positive.</exception>
    public DiscreteTransferFunction ZeroOrderHold(Rational sampleTime, int digits)
    {
        if (!(sampleTime > Rational.Zero))
        {
            throw new ArgumentException("The sample time must be positive.", nameof(sampleTime));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(digits);
        if (Order == 0 && IsProper)
        {
            return new DiscreteTransferFunction(Numerator, Denominator, sampleTime);
        }

        var model = StateSpace.FromTransferFunction(this);
        var probe = model.ZeroOrderHold(sampleTime, digits + 2);
        if (probe.IsExact)
        {
            return probe.ToTransferFunction();
        }

        return model.ZeroOrderHold(sampleTime, digits + CoefficientGuard(probe)).ToTransferFunction();
    }

    /// <summary>The additional decimal places that the matrices need so that the coefficients of the transfer function keep their digits.</summary>
    internal static int CoefficientGuard(DiscreteStateSpace probe)
    {
        // entry errors eps give coefficient errors of at most max_k n!/(n-k)! k a^(k-1) eps (all minors of size k)
        var ad = RMat.From(probe.A);
        var bd = RMat.From(probe.B);
        var c = RMat.From(probe.C);
        var closed = RMat.Add(ad, RMat.Mul(bd, c), subtract: true);
        Rational largest = Rational.One, largestC = Rational.Zero;
        foreach (var v in ad.Cast<Rational>().Concat(closed.Cast<Rational>()))
        {
            largest = Larger(largest, Rational.Abs(v) + 1);
        }

        foreach (var v in c)
        {
            largestC = Larger(largestC, Rational.Abs(v));
        }

        Rational bound = Rational.Zero, falling = Rational.One, power = Rational.One;
        for (int k = 1; k <= probe.States; k++)
        {
            falling *= probe.States - k + 1;
            bound = Larger(bound, falling * k * power);
            power *= largest;
        }

        var factor = bound * (1 + largestC) * (1 + Rational.Abs(RMat.From(probe.D)[0, 0] - 1));
        int guard = 0;
        for (var p = Rational.One; p < factor; p *= 10)
        {
            guard++;
        }

        return guard;
    }

    private static Rational Larger(Rational a, Rational b) => a > b ? a : b;
}
