using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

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

    /// <summary>A minimal realization: the controllable and observable part with the same transfer matrix, see <see cref="StateSpace.MinimalRealization"/>.</summary>
    /// <exception cref="ArgumentException">The model has more than 32 states.</exception>
    /// <exception cref="NotSupportedException">The transfer matrix is constant (a model without states).</exception>
    public DiscreteStateSpace MinimalRealization()
    {
        var m = _model.MinimalRealization();
        return new(m.A, m.B, m.C, m.D, SampleTime, IsExact);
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
    /// The loop of this fast block with a slow feedback block at an integer rate ratio $N = T_H / T_s$. Convention: at the start $jN$ of each
    /// slow period $H$ reads $y_{jN}$, and its output $v_j$ is held over the $N$ fast periods, $u_{jN+i} = r_{jN+i} - v_j$ ($+$ for positive
    /// feedback). The result is the lifted closed loop (<see cref="Lift"/>) at the sample time $T_H$: input the $N$ stacked references, output the
    /// $N$ stacked outputs, so the behaviour between the slow instants is seen. The algebraic loop at $jN$ is solved exactly.
    /// </summary>
    /// <param name="slow">The slow block, outputs of this model as inputs and inputs of this model as outputs.</param>
    /// <param name="positive">Positive instead of negative feedback.</param>
    /// <exception cref="ArgumentException">The sizes do not fit or the sample time of <paramref name="slow"/> is no integer multiple.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The ratio is beyond the limit of <see cref="Lift"/>.</exception>
    /// <exception cref="InvalidOperationException">The algebraic loop has no solution.</exception>
    public DiscreteStateSpace LiftedFeedback(DiscreteStateSpace slow, bool positive = false)
    {
        ArgumentNullException.ThrowIfNull(slow);
        if (slow.Inputs != Outputs || slow.Outputs != Inputs)
        {
            throw new ArgumentException($"The slow block needs {Outputs} inputs and {Inputs} outputs.", nameof(slow));
        }

        var ratio = slow.SampleTime / SampleTime;
        if (!ratio.Denominator.IsOne)
        {
            throw new ArgumentException("The slow sample time must be an integer multiple of the fast one.", nameof(slow));
        }

        int n = ratio > 16 ? 17 : (int)ratio.Numerator;
        var lifted = Lift(n);
        var (hold, sample) = HoldAndSample(n);
        var held = new DiscreteStateSpace(
            slow.A,
            RMat.ToMatrix(RMat.Mul(RMat.From(slow.B), sample)),
            RMat.ToMatrix(RMat.Mul(hold, RMat.From(slow.C))),
            RMat.ToMatrix(RMat.Mul(hold, RMat.Mul(RMat.From(slow.D), sample))),
            slow.SampleTime,
            slow.IsExact);
        return lifted.Feedback(held, positive);
    }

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

    private DiscreteStateSpace Close(Rational[,] a2, Rational[,] b2, Rational[,] c2, Rational[,] d2, bool positive, bool exact)
    {
        var a1 = RMat.From(A); var b1 = RMat.From(B); var c1 = RMat.From(C); var d1 = RMat.From(D);
        var sign = positive ? Rational.One : -Rational.One;
        var loop = RMat.Add(RMat.Identity(Outputs), RMat.Scale(RMat.Mul(d1, d2), sign), subtract: true);
        var e = RMat.Inverse(loop) ?? throw new InvalidOperationException("The algebraic loop through the feed-through matrices has no solution.");

        // y = Y1 x + Y2 x2 + Yr r and u = U1 x + U2 x2 + Ur r
        var sc2 = RMat.Scale(c2, sign);
        var sd2 = RMat.Scale(d2, sign);
        var y1 = RMat.Mul(e, c1);
        var y2 = RMat.Mul(e, RMat.Mul(d1, sc2));
        var yr = RMat.Mul(e, d1);
        var u1 = RMat.Mul(sd2, y1);
        var u2 = RMat.Add(sc2, RMat.Mul(sd2, y2));
        var ur = RMat.Add(RMat.Identity(Inputs), RMat.Mul(sd2, yr));

        int n1 = States, n2 = a2.GetLength(0);
        var a = new Rational[n1 + n2, n1 + n2];
        var b = new Rational[n1 + n2, Inputs];
        var c = new Rational[Outputs, n1 + n2];
        Put(a, RMat.Add(a1, RMat.Mul(b1, u1)), 0, 0);
        Put(a, RMat.Mul(b1, u2), 0, n1);
        Put(a, RMat.Mul(b2, y1), n1, 0);
        Put(a, RMat.Add(a2, RMat.Mul(b2, y2)), n1, n1);
        Put(b, RMat.Mul(b1, ur), 0, 0);
        Put(b, RMat.Mul(b2, yr), n1, 0);
        Put(c, y1, 0, 0);
        Put(c, y2, 0, n1);
        Steps.Add("Closed loop: the algebraic loop y = C x + D u, u = r -/+ y_H solved for y, state (x, x_H)");
        return new DiscreteStateSpace(RMat.ToMatrix(a), RMat.ToMatrix(b), RMat.ToMatrix(c), RMat.ToMatrix(yr), SampleTime, exact);
    }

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
