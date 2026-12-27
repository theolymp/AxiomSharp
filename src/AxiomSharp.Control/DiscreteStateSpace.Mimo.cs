using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

/// <summary>The <see cref="KalmanDecomposition"/> of a discrete model: $x = T\hat x$ and the four state counts in the same order.</summary>
public sealed record DiscreteKalmanDecomposition(
    Matrix T, DiscreteStateSpace System, int ControllableObservable, int ControllableUnobservable,
    int UncontrollableObservable, int UncontrollableUnobservable);

public sealed partial class DiscreteStateSpace
{
    /// <summary>The unit impulse response of a single-input single-output model from the zero state ($D$, then $CA^{k-1}B$).</summary>
    public Rational[] ImpulseResponse(int samples)
    {
        if (Inputs != 1 || Outputs != 1)
        {
            throw new NotSupportedException("Give the input that gets the impulse for a model with several inputs or outputs.");
        }

        return [.. ImpulseResponse(samples, input: 0).Select(y => y[0])];
    }

    /// <summary>The outputs [k][i] after a unit step on the input with index <paramref name="input"/>, the other inputs zero, from the zero state.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The number of samples or the input index is out of range.</exception>
    public Rational[][] StepResponse(int samples, int input) => Excite(samples, input, _ => Rational.One);

    /// <summary>The outputs [k][i] after a unit impulse on the input with index <paramref name="input"/>, the other inputs zero, from the zero state.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The number of samples or the input index is out of range.</exception>
    public Rational[][] ImpulseResponse(int samples, int input) => Excite(samples, input, k => k == 0 ? Rational.One : Rational.Zero);

    private Rational[][] Excite(int samples, int input, Func<int, Rational> signal)
    {
        if (samples < 0 || samples > DiscreteTransferFunction.MaxSamples)
        {
            throw new ArgumentOutOfRangeException(nameof(samples));
        }

        if (input < 0 || input >= Inputs)
        {
            throw new ArgumentOutOfRangeException(nameof(input));
        }

        var inputs = new Rational[samples][];
        for (int k = 0; k < samples; k++)
        {
            inputs[k] = new Rational[Inputs];
            inputs[k][input] = signal(k);
        }

        return Simulate([.. Enumerable.Repeat(Rational.Zero, States)], inputs);
    }

    /// <summary>The transfer matrix $H(z) = C(zI - A)^{-1}B + D$, exact; 1 to 32 states.</summary>
    /// <exception cref="ArgumentException">The model has more than 32 states.</exception>
    public DiscreteTransferMatrix ToTransferMatrix() => new(_model.ToTransferMatrix(), SampleTime);

    /// <summary>
    /// <see cref="StateSpace.AdditiveDecomposition"/> with the unit circle: the first part has all eigenvalues inside it.
    /// </summary>
    /// <returns>The parts; a part without states is <c>null</c>.</returns>
    public (DiscreteStateSpace? Stable, DiscreteStateSpace? NotStable) AdditiveDecomposition()
    {
        var (stable, rest) = _model.Decompose(discrete: true);
        return (stable is null ? null : Wrap(stable, IsExact), rest is null ? null : Wrap(rest, IsExact));
    }

    /// <summary>
    /// <see cref="StateSpace.MatchMoments(int, Rational)"/> at $z = 1$ (the discrete DC moments); poles at $z = 1$ are split off and kept.
    /// </summary>
    /// <exception cref="InvalidOperationException">No such projection of this order exists.</exception>
    public DiscreteStateSpace MatchMoments(int order) => Wrap(_model.Match(order, Rational.One, discrete: true), IsExact);

    /// <summary>The Kalman decomposition, see <see cref="StateSpace.KalmanDecomposition()"/>.</summary>
    /// <exception cref="ArgumentException">The model has more than 32 states.</exception>
    public DiscreteKalmanDecomposition KalmanDecomposition()
    {
        var k = _model.KalmanDecomposition();
        return new(k.T, Wrap(k.System, IsExact), k.ControllableObservable, k.ControllableUnobservable, k.UncontrollableObservable,
            k.UncontrollableUnobservable);
    }

    /// <summary>A minimal realization: the controllable and observable part with the same transfer matrix, see <see cref="StateSpace.MinimalRealization"/>.</summary>
    /// <exception cref="ArgumentException">The model has more than 32 states.</exception>
    /// <exception cref="NotSupportedException">The transfer matrix is constant (a model without states).</exception>
    public DiscreteStateSpace MinimalRealization()
    {
        return Wrap(_model.MinimalRealization(), IsExact);
    }

    /// <summary>
    /// The closed loop under the static output feedback $u = r - Ky$ ($u = r + Ky$ for positive feedback), with $K$ of size inputs by outputs.
    /// The algebraic loop through $D$ is solved: with $\sigma = -1$ (negative) or $+1$ and $E = (I - \sigma DK)^{-1}$,
    /// $y = E(Cx + Dr)$ and $x^{+} = Ax + B(r + \sigma Ky)$.
    /// </summary>
    /// <param name="k">The feedback gain.</param>
    /// <param name="positive">Positive instead of negative feedback.</param>
    /// <exception cref="ArgumentException">The gain does not fit.</exception>
    /// <exception cref="InvalidOperationException">$I - \sigma DK$ is singular: the loop has no solution.</exception>
    public DiscreteStateSpace Feedback(Matrix k, bool positive = false)
    {
        ArgumentNullException.ThrowIfNull(k);
        if (k.Rows != Inputs || k.Columns != Outputs)
        {
            throw new ArgumentException($"The feedback gain must be {Inputs} by {Outputs}.", nameof(k));
        }

        return Close(new Rational[0, 0], new Rational[0, Outputs], new Rational[Inputs, 0], RMat.From(k), positive, IsExact);
    }

    /// <summary>
    /// The closed loop with a static or dynamic feedback path $H$, $u = r - y_H$ ($r + y_H$ for positive feedback), where $H$ is driven by the
    /// output $y$. The state is $(x, x_H)$, the input $r$, the output $y$; the algebraic loop through both feed-through matrices is solved
    /// exactly. Without <paramref name="h"/> it is unity feedback, which needs as many outputs as inputs.
    /// </summary>
    /// <param name="h">The feedback path (outputs of this model as inputs, inputs of this model as outputs), at the same sample time.</param>
    /// <param name="positive">Positive instead of negative feedback.</param>
    /// <exception cref="ArgumentException">The sizes or sample times do not fit.</exception>
    /// <exception cref="InvalidOperationException">$I - \sigma D D_H$ is singular: the loop has no solution.</exception>
    public DiscreteStateSpace Feedback(DiscreteStateSpace? h = null, bool positive = false)
    {
        if (h is null)
        {
            if (Inputs != Outputs)
            {
                throw new ArgumentException("Unity feedback needs as many outputs as inputs.", nameof(h));
            }

            return Close(new Rational[0, 0], new Rational[0, Outputs], new Rational[Inputs, 0], RMat.Identity(Inputs), positive, IsExact);
        }

        if (h.Inputs != Outputs || h.Outputs != Inputs)
        {
            throw new ArgumentException($"The feedback path needs {Outputs} inputs and {Inputs} outputs.", nameof(h));
        }

        if (h.SampleTime != SampleTime)
        {
            throw new ArgumentException("Both blocks must have the same sample time.", nameof(h));
        }

        return Close(RMat.From(h.A), RMat.From(h.B), RMat.From(h.C), RMat.From(h.D), positive, IsExact && h.IsExact);
    }

    /// <summary>
    /// The loop of this block with a feedback block $H$ at another sample time, $u = r - y_H$ ($r + y_H$ for positive feedback). Each block
    /// reads its input only at its own sample instants and holds its output until its next one; a block that samples at the same instant as the
    /// other closes an algebraic loop through the two $D$ matrices, which is solved exactly, and otherwise it reads the held value. This block may be
    /// the fast or the slow one and the ratio of the sample times may be any positive rational: the result is the lifted closed loop at the
    /// common period $T = \operatorname{lcm}(T_s, T_H)$. Its input stacks the references at the $T/T_s$ instants of this block in one period, its
    /// output the outputs of this block at those instants (which is the whole held output signal). Without offsets the state is $(x, x_H)$.
    /// </summary>
    /// <param name="slow">The feedback block, outputs of this model as inputs and inputs of this model as outputs.</param>
    /// <param name="positive">Positive instead of negative feedback.</param>
    /// <exception cref="ArgumentException">The sizes do not fit.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// $T/T_s$ times the number of inputs or outputs is above 16, or one common period has more than <see cref="MaxResampleFactor"/> base instants.
    /// </exception>
    /// <exception cref="InvalidOperationException">The algebraic loop has no solution.</exception>
    public DiscreteStateSpace LiftedFeedback(DiscreteStateSpace slow, bool positive = false) =>
        MultiRateLoop(slow, Rational.Zero, Rational.Zero, positive);

    /// <summary>
    /// The loop of <see cref="LiftedFeedback(DiscreteStateSpace, bool)"/> with offsets between the samplers: this block samples at
    /// $\tau + kT_s$, the feedback block at $\tau_H + kT_H$. Until its first instant a block holds the output of the period before. A block
    /// with a positive offset therefore adds its held output to the state, after the states of both blocks: $(x, x_H, v, v_H)$ with
    /// $v$ present only for $\tau > 0$ and $v_H$ only for $\tau_H > 0$. All held values start as any other state (zero for a system at rest).
    /// Offsets are exact rationals with $0 \le \tau &lt; T_s$ and $0 \le \tau_H &lt; T_H$.
    /// </summary>
    /// <param name="other">The feedback block.</param>
    /// <param name="offset">The offset $\tau$ of the first instant of this block.</param>
    /// <param name="otherOffset">The offset $\tau_H$ of the first instant of the feedback block.</param>
    /// <param name="positive">Positive instead of negative feedback.</param>
    /// <exception cref="ArgumentOutOfRangeException">An offset is negative or not below its sample time, or the period is too long (see above).</exception>
    public DiscreteStateSpace LiftedFeedback(DiscreteStateSpace other, Rational offset, Rational otherOffset = default, bool positive = false) =>
        MultiRateLoop(other, offset, otherOffset, positive);

    private DiscreteStateSpace MultiRateLoop(DiscreteStateSpace other, Rational offset, Rational otherOffset, bool positive)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (other.Inputs != Outputs || other.Outputs != Inputs)
        {
            throw new ArgumentException($"The feedback block needs {Outputs} inputs and {Inputs} outputs.", nameof(other));
        }

        if (offset.IsNegative || offset >= SampleTime)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), offset, "The offset must be at least 0 and below the sample time.");
        }

        if (otherOffset.IsNegative || otherOffset >= other.SampleTime)
        {
            throw new ArgumentOutOfRangeException(nameof(otherOffset), otherOffset, "The offset must be at least 0 and below the sample time.");
        }

        // all instants are multiples of the base step, the greatest common divisor of the periods and offsets
        var step = Gcd(Gcd(SampleTime, other.SampleTime), Gcd(offset, otherOffset));
        var period = SampleTime * other.SampleTime / Gcd(SampleTime, other.SampleTime);
        var ticksExact = period / step;
        var own = period / SampleTime;
        int m = Inputs, p = Outputs;
        int maxInstants = 16 / Math.Max(m, p);
        if (own > maxInstants || ticksExact > MaxResampleFactor)
        {
            throw new ArgumentOutOfRangeException(nameof(other),
                $"The common period may hold at most {maxInstants} instants of this block and {MaxResampleFactor} base steps.");
        }

        int ticks = (int)ticksExact.Numerator, count = (int)own.Numerator;
        int every = (int)(SampleTime / step).Numerator, otherEvery = (int)(other.SampleTime / step).Numerator;
        int first = (int)(offset / step).Numerator, otherFirst = (int)(otherOffset / step).Numerator;

        int n = States, nh = other.States;
        int held = first > 0 ? p : 0, otherHeld = otherFirst > 0 ? m : 0;
        int states = n + nh + held + otherHeld;
        int width = states + count * m;

        var a = RMat.From(A); var b = RMat.From(B); var c = RMat.From(C); var d = RMat.From(D);
        var ah = RMat.From(other.A); var bh = RMat.From(other.B); var ch = RMat.From(other.C); var dh = RMat.From(other.D);
        var sigma = positive ? Rational.One : -Rational.One;

        // every signal is a matrix over (state at the start of the period, stacked references)
        Rational[,] Unit(int rows, int from)
        {
            var r = new Rational[rows, width];
            for (int i = 0; i < rows; i++)
            {
                r[i, from + i] = Rational.One;
            }

            return r;
        }

        var x = Unit(n, 0);
        var xh = Unit(nh, n);
        var v = held > 0 ? Unit(p, n + nh) : new Rational[p, width];
        var vh = otherHeld > 0 ? Unit(m, n + nh + held) : new Rational[m, width];
        var rows = new Rational[count * p, width];
        Rational[,]? loop = null;
        int sample = 0;
        for (int t = 0; t < ticks; t++)
        {
            bool now = t >= first && (t - first) % every == 0;
            bool otherNow = t >= otherFirst && (t - otherFirst) % otherEvery == 0;
            Rational[,]? reference = now ? Unit(m, states + sample * m) : null;
            if (now && otherNow)
            {
                // y = C x + D (r + s (C_H x_H + D_H y))
                loop ??= RMat.Inverse(RMat.Add(RMat.Identity(p), RMat.Scale(RMat.Mul(d, dh), sigma), subtract: true))
                    ?? throw new InvalidOperationException("The algebraic loop has no solution: I - s D D_H is singular.");
                var free = RMat.Mul(ch, xh);
                var y = RMat.Mul(loop, RMat.Add(RMat.Mul(c, x), RMat.Mul(d, RMat.Add(reference!, RMat.Scale(free, sigma)))));
                vh = RMat.Add(free, RMat.Mul(dh, y));
                var u = RMat.Add(reference!, RMat.Scale(vh, sigma));
                v = y;
                x = RMat.Add(RMat.Mul(a, x), RMat.Mul(b, u));
                xh = RMat.Add(RMat.Mul(ah, xh), RMat.Mul(bh, y));
            }
            else if (now)
            {
                var u = RMat.Add(reference!, RMat.Scale(vh, sigma));
                v = RMat.Add(RMat.Mul(c, x), RMat.Mul(d, u));
                x = RMat.Add(RMat.Mul(a, x), RMat.Mul(b, u));
            }
            else if (otherNow)
            {
                vh = RMat.Add(RMat.Mul(ch, xh), RMat.Mul(dh, v));
                xh = RMat.Add(RMat.Mul(ah, xh), RMat.Mul(bh, v));
            }

            if (now)
            {
                Put(rows, v, sample * p, 0);
                sample++;
            }
        }

        var next = new Rational[states, width];
        Put(next, x, 0, 0);
        Put(next, xh, n, 0);
        if (held > 0)
        {
            Put(next, v, n + nh, 0);
        }

        if (otherHeld > 0)
        {
            Put(next, vh, n + nh + held, 0);
        }

        Steps.Add($"Lifting over the common period {period}: {count} samples of this block, {(int)(period / other.SampleTime).Numerator} of the feedback block");
        return new DiscreteStateSpace(
            RMat.ToMatrix(Slice(next, 0, states)),
            RMat.ToMatrix(Slice(next, states, count * m)),
            RMat.ToMatrix(Slice(rows, 0, states)),
            RMat.ToMatrix(Slice(rows, states, count * m)),
            period,
            IsExact && other.IsExact);
    }

    private static Rational[,] Slice(Rational[,] source, int column, int columns)
    {
        var r = new Rational[source.GetLength(0), columns];
        for (int i = 0; i < r.GetLength(0); i++)
        {
            for (int j = 0; j < columns; j++)
            {
                r[i, j] = source[i, column + j];
            }
        }

        return r;
    }

    // the greatest common divisor of two non-negative rationals: the largest number of which both are integer multiples
    private static Rational Gcd(Rational x, Rational y) => new(
        System.Numerics.BigInteger.GreatestCommonDivisor(x.Numerator * y.Denominator, y.Numerator * x.Denominator),
        x.Denominator * y.Denominator);

    /// <summary>
    /// The same loop for a static gain $K$ computed every <paramref name="factor"/> fast periods and held in between:
    /// $u_{jN+i} = r_{jN+i} - K y_{jN}$. See <see cref="LiftedFeedback(DiscreteStateSpace, bool)"/>.
    /// </summary>
    /// <param name="k">The gain, inputs by outputs.</param>
    /// <param name="factor">The ratio $N$, limited as in <see cref="Lift"/>.</param>
    /// <param name="positive">Positive instead of negative feedback.</param>
    public DiscreteStateSpace LiftedFeedback(Matrix k, int factor, bool positive = false)
    {
        ArgumentNullException.ThrowIfNull(k);
        if (k.Rows != Inputs || k.Columns != Outputs)
        {
            throw new ArgumentException($"The feedback gain must be {Inputs} by {Outputs}.", nameof(k));
        }

        var lifted = Lift(factor);
        var (hold, sample) = HoldAndSample(factor);
        return lifted.Feedback(RMat.ToMatrix(RMat.Mul(hold, RMat.Mul(RMat.From(k), sample))), positive);
    }

    // hold repeats one input vector N times, sample picks the first of N stacked output vectors
    private (Rational[,] Hold, Rational[,] Sample) HoldAndSample(int factor)
    {
        var hold = new Rational[factor * Inputs, Inputs];
        for (int i = 0; i < factor; i++)
        {
            Put(hold, RMat.Identity(Inputs), i * Inputs, 0);
        }

        var sample = new Rational[Outputs, factor * Outputs];
        Put(sample, RMat.Identity(Outputs), 0, 0);
        return (hold, sample);
    }

    private DiscreteStateSpace Close(Rational[,] a2, Rational[,] b2, Rational[,] c2, Rational[,] d2, bool positive, bool exact) =>
        Wrap(_model.Close(a2, b2, c2, d2, positive), exact);

    private DiscreteStateSpace Wrap(StateSpace m, bool exact) => new(m.A, m.B, m.C, m.D, SampleTime, exact);

    private static void Put(Rational[,] target, Rational[,] block, int row, int column)
    {
        for (int i = 0; i < block.GetLength(0); i++)
        {
            for (int j = 0; j < block.GetLength(1); j++)
            {
                target[row + i, column + j] = block[i, j];
            }
        }
    }
}
