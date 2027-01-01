#nullable enable

using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;

using CQ = AxiomSharp.Core.NumberSystems.ComplexOf<AxiomSharp.Core.NumberSystems.Rational>;

namespace AxiomSharp.Control;

/// <summary>Bode samples with rational numbers: frequencies, gain in dB and unwrapped phase in degrees.</summary>
public sealed partial record ExactBodeData(ImmutableArray<Rational> Omega, ImmutableArray<Rational> MagnitudeDb, ImmutableArray<Rational> PhaseDegrees);

/// <summary>Nyquist samples: the response $G(j\omega)$ at each frequency is an exact rational complex number.</summary>
public sealed partial record ExactNyquistData(ImmutableArray<Rational> Omega, ImmutableArray<Rational> Real, ImmutableArray<Rational> Imaginary);

/// <summary>Largest and smallest singular value of $G(j\omega)$ at each frequency.</summary>
public sealed partial record ExactSingularValueData(ImmutableArray<Rational> Omega, ImmutableArray<Rational> Maximum, ImmutableArray<Rational> Minimum);

public sealed partial class TransferFunction
{
    /// <summary>The same with $\omega$ given with its unit (rad/s); a frequency in Hz does not fit, since $2\pi f$ is not rational.</summary>
    public CQ FrequencyResponseAt(AngularValue omega) =>
        FrequencyResponseAt(omega.RadiansPerSecond);

    /// <summary>The exact response $G(j\omega)$ at a rational frequency $\omega \ge 0$ (a rational complex number).</summary>
    /// <exception cref="NotSupportedException">A pole lies at $j\omega$.</exception>
    public CQ FrequencyResponseAt(Rational omega)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(omega, Rational.Zero, nameof(omega));
        var p = Split();
        var den = p.MagDen.Evaluate(omega);
        return den.IsZero
            ? throw new NotSupportedException($"A pole lies on the imaginary axis at omega = {omega}.")
            : new CQ(p.ReNum.Evaluate(omega) / den, p.ImNum.Evaluate(omega) / den);
    }

    /// <summary>The same with $\omega$ given with its unit (rad/s); a frequency in Hz does not fit, since $2\pi f$ is not rational.</summary>
    public Rational MagnitudeAt(AngularValue omega, int digits) =>
        MagnitudeAt(omega.RadiansPerSecond, digits);

    /// <summary>$|G(j\omega)|$ to <paramref name="digits"/> decimal places.</summary>
    public Rational MagnitudeAt(Rational omega, int digits)
    {
        var g = FrequencyResponseAt(omega);
        return RationalMath.Sqrt(g.Re * g.Re + g.Im * g.Im, digits);
    }

    /// <summary>The same with $\omega$ given with its unit (rad/s); a frequency in Hz does not fit, since $2\pi f$ is not rational.</summary>
    public Rational MagnitudeDbAt(AngularValue omega, int digits) =>
        MagnitudeDbAt(omega.RadiansPerSecond, digits);

    /// <summary>$20\log_{10}|G(j\omega)|$ to about <paramref name="digits"/> decimal places.</summary>
    public Rational MagnitudeDbAt(Rational omega, int digits)
    {
        var g = FrequencyResponseAt(omega);
        return Decibels(g.Re * g.Re + g.Im * g.Im, 10, digits);
    }

    /// <summary>The same with $\omega$ given with its unit (rad/s); a frequency in Hz does not fit, since $2\pi f$ is not rational.</summary>
    public Rational PhaseRadiansAt(AngularValue omega, int digits) =>
        PhaseRadiansAt(omega.RadiansPerSecond, digits);

    /// <summary>
    /// The continuous phase of $G(j\omega)$ in radians to <paramref name="digits"/> decimal places: the argument of the exact
    /// response plus the multiple of $2\pi$ of the branch convention of <see cref="PhaseRadiansAt(double)"/>. The multiple is decided
    /// exactly (Sturm counts and Cauchy indices, no roots), also right next to a zero or pole on the imaginary axis.
    /// </summary>
    public Rational PhaseRadiansAt(Rational omega, int digits)
    {
        var g = FrequencyResponseAt(omega);
        if (g.Re.IsZero && g.Im.IsZero)
        {
            throw new NotSupportedException($"The phase is undefined at a zero (omega = {omega}).");
        }

        var principal = RationalMath.Atan2(g.Im, g.Re, digits + 5);

        // the estimate differs from the principal value by nearly a whole number of turns
        var turns = Rational.Floor((PhaseEstimate(omega) - principal) / (2 * RationalMath.Pi(PhaseDigits)) + new Rational(1, 2));
        return RationalMath.Round(principal + 2 * turns * RationalMath.Pi(digits + 5), digits);
    }

    /// <summary>The gain margin in dB to <paramref name="digits"/> decimal places; <c>null</c> without phase crossover.</summary>
    public Rational? GainMarginDb(int digits) =>
        GainMargin() is { } m ? Decibels(m.Exact.Evaluate(EvaluationContext.Empty.WithDigits(digits + 10)), 20, digits) : null;

    /// <summary>The phase margin in degrees to <paramref name="digits"/> decimal places; <c>null</c> without gain crossover.</summary>
    public Rational? PhaseMarginDegrees(int digits) =>
        PhaseMargin() is { } m
            ? RationalMath.Round(m.Exact.Evaluate(EvaluationContext.Empty.WithDigits(digits + 10)) * 180 / RationalMath.Pi(digits + 10), digits)
            : null;

    /// <summary>Bode samples on a logarithmic grid with every number accurate to about <paramref name="digits"/> decimal places.</summary>
    public ExactBodeData Bode(Rational from, Rational to, int points, int digits)
    {
        var w = ExactLogSpace(from, to, points, digits);
        return new ExactBodeData(
            w,
            [.. w.Select(o => MagnitudeDbAt(o, digits))],
            [.. w.Select(o => RationalMath.Round(PhaseRadiansAt(o, digits + 5) * 180 / RationalMath.Pi(digits + 5), digits))]);
    }

    /// <summary>Nyquist samples on a logarithmic grid: the grid is rounded to <paramref name="digits"/> places, the response at it is exact.</summary>
    public ExactNyquistData Nyquist(Rational from, Rational to, int points, int digits)
    {
        var w = ExactLogSpace(from, to, points, digits);
        var g = w.Select(FrequencyResponseAt).ToArray();
        return new ExactNyquistData(w, [.. g.Select(v => v.Re)], [.. g.Select(v => v.Im)]);
    }

    internal static ImmutableArray<Rational> ExactLogSpace(Rational from, Rational to, int points, int digits)
    {
        if (from <= Rational.Zero || to <= from)
        {
            throw new ArgumentOutOfRangeException(nameof(from), "The frequencies must satisfy 0 < from < to.");
        }

        if (points < 2 || points > 10_000)
        {
            throw new ArgumentOutOfRangeException(nameof(points), "The number of points must be between 2 and 10000.");
        }

        var step = RationalMath.Ln(to / from, digits + 10) / (points - 1);
        return
        [
            .. Enumerable.Range(0, points).Select(k => k == 0 ? from
                : k == points - 1 ? to
                : RationalMath.Round(from * RationalMath.Exp(step * k, digits + 10), digits)),
        ];
    }

    private static Rational Decibels(Rational value, int factor, int digits) =>
        value.IsZero
            ? throw new NotSupportedException("The gain is zero: it has no value in decibels.")
            : RationalMath.Round(factor * RationalMath.Ln(value, digits + 10) / RationalMath.Ln(10, digits + 10), digits);
}
