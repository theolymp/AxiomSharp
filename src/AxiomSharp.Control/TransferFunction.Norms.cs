using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Control;

/// <summary>The largest gain over all frequencies.</summary>
/// <param name="Gain">The supremum of $|G(j\omega)|$.</param>
/// <param name="Frequency">The smallest frequency found where it is reached, or <c>null</c> when it is only approached for $\omega\to\infty$.</param>
public readonly record struct PeakGain(Rational Gain, Rational? Frequency);

public sealed partial class TransferFunction
{
    /// <summary>The square of the $H_2$ norm $\int_0^\infty g(t)^2\,dt$ of the impulse response, exact; see <see cref="StateSpace.H2NormSquared"/>.</summary>
    /// <exception cref="InvalidOperationException">The transfer function is not stable or not strictly proper (the norm is infinite).</exception>
    /// <exception cref="ArgumentException">The order is above 16.</exception>
    public Rational H2NormSquared()
    {
        if (Numerator.IsZero)
        {
            return Rational.Zero;
        }

        return Numerator.Degree < Denominator.Degree
            ? StateSpace.FromTransferFunction(this).H2NormSquared()
            : throw new InvalidOperationException("The H2 norm of a transfer function that is not strictly proper is infinite.");
    }

    /// <summary>The $H_2$ norm to <paramref name="digits"/> decimal places.</summary>
    /// <exception cref="InvalidOperationException">The transfer function is not stable or not strictly proper (the norm is infinite).</exception>
    /// <exception cref="ArgumentException">The order is above 16.</exception>
    public Rational H2Norm(int digits) => StateSpace.Root(H2NormSquared(), digits);

    /// <summary>The $H_\infty$ norm $\sup_\omega|G(j\omega)|$ to <paramref name="digits"/> decimal places, the gain of <see cref="PeakGain(int)"/>.</summary>
    /// <exception cref="InvalidOperationException">The transfer function is not stable or not proper (the norm is infinite).</exception>
    public Rational HInfinityNorm(int digits) => PeakGain(digits).Gain;

    /// <summary>
    /// The largest gain $\sup_\omega|G(j\omega)|$ and its frequency to <paramref name="digits"/> decimal places. With $u=\omega^2$ the squared gain is a
    /// rational function $P(u)/Q(u)$, so the candidates are $u=0$, $u\to\infty$ and the positive roots of $P'Q-PQ'$.
    /// </summary>
    /// <remarks>
    /// The value is certified: a candidate is a gain that occurs, and $\gamma^2Q-P$ without a positive root (counted with a Sturm sequence) shows that
    /// no gain reaches the slightly larger $\gamma$.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The transfer function is not stable or not proper (the norm is infinite).</exception>
    public PeakGain PeakGain(int digits)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(digits);
        if (!IsProper || !IsStable)
        {
            throw new InvalidOperationException("The peak gain is finite only for a stable and proper transfer function.");
        }

        if (Numerator.IsZero)
        {
            return new(Rational.Zero, Rational.Zero);
        }

        var split = Split();
        var p = InU(split.MagNum, 0);
        var q = InU(split.MagDen, 0);
        var slope = (p.Derivative() * q) - (p * q.Derivative());
        var atInfinity = p.Degree < q.Degree ? Rational.Zero : p[p.Degree] / q[q.Degree];
        for (int guard = (2 * digits) + 10; ; guard *= 2)
        {
            Rational best = p.Evaluate(Rational.Zero) / q.Evaluate(Rational.Zero);
            Rational? at = Rational.Zero;
            if (!slope.IsZero && !slope.IsConstant)
            {
                foreach (var root in PolynomialRoots.Roots(slope.Coefficients, EvaluationContext.Empty.WithDigits(guard)))
                {
                    if (root.IsReal && root.Real > Rational.Zero && p.Evaluate(root.Real) / q.Evaluate(root.Real) is var value && value > best)
                    {
                        (best, at) = (value, root.Real);
                    }
                }
            }

            if (atInfinity > best)
            {
                (best, at) = (atInfinity, null);
            }

            var gain = RationalMath.Sqrt(best, digits + 6);
            var above = gain + new Rational(1, BigInteger.Pow(10, digits + 3));
            var gap = q.Scale(above * above) - p;
            if (gap.IsConstant || Polynomial.CountRoots(gap.SturmSequence(), Rational.Zero, gap.RootBound()) == 0)
            {
                return new(RationalMath.Round(gain, digits), at is { } u ? StateSpace.Root(u, digits) : null);
            }
        }
    }
}
