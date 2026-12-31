using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

// samples of a function at t = from + n / rate for t < to, for the spectral estimates
internal static class Sampling
{
    public static double[] Sample(Func<double, double> f, Rational from, Rational to, Rational rate)
    {
        ArgumentNullException.ThrowIfNull(f);
        if (rate <= Rational.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(rate), rate, "The sample rate must be positive.");
        }

        if (to <= from)
        {
            throw new ArgumentOutOfRangeException(nameof(to), to, "The interval must not be empty.");
        }

        var count = Rational.Ceiling((to - from) * rate).Numerator;
        if (count > SpectralEstimation.MaxLength)
        {
            throw new ArgumentException("The number of samples is limited to 2^20.", nameof(rate));
        }

        var x = new double[(int)count];
        for (int n = 0; n < x.Length; n++)
        {
            double t = (from + n / rate).ToDouble();
            x[n] = f(t);
            if (!double.IsFinite(x[n]))
            {
                throw new ArgumentException($"The function has no finite value at {t}.", nameof(f));
            }
        }

        return x;
    }

    public static Func<double, double> Function(Expression f, VariableExpression t)
    {
        ArgumentNullException.ThrowIfNull(f);
        ArgumentNullException.ThrowIfNull(t);
        var compiled = f.Compile<double>(t);
        return x => compiled.Invoke(x);
    }
}
