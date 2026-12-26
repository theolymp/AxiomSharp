using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Control;

public sealed partial class StateSpace
{
    /// <summary>
    /// The controllability Gramian $W_c = \int_0^\infty e^{At}BB^{T}e^{A^{T}t}\,dt$, exact, from $AW_c + W_cA^{T} + BB^{T} = 0$. The least input energy that
    /// drives the state from 0 to $x$ is $x^{T}W_c^{-1}x$.
    /// </summary>
    /// <exception cref="InvalidOperationException">The model is not stable.</exception>
    /// <exception cref="ArgumentException">The model has more than 16 states.</exception>
    public Matrix ControllabilityGramian() => RMat.ToMatrix(Gramian(ofOutput: false, discrete: false));

    /// <summary>
    /// The observability Gramian $W_o = \int_0^\infty e^{A^{T}t}C^{T}Ce^{At}\,dt$, exact, from $A^{T}W_o + W_oA + C^{T}C = 0$. The output energy of the free
    /// motion from $x$ is $x^{T}W_ox$.
    /// </summary>
    /// <exception cref="InvalidOperationException">The model is not stable.</exception>
    /// <exception cref="ArgumentException">The model has more than 16 states.</exception>
    public Matrix ObservabilityGramian() => RMat.ToMatrix(Gramian(ofOutput: true, discrete: false));

    /// <summary>
    /// The square of the $H_2$ norm, exact: $\|G\|_2^2 = \int_0^\infty \operatorname{tr}\left(g(t)^{T}g(t)\right)dt = \operatorname{tr}(CW_cC^{T})$ with
    /// the impulse response $g$. It is the output variance under white noise of unit intensity.
    /// </summary>
    /// <exception cref="InvalidOperationException">The model is not stable, or $D \neq 0$ (the norm is infinite).</exception>
    /// <exception cref="ArgumentException">The model has more than 16 states.</exception>
    public Rational H2NormSquared() => SquaredNorm(discrete: false);

    /// <summary>The $H_2$ norm to <paramref name="digits"/> decimal places, the root of <see cref="H2NormSquared"/>.</summary>
    /// <exception cref="InvalidOperationException">The model is not stable, or $D \neq 0$ (the norm is infinite).</exception>
    /// <exception cref="ArgumentException">The model has more than 16 states.</exception>
    public Rational H2Norm(int digits) => Root(H2NormSquared(), digits);

    /// <summary>The $H_\infty$ norm to <paramref name="digits"/> decimal places, the largest gain over all frequencies and input directions; see <see cref="PeakGain(int)"/>.</summary>
    /// <exception cref="InvalidOperationException">The model is not stable.</exception>
    /// <exception cref="ArgumentException">The model has more than 32 states.</exception>
    /// <exception cref="NotSupportedException">The model has more than 8 inputs and more than 8 outputs.</exception>
    public Rational HInfinityNorm(int digits) => PeakGain(digits).Gain;

    /// <summary>The largest gain over all frequencies and its frequency to <paramref name="digits"/> decimal places; see <see cref="TransferMatrix.PeakGain(int)"/>.</summary>
    /// <exception cref="InvalidOperationException">The model is not stable.</exception>
    /// <exception cref="ArgumentException">The model has more than 32 states.</exception>
    /// <exception cref="NotSupportedException">The model has more than 8 inputs and more than 8 outputs.</exception>
    public PeakGain PeakGain(int digits) => IsStable
        ? ToTransferMatrix().PeakGain(digits)
        : throw new InvalidOperationException("The peak gain is finite only for a stable model.");

    /// <summary>
    /// The Hankel singular values, largest first, to <paramref name="digits"/> decimal places: $\sigma_i = \sqrt{\lambda_i(W_cW_o)}$. A small value marks a state
    /// that is hard to reach and hard to see; a value 0 is a state that a minimal realization does not have.
    /// </summary>
    /// <exception cref="InvalidOperationException">The model is not stable.</exception>
    /// <exception cref="ArgumentException">The model has more than 16 states.</exception>
    public ImmutableArray<Rational> HankelSingularValues(int digits) => HankelValues(digits, discrete: false);

    internal Rational[,] Gramian(bool ofOutput, bool discrete)
    {
        RMat.CheckSize(States, "A", Lyapunov.Limit);
        if (!(discrete ? new DiscreteStateSpace(A, B, C, D, Rational.One).IsStable : IsStable))
        {
            throw new InvalidOperationException("Gramians and norms need a stable model.");
        }

        var a = ToRational(A);
        var factor = ofOutput ? RMat.Transpose(ToRational(C)) : ToRational(B);
        return Lyapunov.Solve(ofOutput ? RMat.Transpose(a) : a, RMat.Mul(factor, RMat.Transpose(factor)), discrete);
    }

    internal Rational SquaredNorm(bool discrete)
    {
        var d = ToRational(D);
        var direct = Rational.Zero;
        foreach (var x in d)
        {
            direct += x * x;
        }

        if (!discrete && !direct.IsZero)
        {
            throw new InvalidOperationException("The H2 norm of a continuous model with feed-through is infinite.");
        }

        var c = ToRational(C);
        var gram = RMat.Mul(RMat.Mul(c, Gramian(ofOutput: false, discrete)), RMat.Transpose(c));
        for (int i = 0; i < Outputs; i++)
        {
            direct += gram[i, i];
        }

        return direct;
    }

    internal ImmutableArray<Rational> HankelValues(int digits, bool discrete)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(digits);
        var product = RMat.Mul(Gramian(ofOutput: false, discrete), Gramian(ofOutput: true, discrete));
        var roots = PolynomialRoots.Roots(RMat.CharPoly(product).Coefficients, EvaluationContext.Empty.WithDigits((2 * digits) + 4));
        return [.. roots.SelectMany(r => Enumerable.Repeat(r.Real, r.Multiplicity)).OrderDescending().Select(x => Root(x, digits))];
    }

    internal static Rational Root(Rational square, int digits) => square > Rational.Zero ? RationalMath.Sqrt(square, digits) : Rational.Zero;
}
