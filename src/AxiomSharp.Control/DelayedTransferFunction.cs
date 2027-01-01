using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

using CQ = AxiomSharp.Core.NumberSystems.ComplexOf<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Control;

/// <summary>
/// A rational transfer function behind a real dead time, $L(s) = G(s)\,e^{-sT}$. It is not a rational function: frequency
/// response, crossovers and the stability of the unity feedback loop are computed for the true delay, to a requested number of digits.
/// Use <see cref="Pade"/> for a rational approximation.
/// </summary>
/// <remarks>
/// The closed loop of $L$ with unity negative feedback has the characteristic equation $D(s) + N(s)\,e^{-sT} = 0$. A root $s = j\omega$ needs
/// $|D(j\omega)| = |N(j\omega)|$, so the frequencies are the positive roots $\omega^2$ of the polynomial $\Delta(\omega^2) = |D|^2 - |N|^2$, independent
/// of $T$, and the delays are $T_k = (\theta + 2\pi k)/\omega$ with $\theta = \arg G(j\omega) + \pi$ reduced to $[0, 2\pi)$. At every such delay a pair of
/// roots crosses the axis to the right where $\Delta$ increases and to the left where it decreases, which counts the right half plane roots for any $T$.
/// </remarks>
public sealed partial class DelayedTransferFunction
{
    internal DelayedTransferFunction(TransferFunction rational, Rational delay)
    {
        Rational = rational;
        Delay = delay;
    }

    /// <summary>The rational part $G(s)$.</summary>
    public TransferFunction Rational { get; }

    /// <summary>The dead time $T \ge 0$.</summary>
    public Rational Delay { get; }

    /// <summary>The series connection of this system with the rational Padé approximation of its delay, $G(s)\,R_{n,n}(sT)$.</summary>
    public TransferFunction Pade(int order) => Rational * TransferFunction.PadeDelay(Delay, order);

    /// <summary>The same with $\omega$ given with its unit (rad/s); a frequency in Hz does not fit, since $2\pi f$ is not rational.</summary>
    public CQ FrequencyResponseAt(AngularValue omega, int digits) =>
        FrequencyResponseAt(omega.RadiansPerSecond, digits);

    /// <summary>$G(j\omega)\,e^{-j\omega T}$ with real and imaginary part to <paramref name="digits"/> decimal places.</summary>
    /// <exception cref="NotSupportedException">A pole lies at $j\omega$.</exception>
    public CQ FrequencyResponseAt(Rational omega, int digits)
    {
        var g = Rational.FrequencyResponseAt(omega);
        int guard = digits + 10 + Magnitude(Core.NumberSystems.Rational.Abs(g.Re) + Core.NumberSystems.Rational.Abs(g.Im));
        var angle = omega * Delay;
        var cos = RationalMath.Cos(angle, guard);
        var sin = RationalMath.Sin(angle, guard);
        return new CQ(RationalMath.Round(g.Re * cos + g.Im * sin, digits), RationalMath.Round(g.Im * cos - g.Re * sin, digits));
    }

    /// <summary>The same with $\omega$ given with its unit (rad/s); a frequency in Hz does not fit, since $2\pi f$ is not rational.</summary>
    public Rational MagnitudeAt(AngularValue omega, int digits) =>
        MagnitudeAt(omega.RadiansPerSecond, digits);

    /// <summary>$|L(j\omega)| = |G(j\omega)|$ to <paramref name="digits"/> decimal places (the delay does not change the gain).</summary>
    public Rational MagnitudeAt(Rational omega, int digits) => Rational.MagnitudeAt(omega, digits);

    /// <summary>The same with $\omega$ given with its unit (rad/s); a frequency in Hz does not fit, since $2\pi f$ is not rational.</summary>
    public Rational PhaseRadiansAt(AngularValue omega, int digits) =>
        PhaseRadiansAt(omega.RadiansPerSecond, digits);

    /// <summary>The continuous phase $\arg G(j\omega) - \omega T$ in radians to <paramref name="digits"/> decimal places.</summary>
    public Rational PhaseRadiansAt(Rational omega, int digits)
        => RationalMath.Round(Rational.PhaseRadiansAt(omega, digits + 5) - omega * Delay, digits);

    /// <summary>The frequencies with $|L(j\omega)| = 1$; they are those of $G$.</summary>
    public ImmutableArray<Crossover> GainCrossovers() => Rational.GainCrossovers();

    /// <summary>
    /// All frequencies $0 &lt; \omega \le$ <paramref name="maxOmega"/> at which $L(j\omega)$ is a negative real number, ascending, to
    /// <paramref name="digits"/> decimal places. A delay has infinitely many of them, hence the bound.
    /// </summary>
    /// <remarks>
    /// The phase $\arg G(j\omega) - \omega T$ is split at the roots of its derivative (a polynomial), so it is monotonic on every piece,
    /// and each odd multiple of $\pi$ in a piece is found by bisection. A crossover where the phase only touches $-\pi$ is not reported.
    /// </remarks>
    /// <exception cref="NotSupportedException">$G$ has zeros or poles on the imaginary axis other than at the origin, or there are more than 1000 crossovers.</exception>
    public ImmutableArray<Rational> PhaseCrossovers(Rational maxOmega, int digits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maxOmega, Core.NumberSystems.Rational.Zero);
        ArgumentOutOfRangeException.ThrowIfNegative(digits);
        return Rational.DelayedPhaseCrossovers(Delay, maxOmega, digits);
    }

    /// <summary>
    /// The phase margin in degrees of $L$: $\pi + \arg L(j\omega_{gc})$ reduced to $(-180^\circ, 180^\circ]$, at the gain crossover where it is
    /// smallest in magnitude; <c>null</c> without a gain crossover.
    /// </summary>
    public Rational? PhaseMarginDegrees(int digits) => Rational.DelayedPhaseMarginDegrees(Delay, digits);

    /// <summary>
    /// The number of poles of the unity feedback loop $L/(1+L)$ in the open right half plane, counted for the true delay.
    /// </summary>
    /// <exception cref="NotSupportedException">$|G(\infty)| \ge 1$, or $1 + G$ has a repeated root on the imaginary axis (with $T &gt; 0$).</exception>
    public BigInteger ClosedLoopRhpPoles() => Rational.DelayedRhpPoles(Delay);

    /// <summary>Whether all poles of the unity feedback loop lie in the open left half plane.</summary>
    /// <exception cref="NotSupportedException">As for <see cref="ClosedLoopRhpPoles"/>.</exception>
    public bool IsStable => Rational.DelayedIsStable(Delay);

    /// <summary>
    /// The additional delay the stable unity feedback loop tolerates, to <paramref name="digits"/> decimal places;
    /// <c>null</c> when it stays stable for every additional delay.
    /// </summary>
    /// <exception cref="InvalidOperationException">The loop with the delay $T$ is not stable.</exception>
    public Rational? DelayMargin(int digits)
    {
        if (!IsStable)
        {
            throw new InvalidOperationException($"The loop with delay {Delay} is not stable, so it has no delay margin.");
        }

        return Rational.NextCriticalDelay(Delay, digits) is { } next ? RationalMath.Round(next - Delay, digits) : null;
    }

    /// <inheritdoc />
    public override string ToString() => $"{Rational} * exp(-{Delay} s)";

    /// <summary>LaTeX of $G(s)\,e^{-sT}$.</summary>
    public string ToLatex() => $"{Rational.ToLatex()} \\, e^{{-{LatexFormatter.Format(Delay)} s}}";

    private static int Magnitude(Rational x) =>
        x <= Core.NumberSystems.Rational.One ? 0 : (int)Math.Ceiling(BigInteger.Log10(x.Numerator / x.Denominator + 1));
}
