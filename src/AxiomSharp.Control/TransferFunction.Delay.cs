using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Control;

public sealed partial class TransferFunction
{
    private const int MaxPadeOrder = 64;
    private const int MaxDelayCrossovers = 1000;

    /// <summary>The same with the times given with their unit, such as <c>100.Milliseconds()</c>.</summary>
    public static TransferFunction PadeDelay(DurationValue time, int order) =>
        PadeDelay(time.Seconds, order);

    /// <summary>
    /// The diagonal Padé approximation of order $n$ of the dead time $e^{-sT}$: $R_{n,n}(sT) = Q(-sT)/Q(sT)$ with
    /// $Q(x) = \sum_{k=0}^{n} \frac{(2n-k)!\,n!}{(2n)!\,k!\,(n-k)!} x^k$. It is an all-pass, stable, and agrees with $e^{-sT}$ up to the
    /// term $s^{2n}$. Order 1 is $(1 - sT/2)/(1 + sT/2)$.
    /// </summary>
    /// <param name="time">The dead time $T \ge 0$; $T = 0$ gives the gain 1.</param>
    /// <param name="order">The order $n$, 1 to 64.</param>
    public static TransferFunction PadeDelay(Rational time, int order)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(time, Rational.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(order, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(order, MaxPadeOrder);
        var numerator = new Rational[order + 1];
        var denominator = new Rational[order + 1];
        var c = Rational.One;
        var power = Rational.One;
        for (int k = 0; k <= order; k++)
        {
            denominator[k] = c * power;
            numerator[k] = k % 2 == 0 ? denominator[k] : -denominator[k];
            if (k < order)
            {
                // c_{k+1} = c_k (n - k) / ((2n - k)(k + 1))
                c *= new Rational(order - k, (2 * order - k) * (k + 1));
                power *= time;
            }
        }

        var result = new TransferFunction(Polynomial.Of(numerator), Polynomial.Of(denominator));
        Steps.AddFormula($"Padé approximation of order {order} of the dead time", result.ToLatex());
        return result;
    }

    /// <summary>The same with the times given with their unit, such as <c>100.Milliseconds()</c>.</summary>
    public DelayedTransferFunction WithDelay(DurationValue time) =>
        WithDelay(time.Seconds);

    /// <summary>This system behind the real dead time $T$: $G(s)\,e^{-sT}$.</summary>
    public DelayedTransferFunction WithDelay(Rational time)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(time, Rational.Zero);
        return new DelayedTransferFunction(this, time);
    }

    /// <summary>
    /// The delay margin of the loop $G$ with unity negative feedback, to <paramref name="digits"/> decimal places: the loop with
    /// $G(s)e^{-sT}$ is stable for every $0 \le T$ below it and has poles on the imaginary axis at it. It is the smallest
    /// $(\arg G(j\omega) + \pi \bmod 2\pi)/\omega$ over the gain crossovers $\omega$; <c>null</c> when the loop is stable for every delay.
    /// </summary>
    /// <exception cref="InvalidOperationException">The loop without delay is not stable.</exception>
    /// <exception cref="NotSupportedException">$|G(\infty)| \ge 1$.</exception>
    public Rational? DelayMargin(int digits) => WithDelay(Rational.Zero).DelayMargin(digits);

    private sealed record Crossing(Rational Omega, Rational Theta, int Direction, bool AtZeroDelay);

    // the positive roots u = w^2 of |D|^2 - |N|^2 with their crossing directions, w and theta to about `precision` places
    private List<Crossing> Crossings(int precision)
    {
        var p = Split();
        if (Numerator.Degree > Denominator.Degree
            || (Numerator.Degree == Denominator.Degree && Rational.Abs(Numerator.LeadingCoefficient) >= Rational.One))
        {
            throw new NotSupportedException(
                "A delayed loop needs |G(infinity)| < 1; otherwise it has poles arbitrarily far out or approaching the imaginary axis.");
        }

        using var quiet = Steps.Suppress();
        var delta = InU(p.MagDen - p.MagNum, 0);
        if (delta.IsConstant)
        {
            return [];
        }

        var squarefree = delta / PolyMath.Gcd(delta, delta.Derivative());

        // roots at which G = -1, that is D + N = 0: they are crossings at delay 0
        var sum = AxisRootsOfClosedLoop();
        var atZero = PolyMath.Gcd(squarefree, sum);
        var context = EvaluationContext.Empty.WithDigits(precision);
        var roots = PositiveRoots(atZero, context).Select(u => (U: u, Zero: true))
            .Concat(PositiveRoots(squarefree / atZero, context).Select(u => (U: u, Zero: false)))
            .OrderBy(x => x.U)
            .ToList();

        int SignOfDelta(Rational u) => delta.Evaluate(u).IsNegative ? -1 : 1;
        var result = new List<Crossing>();
        for (int i = 0; i < roots.Count; i++)
        {
            var (u, zero) = roots[i];
            var below = i == 0 ? u / 2 : (roots[i - 1].U + u) / 2;
            var above = i == roots.Count - 1 ? u + 1 : (u + roots[i + 1].U) / 2;
            int direction = (SignOfDelta(above) - SignOfDelta(below)) / 2;
            var omega = RationalMath.Sqrt(u, precision);
            var theta = Rational.Zero;
            if (!zero)
            {
                var g = FrequencyResponseAt(omega);
                theta = RationalMath.Atan2(g.Im, g.Re, precision) + RationalMath.Pi(precision);
                var turn = 2 * RationalMath.Pi(precision);
                if (theta.IsNegative)
                {
                    theta += turn;
                }
                else if (theta >= turn)
                {
                    theta -= turn;
                }
            }

            result.Add(new Crossing(omega, theta, direction, zero));
        }

        return result;
    }

    private static IEnumerable<Rational> PositiveRoots(Polynomial<Rational> p, EvaluationContext context)
        => p.IsConstant
            ? []
            : PolynomialRoots.Roots(p.Coefficients, context).Where(r => r.IsReal && !r.Real.IsNegative && !r.Real.IsZero).Select(r => r.Real);

    // the polynomial in u = w^2 whose positive roots are the roots j w of D + N
    private Polynomial<Rational> AxisRootsOfClosedLoop()
    {
        var (re, im) = AtJw(Denominator + Numerator);
        var a = InU(re, 0);
        var b = InU(im, 1);
        return a.IsZero ? b : b.IsZero ? a : PolyMath.Gcd(a, b);
    }

    private bool HasRepeatedAxisRoot()
    {
        using var quiet = Steps.Suppress();
        var sum = AxisRootsOfClosedLoop();
        if (sum.IsZero || sum.IsConstant)
        {
            return false;
        }

        var repeated = PolyMath.Gcd(sum, sum.Derivative());
        return PositiveRoots(repeated, EvaluationContext.Empty).Any();
    }

    private static int DelayPrecision(Rational delay)
        => 40 + (delay <= Rational.One ? 0 : (int)Math.Ceiling(BigInteger.Log10(delay.Numerator / delay.Denominator + 1)));

    internal BigInteger DelayedRhpPoles(Rational delay)
    {
        int precision = DelayPrecision(delay);
        var crossings = Crossings(precision);
        BigInteger count = ClosedLoopRhpPoles();
        if (delay.IsZero)
        {
            return count;
        }

        if (HasRepeatedAxisRoot())
        {
            throw new NotSupportedException("1 + G has a repeated root on the imaginary axis; the direction of its delayed roots is not determined here.");
        }

        var turn = 2 * RationalMath.Pi(precision);
        foreach (var c in crossings)
        {
            // the delays (theta + 2 pi k)/omega in (0, delay); no rational delay > 0 equals one of them (Lindemann)
            var span = (delay * c.Omega - c.Theta) / turn;
            BigInteger passed = span.IsNegative ? 0 : span.Numerator / span.Denominator + 1;
            if (c.AtZeroDelay)
            {
                if (c.Direction == 0)
                {
                    throw new NotSupportedException("A root of 1 + G touches the imaginary axis; its side for a small delay is not determined here.");
                }

                // the delay 0 itself: the pair leaves the axis to the right or to the left
                passed = passed - 1;
                count += c.Direction > 0 ? 2 : 0;
            }

            count += 2 * c.Direction * passed;
            Steps.Add($"Crossing frequency {RationalMath.Round(c.Omega, 6)}: {passed} crossings below the delay, direction {c.Direction}");
        }

        return count;
    }

    internal bool DelayedIsStable(Rational delay)
    {
        if (delay.IsZero)
        {
            Crossings(DelayPrecision(delay));   // the same restrictions as with a delay
            return Feedback().IsStable;
        }

        // s = 0 is a root for every delay when G(0) = -1
        return DelayedRhpPoles(delay).IsZero && !(Denominator[0] + Numerator[0]).IsZero;
    }

    // the smallest delay above `delay` at which a pole of the loop lies on the imaginary axis
    internal Rational? NextCriticalDelay(Rational delay, int digits)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(digits);
        int precision = Math.Max(DelayPrecision(delay), digits + 30);
        var turn = 2 * RationalMath.Pi(precision);
        Rational? best = null;
        foreach (var c in Crossings(precision))
        {
            var span = (delay * c.Omega - c.Theta) / turn;
            BigInteger k = span.IsNegative ? 0 : span.Numerator / span.Denominator + 1;
            var next = (c.Theta + new Rational(k) * turn) / c.Omega;
            if (best is null || next < best)
            {
                best = next;
            }
        }

        return best;
    }

    internal Rational? DelayedPhaseMarginDegrees(Rational delay, int digits)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(digits);
        int precision = Math.Max(DelayPrecision(delay), digits + 30);
        var p = Split();
        Rational? best = null;
        using (Steps.Suppress())
        {
            var diff = InU(p.MagDen - p.MagNum, 0);
            var pi = RationalMath.Pi(precision);
            foreach (var u in PositiveRoots(diff, EvaluationContext.Empty.WithDigits(precision)))
            {
                var omega = RationalMath.Sqrt(u, precision);
                var g = FrequencyResponseAt(omega);
                var margin = RationalMath.Atan2(g.Im, g.Re, precision) + pi - omega * delay;
                var turns = margin / (2 * pi) + new Rational(1, 2);
                var floor = BigInteger.Divide(turns.Numerator, turns.Denominator);
                if (turns.IsNegative && !turns.IsInteger)
                {
                    floor -= 1;
                }

                margin -= new Rational(floor) * 2 * pi;
                if (best is not { } b || Rational.Abs(margin) < Rational.Abs(b))
                {
                    best = margin;
                }
            }

            return best is { } m ? RationalMath.Round(m * 180 / pi, digits) : null;
        }
    }

    internal ImmutableArray<Rational> DelayedPhaseCrossovers(Rational delay, Rational maxOmega, int digits)
    {
        var p = Split();
        int precision = Math.Max(2 * digits + 20, DelayPrecision(delay));
        var context = EvaluationContext.Empty.WithDigits(precision);
        var found = new List<Rational>();
        using (Steps.Suppress())
        {
            if (PositiveRoots(InU(p.MagNum, 0), EvaluationContext.Empty).Any() || PositiveRoots(InU(p.MagDen, 0), EvaluationContext.Empty).Any())
            {
                throw new NotSupportedException("Zeros or poles of G on the imaginary axis (other than at the origin) make the phase jump; this is not supported.");
            }

            // d/dw arg P(jw) = (Re P Im P' - Im P Re P') / |P(jw)|^2
            var slopeN = p.Nr * p.Ni.Derivative() - p.Ni * p.Nr.Derivative();
            var slopeD = p.Dr * p.Di.Derivative() - p.Di * p.Dr.Derivative();
            var critical = slopeN * p.MagDen - slopeD * p.MagNum - (p.MagNum * p.MagDen).Scale(delay);
            var start = new Rational(1, BigInteger.Pow(10, digits + 2));
            var points = new List<Rational> { start };
            if (!critical.IsZero && !critical.IsConstant)
            {
                points.AddRange(PositiveRoots(critical / PolyMath.Gcd(critical, critical.Derivative()), context)
                    .Where(w => w > start && w < maxOmega)
                    .Order());
            }

            points.Add(maxOmega);

            var pi = RationalMath.Pi(precision);
            var turn = 2 * pi;
            Rational Phase(Rational w) => PhaseRadiansAt(w, precision) - w * delay;

            // the number of odd multiples of pi below the value
            BigInteger Branch(Rational phase)
            {
                var x = (phase + pi) / turn;
                var q = BigInteger.Divide(x.Numerator, x.Denominator);
                return x.IsNegative && !x.IsInteger ? q - 1 : q;
            }

            var width = new Rational(1, BigInteger.Pow(10, digits + 3));
            var left = Phase(points[0]);
            for (int i = 1; i < points.Count; i++)
            {
                var right = Phase(points[i]);
                BigInteger a = Branch(left), b = Branch(right);
                if (BigInteger.Abs(b - a) + found.Count > MaxDelayCrossovers)
                {
                    throw new NotSupportedException($"More than {MaxDelayCrossovers} phase crossovers: lower maxOmega.");
                }

                bool rising = b > a;
                for (var m = BigInteger.Min(a, b) + 1; m <= BigInteger.Max(a, b); m++)
                {
                    var target = new Rational(2 * m - 1) * pi;
                    Rational lo = points[i - 1], hi = points[i];
                    while (hi - lo > width)
                    {
                        var mid = RationalMath.Round((lo + hi) / 2, digits + 6);
                        if (mid <= lo || mid >= hi)
                        {
                            break;
                        }

                        if (Phase(mid) < target == rising)
                        {
                            lo = mid;
                        }
                        else
                        {
                            hi = mid;
                        }
                    }

                    found.Add(RationalMath.Round((lo + hi) / 2, digits));
                }

                left = right;
            }
        }

        found.Sort();
        foreach (var w in found)
        {
            Steps.AddValue("Phase crossover of the delayed loop", @"\omega", w);
        }

        return [.. found];
    }
}
