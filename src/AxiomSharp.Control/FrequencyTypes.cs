using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control;

/// <summary>Samples of a Bode plot at logarithmically spaced angular frequencies.</summary>
/// <param name="Omega">Angular frequencies in rad/s.</param>
/// <param name="MagnitudeDb">$20\log_{10}|G(j\omega)|$ in dB.</param>
/// <param name="PhaseDegrees">The phase of $G(j\omega)$ in degrees (continuous, see <see cref="TransferFunction.PhaseRadiansAt(double)"/>).</param>
public sealed partial record BodeData(ImmutableArray<double> Omega, ImmutableArray<double> MagnitudeDb, ImmutableArray<double> PhaseDegrees);

/// <summary>Largest and smallest singular values of a transfer matrix over a logarithmic frequency grid.</summary>
/// <param name="Omega">Angular frequencies in rad/s.</param>
/// <param name="MaxSingularValue">$\bar\sigma(G(j\omega))$, the gain in the strongest direction.</param>
/// <param name="MinSingularValue">$\underline\sigma(G(j\omega))$, the gain in the weakest direction.</param>
public sealed partial record SingularValueData(ImmutableArray<double> Omega, ImmutableArray<double> MaxSingularValue, ImmutableArray<double> MinSingularValue);

/// <summary>Samples of the Nyquist curve $G(j\omega)$.</summary>
/// <param name="Omega">Angular frequencies in rad/s.</param>
/// <param name="Real">Real parts.</param>
/// <param name="Imaginary">Imaginary parts.</param>
public sealed partial record NyquistData(ImmutableArray<double> Omega, ImmutableArray<double> Real, ImmutableArray<double> Imaginary);

/// <summary>A corner frequency $|p|$ of a pole or zero $p \ne 0$.</summary>
/// <param name="Omega">The frequency as an expression (exact for rational roots and complex pairs of a quadratic factor).</param>
/// <param name="Value">Its decimal value.</param>
/// <param name="IsPole"><c>true</c> for a pole, <c>false</c> for a zero.</param>
/// <param name="Multiplicity">Multiplicity of the root.</param>
public sealed record CornerFrequency(Expression Omega, double Value, bool IsPole, int Multiplicity);

/// <summary>A crossover frequency (exact expression and decimal value).</summary>
public sealed record Crossover(Expression Omega, double Value);

/// <summary>A stability margin: exact expression, decimal value and the crossover frequency where it is measured.</summary>
/// <param name="Exact">The margin as an expression (a factor for the gain margin, radians for the phase margin).</param>
/// <param name="Value">Its decimal value.</param>
/// <param name="At">The crossover frequency.</param>
public sealed record StabilityMargin(Expression Exact, double Value, Crossover At);

/// <summary>A breakaway or break-in point of the root locus.</summary>
/// <param name="S">The point on the real axis.</param>
/// <param name="Value">Its decimal value.</param>
/// <param name="Gain">The gain $K &gt; 0$ for which two branches meet there.</param>
public sealed record BreakawayPoint(Expression S, double Value, double Gain);

/// <summary>Basic facts about the root locus of $1 + K\,G(s) = 0$, $K &gt; 0$.</summary>
/// <param name="Branches">Number of branches (the order of $G$).</param>
/// <param name="AsymptoteAnglesDegrees">Angles $(2k+1)\cdot 180^\circ/(n-m)$ of the asymptotes, in $(-180, 180]$ and ascending (empty when $n = m$).</param>
/// <param name="Centroid">Real-axis intersection of the asymptotes $(\sum p_i - \sum z_j)/(n-m)$, or <c>null</c> without asymptotes.</param>
/// <param name="Breakaways">Real points with $dK/ds = 0$ and $K &gt; 0$, ascending.</param>
/// <param name="CriticalGain">Upper end of the stable gain range (Routh), or <c>null</c> if there is none.</param>
/// <param name="CriticalGainValue">Its decimal value.</param>
/// <param name="CrossingFrequency">Where the locus crosses the imaginary axis at the critical gain, or <c>null</c>.</param>
public sealed partial record RootLocusInfo(
    int Branches,
    ImmutableArray<Rational> AsymptoteAnglesDegrees,
    Rational? Centroid,
    ImmutableArray<BreakawayPoint> Breakaways,
    Expression? CriticalGain,
    double? CriticalGainValue,
    Crossover? CrossingFrequency);
