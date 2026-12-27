using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control;

public sealed partial class TransferFunction
{
    private const int MaxMoments = 128;

    /// <summary>
    /// The first <paramref name="count"/> moments $m_k$ of $G(s) = \sum_k m_k (s - s_0)^k$, the Taylor coefficients at $s_0$. At $s_0 = 0$ the first
    /// one is the DC gain, and they describe the response to slow inputs.
    /// </summary>
    /// <param name="count">The number of moments, 1 to 128.</param>
    /// <param name="at">The expansion point $s_0$, 0 by default.</param>
    /// <exception cref="InvalidOperationException">$s_0$ is a pole.</exception>
    public ImmutableArray<Rational> Moments(int count, Rational at = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, MaxMoments);
        var shift = Polynomial.Of(at, Rational.One);
        var n = Numerator.Compose(shift);
        var d = Denominator.Compose(shift);
        if (d[0].IsZero)
        {
            throw new InvalidOperationException($"The transfer function has a pole at {at}, so it has no moments there.");
        }

        // N = D * sum m_k x^k, solved for m_k one coefficient after the other
        var moments = new Rational[count];
        for (int k = 0; k < count; k++)
        {
            var sum = n[k];
            for (int j = 1; j <= Math.Min(k, d.Degree); j++)
            {
                sum -= d[j] * moments[k - j];
            }

            moments[k] = sum / d[0];
        }

        return [.. moments];
    }

    /// <summary>
    /// A model of the given order that agrees with this one in $G(\infty)$ and in the first $2r$ moments at $s_0$ (a Padé approximation), the most
    /// that $r$ poles allow. It is very accurate near $s_0$ but not always stable, even if this model is; <see cref="ReduceOrder(int)"/> always is.
    /// </summary>
    /// <param name="order">The order $r \ge 1$; from the order of this model on, the model itself is returned.</param>
    /// <param name="at">The expansion point $s_0$, 0 by default.</param>
    /// <exception cref="InvalidOperationException">The model is not proper, no model of exactly this order has these moments, or $s_0$ is a pole that
    /// <see cref="AdditiveDecomposition"/> cannot set aside. A pole at $s_0$ in the part that is not stable is split off and kept.</exception>
    public TransferFunction MatchMoments(int order, Rational at = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(order, 1);
        RequireProper();
        if (order >= Order)
        {
            return this;
        }

        if (Denominator.Evaluate(at).IsZero)
        {
            var (stable, rest) = AdditiveDecomposition();
            if (rest.Order > 0 && !stable.Denominator.Evaluate(at).IsZero && !rest.Numerator.IsZero)
            {
                RequireRoom(order, rest.Order);
                return stable.MatchMoments(order - rest.Order, at) + rest;
            }
        }

        // the part without feedthrough is P/Q with deg P < r; the coefficients r ... 2r-1 of Q * sum m_k x^k vanish, with q_0 = 1
        var feedthrough = Numerator[Order];
        var m = Moments(2 * order, at).ToArray();
        m[0] -= feedthrough;
        var a = new Rational[order, order];
        var b = new Rational[order];
        for (int i = 0; i < order; i++)
        {
            b[i] = -m[order + i];
            for (int j = 1; j <= order; j++)
            {
                a[i, j - 1] = m[order + i - j];
            }
        }

        if (FieldMath.Solve<Rational>(a, b) is not { } q || q[^1].IsZero)
        {
            throw new InvalidOperationException($"No model of order {order} has the first {2 * order} moments; try another order.");
        }

        var denominator = Polynomial.Of([Rational.One, .. q]);
        var back = Polynomial.Of(-at, Rational.One);
        var result = Gain(feedthrough) + new TransferFunction(Leading(denominator, m, order).Compose(back), denominator.Compose(back));
        Steps.AddFormula($"Model of order {order} with the first {2 * order} moments", result.ToLatex());
        return result;
    }

    /// <summary>
    /// A stable model of the given order for low frequencies (Routh approximation). It agrees with this one in $G(\infty)$ and in the first $r$ moments at
    /// $s = 0$, so the DC gain and with it the final value of the step response are kept.
    /// </summary>
    /// <remarks>
    /// With the even part $E$ and the odd part $O$ of the denominator, $\frac{E}{O} = \frac{\alpha_1}{s} + \cfrac{1}{\frac{\alpha_2}{s} + \cdots}$, and the
    /// polynomial is stable exactly when every $\alpha_i > 0$. The denominator of the result has $\alpha_1,\dots,\alpha_r$ only and is therefore stable
    /// too. The largest error over all frequencies is <c>(g - reduced).HInfinityNorm(digits)</c>.
    /// </remarks>
    /// <param name="order">The order $r \ge 1$; from the order of this model on, the model itself is returned.</param>
    /// <exception cref="InvalidOperationException">The model is not proper, or <paramref name="order"/> does not exceed the order of the part that is not
    /// stable (<see cref="AdditiveDecomposition"/>), which is split off and kept exactly.</exception>
    public TransferFunction ReduceOrder(int order)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(order, 1);
        RequireProper();
        if (order >= Order)
        {
            return this;
        }

        if (!IsStable)
        {
            var (stable, rest) = AdditiveDecomposition();
            RequireRoom(order, rest.Order);
            return stable.ReduceOrder(order - rest.Order) + rest;
        }

        var denominator = RouthDenominator(Denominator, order);
        var feedthrough = Numerator[Order];
        var m = Moments(order).ToArray();
        m[0] -= feedthrough;
        var result = Gain(feedthrough) + new TransferFunction(Leading(denominator, m, order), denominator);
        Steps.AddFormula($"Routh approximation of order {order}", result.ToLatex());
        return result;
    }

    // the denominator of the Routh approximation of a stable d with degree above order
    internal static Polynomial<Rational> RouthDenominator(Polynomial<Rational> d, int order)
    {
        int n = d.Degree;
        var alpha = new Rational[order];
        var upper = Enumerable.Range(0, n / 2 + 1).Select(i => d[2 * i]).ToArray();
        var lower = Enumerable.Range(0, n / 2 + 1).Select(i => d[2 * i + 1]).ToArray();
        for (int k = 0; k < order; k++)
        {
            alpha[k] = upper[0] / lower[0];
            var next = new Rational[upper.Length];
            for (int i = 0; i + 1 < upper.Length; i++)
            {
                next[i] = upper[i + 1] - alpha[k] * lower[i + 1];
            }

            (upper, lower) = (lower, next);
        }

        // back from the innermost fraction: a/s + Y/X = (aX + sY)/(sX)
        var x = Polynomial.Of(alpha[^1]);
        var y = Polynomial.X;
        for (int k = order - 2; k >= 0; k--)
        {
            (x, y) = (x.Scale(alpha[k]) + Polynomial.X * y, Polynomial.X * x);
        }

        return x + y;
    }

    private static void RequireRoom(int order, int kept)
    {
        if (order <= kept)
        {
            throw new InvalidOperationException(
                $"The part with poles outside the stable region has order {kept} and is kept, so the order must be larger than {kept}; a fully unstable model cannot be reduced.");
        }
    }

    private void RequireProper()
    {
        if (!IsProper)
        {
            throw new InvalidOperationException("The order of an improper transfer function cannot be reduced.");
        }
    }

    /// <summary>The first <paramref name="count"/> coefficients of the product of a polynomial and a power series.</summary>
    internal static Polynomial<Rational> Leading(Polynomial<Rational> p, Rational[] series, int count)
    {
        var c = new Rational[count];
        for (int k = 0; k < count; k++)
        {
            for (int j = 0; j <= k; j++)
            {
                c[k] += p[j] * series[k - j];
            }
        }

        return Polynomial.Of(c);
    }

    /// <summary>$v^n\,p(u/v)$ for polynomials $u$ and $v$ and $n \ge \deg p$: the substitution $s = u/v$ without denominators.</summary>
    internal static Polynomial<Rational> SubstituteFraction(Polynomial<Rational> p, int n, Polynomial<Rational> u, Polynomial<Rational> v)
    {
        var sum = Polynomial.Of(Rational.Zero);
        for (int k = 0; k <= p.Degree; k++)
        {
            sum += (u.Pow(k) * v.Pow(n - k)).Scale(p[k]);
        }

        return sum;
    }
}
