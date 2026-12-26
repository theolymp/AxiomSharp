using System.Collections.Immutable;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

public sealed partial class DiscreteStateSpace
{
    /// <summary>The parallel connection $G + H$: the same input, added outputs.</summary>
    /// <exception cref="ArgumentException">The sizes or sample times do not fit.</exception>
    public static DiscreteStateSpace operator +(DiscreteStateSpace g, DiscreteStateSpace h) => g.Wrap(g._model + h.At(g), g.IsExact && h.IsExact);

    /// <summary>The difference $G - H$ of two parallel models.</summary>
    /// <exception cref="ArgumentException">The sizes or sample times do not fit.</exception>
    public static DiscreteStateSpace operator -(DiscreteStateSpace g, DiscreteStateSpace h) => g.Wrap(g._model - h.At(g), g.IsExact && h.IsExact);

    /// <summary>The series connection $GH$ in which $H$ acts first.</summary>
    /// <exception cref="ArgumentException">The sizes or sample times do not fit.</exception>
    public static DiscreteStateSpace operator *(DiscreteStateSpace g, DiscreteStateSpace h) => g.Wrap(g._model * h.At(g), g.IsExact && h.IsExact);

    /// <summary>The model with the output scaled by <paramref name="k"/>.</summary>
    public static DiscreteStateSpace operator *(Rational k, DiscreteStateSpace g) => g.Wrap(k * g._model, g.IsExact);

    /// <summary>The controllability Gramian $W_c = \sum_{k\ge0}A^kBB^{T}(A^{T})^k$, exact, from $AW_cA^{T} - W_c + BB^{T} = 0$.</summary>
    /// <exception cref="InvalidOperationException">The model is not stable.</exception>
    /// <exception cref="ArgumentException">The model has more than 16 states.</exception>
    public Matrix ControllabilityGramian() => RMat.ToMatrix(_model.Gramian(ofOutput: false, discrete: true));

    /// <summary>The observability Gramian $W_o = \sum_{k\ge0}(A^{T})^kC^{T}CA^k$, exact, from $A^{T}W_oA - W_o + C^{T}C = 0$.</summary>
    /// <exception cref="InvalidOperationException">The model is not stable.</exception>
    /// <exception cref="ArgumentException">The model has more than 16 states.</exception>
    public Matrix ObservabilityGramian() => RMat.ToMatrix(_model.Gramian(ofOutput: true, discrete: true));

    /// <summary>
    /// The square of the $H_2$ norm, exact: the sum of all squared entries of the impulse response, $\operatorname{tr}(CW_cC^{T} + DD^{T})$.
    /// </summary>
    /// <exception cref="InvalidOperationException">The model is not stable.</exception>
    /// <exception cref="ArgumentException">The model has more than 16 states.</exception>
    public Rational H2NormSquared() => _model.SquaredNorm(discrete: true);

    /// <summary>The $H_2$ norm to <paramref name="digits"/> decimal places.</summary>
    /// <exception cref="InvalidOperationException">The model is not stable.</exception>
    /// <exception cref="ArgumentException">The model has more than 16 states.</exception>
    public Rational H2Norm(int digits) => StateSpace.Root(H2NormSquared(), digits);

    /// <summary>The $H_\infty$ norm to <paramref name="digits"/> decimal places, the largest gain over all frequencies and input directions; see <see cref="PeakGain(int)"/>.</summary>
    /// <exception cref="InvalidOperationException">The model is not stable.</exception>
    /// <exception cref="ArgumentException">The model has more than 32 states.</exception>
    /// <exception cref="NotSupportedException">The model has more than 8 inputs and more than 8 outputs.</exception>
    public Rational HInfinityNorm(int digits) => PeakGain(digits).Gain;

    /// <summary>The largest gain over all frequencies and its frequency to <paramref name="digits"/> decimal places; see <see cref="DiscreteTransferMatrix.PeakGain(int)"/>.</summary>
    /// <exception cref="InvalidOperationException">The model is not stable.</exception>
    /// <exception cref="ArgumentException">The model has more than 32 states.</exception>
    /// <exception cref="NotSupportedException">The model has more than 8 inputs and more than 8 outputs.</exception>
    public PeakGain PeakGain(int digits) => IsStable
        ? ToTransferMatrix().PeakGain(digits)
        : throw new InvalidOperationException("The peak gain is finite only for a stable model.");

    /// <summary>The Hankel singular values, largest first, to <paramref name="digits"/> decimal places; see <see cref="StateSpace.HankelSingularValues"/>.</summary>
    /// <exception cref="InvalidOperationException">The model is not stable.</exception>
    /// <exception cref="ArgumentException">The model has more than 16 states.</exception>
    public ImmutableArray<Rational> HankelSingularValues(int digits) => _model.HankelValues(digits, discrete: true);

    private StateSpace At(DiscreteStateSpace other) => SampleTime == other.SampleTime
        ? _model
        : throw new ArgumentException("Both blocks must have the same sample time.");
}
