using System.Numerics;

namespace AxiomSharp.Optics;

public sealed partial record ThinFilm
{
    /// <summary>
    /// The reflectance at many vacuum wavelengths in double precision, for spectra and fits: the indices, angles and
    /// thicknesses are rounded once, then the characteristic matrices are multiplied per wavelength without allocations
    /// per layer. Relative to <see cref="Reflectance(int)"/> the absolute error is near $10^{-14}$ per layer.
    /// </summary>
    /// <param name="wavelengths">The wavelengths in metres, or in the unit of the thicknesses.</param>
    /// <param name="reflectance">Receives one value per wavelength.</param>
    /// <exception cref="ArgumentException">The lengths differ, or a wavelength is not positive and finite.</exception>
    /// <exception cref="InvalidOperationException">A layer is given by its phase, or the film contains letters.</exception>
    public void Reflectance(ReadOnlySpan<double> wavelengths, Span<double> reflectance) => Spectrum(wavelengths, reflectance, false);

    /// <summary><see cref="Reflectance(ReadOnlySpan{double}, Span{double})"/> with wavelengths as quantities.</summary>
    public void Reflectance(ReadOnlySpan<Length<double>> wavelengths, Span<double> reflectance) => Spectrum(Metres(wavelengths), reflectance, false);

    /// <summary>The transmittance at many vacuum wavelengths in double precision, see <see cref="Reflectance(ReadOnlySpan{double}, Span{double})"/>.</summary>
    public void Transmittance(ReadOnlySpan<double> wavelengths, Span<double> transmittance) => Spectrum(wavelengths, transmittance, true);

    /// <summary><see cref="Transmittance(ReadOnlySpan{double}, Span{double})"/> with wavelengths as quantities.</summary>
    public void Transmittance(ReadOnlySpan<Length<double>> wavelengths, Span<double> transmittance) => Spectrum(Metres(wavelengths), transmittance, true);

    private static double[] Metres(ReadOnlySpan<Length<double>> wavelengths)
    {
        var metres = new double[wavelengths.Length];
        for (int i = 0; i < metres.Length; i++)
        {
            metres[i] = wavelengths[i].Meters;
        }

        return metres;
    }

    private void Spectrum(ReadOnlySpan<double> wavelengths, Span<double> results, bool transmitted)
    {
        if (wavelengths.Length != results.Length)
        {
            throw new ArgumentException($"{wavelengths.Length} wavelengths need as many results, not {results.Length}.", nameof(results));
        }

        foreach (var wavelength in wavelengths)
        {
            if (!(wavelength > 0 && double.IsFinite(wavelength)))
            {
                throw new ArgumentException($"A wavelength must be positive and finite, not {wavelength}.", nameof(wavelengths));
            }
        }

        if (Layers.Any(l => l.Phase is not null))
        {
            throw new InvalidOperationException("A spectrum needs layers given by their thickness: a phase belongs to one wavelength.");
        }

        CheckAngle();
        static double Number(Expression e) => OpticsMath.Value(e, 20).ToDouble();
        Complex Value(ComplexExpression z) => new(Number(z.Real), Number(z.Imaginary));

        // per layer: admittance and 2 pi d cos(theta) (n, k)
        var layers = new (Complex Eta, double Real, double Imaginary)[Layers.Length];
        for (int j = 0; j < layers.Length; j++)
        {
            var layer = Layers[j];
            double scale = 2 * Math.PI * Number(layer.Thickness!.Value) * Number(Cosine(layer.Index.N));
            layers[j] = (Value(Admittance(layer.Index)), scale * Number(layer.Index.N), scale * Number(layer.Index.Extinction));
        }

        var ambient = Value(Admittance(Ambient));
        var substrate = Value(Admittance(Substrate));
        for (int w = 0; w < wavelengths.Length; w++)
        {
            Complex b = Complex.One, c = substrate;
            double decay = 0;
            for (int j = layers.Length - 1; j >= 0; j--)
            {
                var (eta, real, imaginary) = layers[j];
                var (sin, cos) = Math.SinCos(real / wavelengths[w]);

                // cosh and sinh of the absorption, divided by their growth e^k, which is collected in 'decay'
                double k = imaginary / wavelengths[w];
                double fade = Math.Exp(-2 * k), cosh = 0.5 * (1 + fade), sinh = 0.5 * (1 - fade);
                decay += k;
                var cosine = new Complex(cos * cosh, -sin * sinh);
                var sine = new Complex(sin * cosh, cos * sinh);
                var timesI = new Complex(-sine.Imaginary, sine.Real);
                (b, c) = (cosine * b - timesI / eta * c, cosine * c - timesI * eta * b);
            }

            var sum = ambient * b + c;
            double norm = sum.Real * sum.Real + sum.Imaginary * sum.Imaginary;
            if (transmitted)
            {
                results[w] = 4 * ambient.Real * substrate.Real / norm * Math.Exp(-2 * decay);
            }
            else
            {
                var difference = ambient * b - c;
                results[w] = (difference.Real * difference.Real + difference.Imaginary * difference.Imaginary) / norm;
            }
        }
    }
}
