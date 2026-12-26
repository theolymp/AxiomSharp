using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control;

public sealed partial class DiscreteTransferMatrix
{
    /// <summary>
    /// The $H_\infty$ norm $\max_\omega\sigma_{\max}(H(e^{j\omega T_s}))$ to <paramref name="digits"/> decimal places; see <see cref="PeakGain(int)"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">An entry is not stable or not proper.</exception>
    /// <exception cref="NotSupportedException">More than 8 inputs and more than 8 outputs.</exception>
    public Rational HInfinityNorm(int digits) => PeakGain(digits).Gain;

    /// <summary>
    /// The largest singular value of $H(e^{j\omega T_s})$ over $0\le\omega\le\pi/T_s$ to <paramref name="digits"/> decimal places, and a frequency at which the
    /// gain agrees with it to these digits.
    /// </summary>
    /// <remarks>
    /// The substitution $z = \frac{1+s}{1-s}$ maps the imaginary axis to the unit circle and the left half-plane to its interior, so this is the exact peak gain of a
    /// continuous model; its frequency $v$ belongs to $\omega = \frac{2}{T_s}\arctan v$.
    /// </remarks>
    /// <exception cref="InvalidOperationException">An entry is not stable or not proper.</exception>
    /// <exception cref="NotSupportedException">More than 8 inputs and more than 8 outputs.</exception>
    public PeakGain PeakGain(int digits)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(digits);
        var entries = new TransferFunction[Rows, Columns];
        for (int i = 0; i < Rows; i++)
        {
            for (int j = 0; j < Columns; j++)
            {
                var h = this[i, j];
                if (!h.IsStable || h.Numerator.Degree > h.Denominator.Degree)
                {
                    throw new InvalidOperationException("The peak gain needs stable and proper transfer functions.");
                }

                int n = h.Denominator.Degree;
                entries[i, j] = new TransferFunction(Substitute(h.Numerator, n), Substitute(h.Denominator, n));
            }
        }

        var peak = TransferMatrix.Of(entries).PeakGain(digits);
        var angle = peak.Frequency is { } v ? 2 * RationalMath.Atan(v, digits + 6) : RationalMath.Pi(digits + 6);
        return peak with { Frequency = RationalMath.Round(angle / SampleTime, digits) };

        // (1 - s)^n p((1 + s)/(1 - s))
        static Polynomial<Rational> Substitute(Polynomial<Rational> p, int n)
        {
            var sum = Polynomial.Of(Rational.Zero);
            for (int k = 0; k <= p.Degree; k++)
            {
                sum += (Polynomial.Of(Rational.One, Rational.One).Pow(k) * Polynomial.Of(Rational.One, -Rational.One).Pow(n - k)).Scale(p[k]);
            }

            return sum;
        }
    }
}
