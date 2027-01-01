using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

using Q = AxiomSharp.Core.NumberSystems.Rational;

namespace AxiomSharp.Control;

public sealed partial class DelayedTransferFunction
{
    private const int MaxPasses = 64;

    /// <summary>
    /// The unit step response $y(t) = y_G(t-T)$ for $t \ge T$ and $0$ before, where $y_G$ is the step response of the rational part. The step is
    /// written as <c>heaviside(t - T)</c>.
    /// </summary>
    public Expression StepResponse(VariableExpression t) => Response(1 / Expression.Variable("s"), t);

    /// <summary>The unit step response in the variable named <c>t</c>.</summary>
    public Expression StepResponse() => StepResponse(Expression.Variable("t"));

    /// <summary>The impulse response $g(t-T)$ for $t \ge T$ and $0$ before; a direct feedthrough $D$ gives the impulse $D\,\delta(t-T)$.</summary>
    public Expression ImpulseResponse(VariableExpression t) => Response(Expression.Constant(Q.One), t);

    /// <summary>The impulse response in the variable named <c>t</c>.</summary>
    public Expression ImpulseResponse() => ImpulseResponse(Expression.Variable("t"));

    /// <summary>The response to an input with Laplace transform <paramref name="input"/> (an expression in $s$): the response of $G$, shifted by $T$.</summary>
    public Expression Response(Expression input, VariableExpression t)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(t);
        return Shift(Rational.Response(input, t), t, Delay);
    }

    /// <summary>The same with the times given with their unit, such as <c>100.Milliseconds()</c>.</summary>
    public Expression ClosedLoopStepResponse(VariableExpression t, DurationValue until) =>
        ClosedLoopStepResponse(t, until.Seconds);

    /// <summary>
    /// The unit step response of the closed loop $L/(1+L)$ (unity negative feedback), exact for $0 \le t \lt$ <paramref name="until"/>.
    /// See <see cref="ClosedLoopResponse"/>.
    /// </summary>
    public Expression ClosedLoopStepResponse(VariableExpression t, Rational until) => ClosedLoopResponse(1 / Expression.Variable("s"), t, until);

    /// <summary>The same with the times given with their unit, such as <c>100.Milliseconds()</c>.</summary>
    public Expression ClosedLoopResponse(Expression input, VariableExpression t, DurationValue until) =>
        ClosedLoopResponse(input, t, until.Seconds);

    /// <summary>
    /// The response of the closed loop $L/(1+L)$ (unity negative feedback) to an input with Laplace transform <paramref name="input"/>, exact for
    /// $0 \le t \lt$ <paramref name="until"/>. Later values of the formula have no meaning.
    /// </summary>
    /// <remarks>
    /// The geometric series $\frac{L}{1+L} = \sum_{k\ge1}(-1)^{k-1}G(s)^k e^{-skT}$ has one term per pass through the loop, and the $k$-th
    /// starts at $t = kT$. So only the finitely many terms with $kT \lt$ <paramref name="until"/> contribute, whether the loop is stable or not.
    /// </remarks>
    /// <param name="input">The Laplace transform of the input, an expression in $s$.</param>
    /// <param name="t">The time variable.</param>
    /// <param name="until">The end of the time range, positive.</param>
    /// <exception cref="InvalidOperationException">The delay is $0$ (use <c>G.Feedback()</c>), or $G$ is improper.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="until"/> is not positive or needs more than 64 passes.</exception>
    public Expression ClosedLoopResponse(Expression input, VariableExpression t, Rational until)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(t);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(until, Q.Zero);
        if (Delay.IsZero || !Rational.IsProper)
        {
            throw new InvalidOperationException("The pass-by-pass response needs a positive delay and a proper transfer function.");
        }

        if (until > Delay * MaxPasses)
        {
            throw new ArgumentOutOfRangeException(nameof(until), $"At most {MaxPasses} passes through the loop are supported (t up to {Delay * MaxPasses}).");
        }

        using (Steps.Section("Closed loop with dead time, one term per pass"))
        {
            Expression sum = Expression.Constant(Q.Zero);
            var power = Rational;
            for (int k = 1; Delay * k < until; k++)
            {
                var term = Shift(power.Response(input, t), t, Delay * k);
                Steps.AddFormula($"Pass {k}", term.ToLatex());
                sum = k % 2 == 1 ? sum + term : sum - term;
                power *= Rational;
            }

            return sum.Tidy();
        }
    }

    /// <summary>
    /// The gain margin to <paramref name="digits"/> decimal places: the smallest factor $1/|L(j\omega)|$ over all phase crossovers $\omega \gt 0$,
    /// also when it is below 1; <c>null</c> without a phase crossover. Meaningful for a stable open loop.
    /// </summary>
    /// <remarks>
    /// A delay has infinitely many phase crossovers. After a first one with the gain $m$ only frequencies with $|G(j\omega)| \ge m$ can give a smaller
    /// factor, and the last of them is a root of a polynomial. If no crossover exceeds $c = |G(\infty)| \gt 0$, the crossovers accumulate
    /// at that gain and the result is the infimum $1/c$. As in <see cref="PhaseCrossovers"/>, a point where the phase only touches $-\pi$ does not count.
    /// </remarks>
    /// <exception cref="NotSupportedException">
    /// $G$ is improper, has zeros or poles on the imaginary axis other than at the origin, or more than 1000 crossovers are needed.
    /// </exception>
    public Rational? GainMargin(int digits)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(digits);
        if (!Rational.IsProper)
        {
            throw new NotSupportedException("The gain margin with a delay needs a proper transfer function.");
        }

        if (Rational.Numerator.IsZero)
        {
            return null;
        }

        Q limit;
        if (Delay.IsZero)
        {
            var all = Rational.PhaseCrossovers();
            if (all.IsEmpty)
            {
                return null;
            }

            limit = Beyond(all[^1].Value);
        }
        else if (SearchLimit(out var infinite) is { } found)
        {
            limit = found;
        }
        else
        {
            return RationalMath.Round(1 / infinite, digits);
        }

        for (int guard = digits + 10; ; guard *= 2)
        {
            var crossovers = Rational.DelayedPhaseCrossovers(Delay, limit, guard);
            if (crossovers.IsEmpty)
            {
                return null;
            }

            var at = crossovers.MaxBy(SquaredGain);
            var step = new Q(1, BigInteger.Pow(10, guard));
            var value = RationalMath.Sqrt(1 / SquaredGain(at), guard);
            var moved = RationalMath.Sqrt(1 / SquaredGain(at + step), guard);

            // the crossover is known to one step: its effect on the factor must stay below the requested places
            if (Q.Abs(moved - value) * BigInteger.Pow(10, digits + 2) < Q.One)
            {
                return RationalMath.Round(value, digits);
            }
        }
    }

    /// <summary>The same with the times given with their unit, such as <c>100.Milliseconds()</c>.</summary>
    public DelayedZeroOrderHold ZeroOrderHoldSymbolic(DurationValue sampleTime) =>
        ZeroOrderHoldSymbolic(sampleTime.Seconds);

    /// <summary>
    /// The exact zero-order hold as a state-space model with symbolic entries, for a delay of any rational size: the controllable canonical
    /// realization of the rational part, see <see cref="StateSpace.ZeroOrderHoldSymbolic(Q, Q)"/>.
    /// </summary>
    /// <exception cref="ArgumentException">The rational part is improper, the order exceeds 16, or the delay is longer than 64 sample times.</exception>
    /// <exception cref="NotSupportedException">The rational part is a constant.</exception>
    public DelayedZeroOrderHold ZeroOrderHoldSymbolic(Q sampleTime) =>
        StateSpace.FromTransferFunction(Rational).ZeroOrderHoldSymbolic(sampleTime, Delay);

    /// <summary>The same with the times given with their unit, such as <c>100.Milliseconds()</c>.</summary>
    public DiscreteTransferFunction ZeroOrderHold(DurationValue sampleTime, int digits) =>
        ZeroOrderHold(sampleTime.Seconds, digits);

    /// <summary>
    /// The zero-order-hold discretisation of $G(s)\,e^{-sT}$ with every coefficient correct to <paramref name="digits"/> decimal places. The delay may be any
    /// number, not only a multiple of the sample time.
    /// </summary>
    /// <remarks>
    /// With $T = d\,T_s + f$, $0 \le f \lt T_s$, the held input switches inside a period: $x_{k+1} = A_d x_k + \Gamma_1 u_{k-d-1} + \Gamma_0 u_{k-d}$ with
    /// $\Gamma_0 = \int_0^{T_s-f} e^{A\tau}d\tau\,B$ and $\Gamma_0 + \Gamma_1 = B_d$. The previous input becomes one more state, and $d$ whole
    /// periods give the factor $z^{-d}$. At the sampling instants the step response equals the continuous one.
    /// </remarks>
    /// <param name="sampleTime">The sample time $T_s$, positive.</param>
    /// <param name="digits">The decimal places, at least 1.</param>
    /// <exception cref="ArgumentException">The sample time is not positive, $G$ is improper, its order exceeds 15, or the resulting degree exceeds 64.</exception>
    public DiscreteTransferFunction ZeroOrderHold(Rational sampleTime, int digits)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(digits);
        if (!(sampleTime > Q.Zero))
        {
            throw new ArgumentException("The sample time must be positive.", nameof(sampleTime));
        }

        var periods = Delay / sampleTime;
        var whole = BigInteger.Divide(periods.Numerator, periods.Denominator);
        if (whole > 64)
        {
            throw new ArgumentException("The delay is longer than 64 sampling periods.", nameof(sampleTime));
        }

        var rest = Delay - sampleTime * whole;
        if (rest.IsZero || Rational is { Order: 0, IsProper: true })
        {
            return Rational.ZeroOrderHold(sampleTime, digits).Delay((int)whole + (rest.IsZero ? 0 : 1));
        }

        var model = StateSpace.FromTransferFunction(Rational);
        if (model.States > 15)
        {
            throw new ArgumentException("At most order 15 is supported for a delay that is not a multiple of the sample time.");
        }

        var probe = Split(digits + 2);
        var result = probe.IsExact ? probe : Split(digits + 1 + TransferFunction.CoefficientGuard(probe));
        return result.ToTransferFunction().Delay((int)whole);

        // the states are x and the previous input
        DiscreteStateSpace Split(int places)
        {
            var full = model.ZeroOrderHold(sampleTime, places);
            var part = model.ZeroOrderHold(sampleTime - rest, places);
            Q[,] ad = RMat.From(full.A), bd = RMat.From(full.B), late = RMat.From(part.B), c = RMat.From(model.C), d = RMat.From(model.D);
            int n = model.States;
            var a = new Q[n + 1, n + 1];
            var b = new Q[n + 1, 1];
            var output = new Q[1, n + 1];
            for (int i = 0; i < n; i++)
            {
                for (int j = 0; j < n; j++)
                {
                    a[i, j] = ad[i, j];
                }

                a[i, n] = bd[i, 0] - late[i, 0];
                b[i, 0] = late[i, 0];
                output[0, i] = c[0, i];
            }

            b[n, 0] = Q.One;
            output[0, n] = d[0, 0];
            return new DiscreteStateSpace(RMat.ToMatrix(a), RMat.ToMatrix(b), RMat.ToMatrix(output), RMat.ToMatrix(new Q[1, 1]), sampleTime,
                full.IsExact && part.IsExact);
        }
    }

    /// <summary>A frequency below which the largest gain at a phase crossover lies, or <c>null</c> if it is only approached at infinity.</summary>
    private Q? SearchLimit(out Q infinite)
    {
        infinite = Rational.Numerator.Degree == Rational.Denominator.Degree
            ? Q.Abs(Rational.Numerator.LeadingCoefficient / Rational.Denominator.LeadingCoefficient)
            : Q.Zero;
        var squared = infinite * infinite;

        // the sign of |G|^2 - c^2 for large frequencies
        var last = squared.IsZero ? 0 : LastFrequency(infinite);
        int tail = squared.IsZero ? 1 : (SquaredGain(Beyond(last) + 1) - squared).CompareTo(Q.Zero);
        var limit = Q.FromDouble(4 * Math.PI) / Delay;
        while (true)
        {
            var crossovers = Rational.DelayedPhaseCrossovers(Delay, limit, 8);
            var best = crossovers.IsEmpty ? Q.Zero : crossovers.Max(SquaredGain);
            double end;
            if (best > squared)
            {
                // a little below the best gain, so that rounding cannot hide a crossover
                var gain = RationalMath.Sqrt(best, 40);
                end = LastFrequency(gain - Q.Min(gain / 1_000_000, (gain - infinite) / 2));
            }
            else if (tail > 0)
            {
                limit *= 2;
                continue;
            }
            else
            {
                end = last;
                if (Beyond(end) <= limit)
                {
                    return null;
                }
            }

            if (Beyond(end) <= limit)
            {
                return limit;
            }

            limit = Beyond(end);
        }
    }

    // the last frequency with |G| = gain, 0 without one
    private double LastFrequency(Q gain) => (Rational * TransferFunction.Gain(1 / gain)).GainCrossovers() is { IsEmpty: false } all ? all[^1].Value : 0;

    private static Q Beyond(double omega) => Q.FromDouble(omega) * new Q(1_000_001, 1_000_000);

    private Q SquaredGain(Q omega)
    {
        var g = Rational.FrequencyResponseAt(omega);
        return g.Re * g.Re + g.Im * g.Im;
    }

    // f(t - T) switched on at T; impulses carry their own position
    private static Expression Shift(Expression response, VariableExpression t, Q delay)
    {
        if (delay.IsZero)
        {
            return response;
        }

        Expression regular = Expression.Constant(Q.Zero), impulses = regular;
        var late = t - Expression.Constant(delay);
        foreach (var term in response is AddExpression sum ? sum.Terms : (IEnumerable<Expression>)[response])
        {
            var moved = term.Substitute(t.Name, late);
            if (HasImpulse(term))
            {
                impulses += moved;
            }
            else
            {
                regular += moved;
            }
        }

        return (regular.Tidy() * Transforms.Heaviside(late) + impulses).Tidy();
    }

    private static bool HasImpulse(Expression e)
        => e is FunctionExpression f && f.Name.StartsWith("delta", StringComparison.Ordinal) || e.GetChildren().Any(HasImpulse);
}
