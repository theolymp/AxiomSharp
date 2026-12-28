using System.Numerics;
using System.Numerics.Tensors;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// Root mean square and related measures of periodic expressions, of spectra and of measured (<c>double</c>) samples.
/// The exact measures of a <see cref="Sequence"/> are its members <see cref="Sequence.MeanSquare"/>,
/// <see cref="Sequence.Rms()"/>, <see cref="Sequence.Peak"/> and <see cref="Sequence.CrestFactor()"/>.
/// </summary>
/// <remarks>
/// Parseval: for the DFT $X_k$ of $N$ samples, $\frac1N\sum_n x_n^2 = \frac1{N^2}\sum_{k=0}^{N-1}\lvert X_k\rvert^2$ (two-sided).
/// The one-sided densities of <see cref="SpectralEstimation"/> already contain the factor 2 and the window power
/// $U=\sum w_n^2$, so $\sum_k P_k\,\Delta f$ is the mean square directly (see <see cref="PowerSpectrum.BandMeanSquare"/>).
/// </remarks>
public static class Rms
{
    /// <summary>
    /// The RMS of a periodic expression $f(t)$ over one period, $\sqrt{\frac1T\int_0^T f(t)^2\,dt}$, or <c>null</c> if the integral
    /// has no closed form. The period is taken as given; that $f$ repeats with it is not checked.
    /// </summary>
    /// <param name="f">The signal as a function of <paramref name="t"/>.</param>
    /// <param name="t">The time variable.</param>
    /// <param name="period">The period $T$, positive.</param>
    public static Expression? OfPeriodic(Expression f, VariableExpression t, Expression period)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(t);
        ArgumentNullException.ThrowIfNull(period);
        var integral = Integration.Integrate(f * f, t, Expression.Constant(Rational.Zero), period);
        if (integral is DefiniteIntegral)
        {
            return null;
        }

        Steps.AddFormula("RMS over one period", $@"\sqrt{{\frac{{1}}{{{period.ToLatex()}}}\int_0^{{{period.ToLatex()}}} \left({f.ToLatex()}\right)^2 d{t.Name}}}");
        return Expression.Sqrt((integral / period).Simplify()).Simplify();
    }

    /// <summary>The mean square $\frac1{N^2}\sum_k\lvert X_k\rvert^2$ of the signal with the two-sided DFT $X$ (all $N$ bins).</summary>
    /// <remarks>Exact arithmetic on the given values; a DFT computed to some digits (<see cref="Dft.Transform(Sequence, int)"/>) gives that accuracy.</remarks>
    public static Rational MeanSquareOfDft(ReadOnlySpan<ComplexOf<Rational>> spectrum)
    {
        if (spectrum.IsEmpty)
        {
            throw new ArgumentException("The spectrum must not be empty.", nameof(spectrum));
        }

        var sum = Rational.Zero;
        foreach (var x in spectrum)
        {
            sum += x.Re * x.Re + x.Im * x.Im;
        }

        return sum / spectrum.Length / spectrum.Length;
    }

    /// <summary>The mean square of the measured signal with the two-sided DFT $X$.</summary>
    public static double MeanSquareOfDft(ReadOnlySpan<Complex> spectrum)
    {
        if (spectrum.IsEmpty)
        {
            throw new ArgumentException("The spectrum must not be empty.", nameof(spectrum));
        }

        double sum = 0;
        foreach (var x in spectrum)
        {
            sum += x.Real * x.Real + x.Imaginary * x.Imaginary;
        }

        return sum / spectrum.Length / spectrum.Length;
    }

    /// <summary>The mean square of measured samples.</summary>
    public static double MeanSquare(ReadOnlySpan<double> x) => x.IsEmpty
        ? throw new ArgumentException("The signal must not be empty.", nameof(x))
        : TensorPrimitives.SumOfSquares(x) / x.Length;

    /// <summary>The root mean square of measured samples.</summary>
    public static double Of(ReadOnlySpan<double> x) => Math.Sqrt(MeanSquare(x));

    /// <summary>The peak $\max\lvert x_n\rvert$ of measured samples.</summary>
    public static double Peak(ReadOnlySpan<double> x) => x.IsEmpty
        ? throw new ArgumentException("The signal must not be empty.", nameof(x))
        : Math.Abs(TensorPrimitives.MaxMagnitude(x));

    /// <summary>The crest factor of measured samples; <c>null</c> for silence.</summary>
    public static double? CrestFactor(ReadOnlySpan<double> x) => Of(x) is var rms && rms > 0 ? Peak(x) / rms : null;
}
