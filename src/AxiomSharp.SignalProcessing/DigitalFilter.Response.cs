using System.Collections.Immutable;
using System.Runtime.InteropServices;
using System.Numerics;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

public sealed partial class DigitalFilter
{
    private const int MaxResponseSamples = 1 << 16;

    /// <summary>
    /// Filters a sequence exactly (direct form II transposed, zero initial state); the output has the length of the input.
    /// </summary>
    public Sequence Apply(Sequence x)
    {
        ArgumentNullException.ThrowIfNull(x);
        Steps.Add($"Filter {x.Length} samples by {DifferenceEquation()} (direct form II transposed, exact)");
        int m = Order;
        var s = new Rational[m];
        var y = new Rational[x.Length];
        for (int n = 0; n < y.Length; n++)
        {
            var xn = x[n];
            var yn = Numerator[0] * xn + (m > 0 ? s[0] : Rational.Zero);
            for (int i = 0; i < m; i++)
            {
                var next = i + 1 < m ? s[i + 1] : Rational.Zero;
                s[i] = next + Numerator[i + 1] * xn - Denominator[i + 1] * yn;
            }
            y[n] = yn;
        }
        return Sequence.From(y);
    }

    /// <summary>Filters samples in floating point (direct form II transposed, zero initial state).</summary>
    public double[] Apply(ReadOnlySpan<double> x)
    {
        Sequence.CheckLength(x.Length, nameof(x));
        int m = Order;
        var b = new double[m + 1];
        var a = new double[m + 1];
        for (int i = 0; i <= m; i++) { b[i] = Numerator[i].ToDouble(); a[i] = Denominator[i].ToDouble(); }
        var s = new double[m];
        var y = new double[x.Length];
        for (int n = 0; n < y.Length; n++)
        {
            double yn = b[0] * x[n] + (m > 0 ? s[0] : 0);
            for (int i = 0; i < m; i++)
            {
                s[i] = (i + 1 < m ? s[i + 1] : 0) + b[i + 1] * x[n] - a[i + 1] * yn;
            }

            y[n] = yn;
        }
        return y;
    }

    /// <summary>The first <paramref name="count"/> samples of the impulse response $h[n]$ (the output for $\delta[n]$), exact.</summary>
    public Sequence ImpulseResponse(int count)
    {
        if (count < 0 || count > MaxResponseSamples)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, $"The count must be between 0 and {MaxResponseSamples}.");
        }

        return Apply(Sequence.Impulse(count));
    }

    /// <summary>The first <paramref name="count"/> samples of the step response (the output for $u[n]$), exact.</summary>
    public Sequence StepResponse(int count)
    {
        if (count < 0 || count > MaxResponseSamples)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, $"The count must be between 0 and {MaxResponseSamples}.");
        }

        return Apply(Sequence.Step(count));
    }

    /// <summary>
    /// The closed form of the impulse response $h[n] = \mathcal{Z}^{-1}\{H(z)\}$ for $n \ge 0$, by partial fractions
    /// (see <see cref="Transforms.ZTransform.InverseTransform(Expression, VariableExpression, VariableExpression)"/>).
    /// For $y[n] = x[n] + \frac12 y[n-1]$ this is $(1/2)^n$.
    /// </summary>
    public Expression ImpulseResponse(VariableExpression n)
    {
        ArgumentNullException.ThrowIfNull(n);
        var z = Expression.Variable("z");
        using (Steps.Section("Impulse response by the inverse z-transform"))
        {
            return Transforms.ZTransform.InverseTransform(PositiveForm(z), z, n);
        }
    }

    /// <summary>The closed form of the step response, the inverse transform of $H(z)\,z/(z-1)$.</summary>
    public Expression StepResponse(VariableExpression n)
    {
        ArgumentNullException.ThrowIfNull(n);
        var z = Expression.Variable("z");
        using (Steps.Section("Step response by the inverse z-transform"))
        {
            return Transforms.ZTransform.InverseTransform(PositiveForm(z) * z / (z - 1), z, n);
        }
    }

    /// <summary>
    /// The squared magnitude $|H(e^{j\omega})|^2$ as an exact rational function of $c = \cos\omega$: with $|A(e^{-j\omega})|^2 = r_0 + 2\sum_k r_k \cos k\omega$
    /// ($r_k$ the autocorrelation of the coefficients) and $\cos k\omega = T_k(c)$ (Chebyshev polynomial).
    /// </summary>
    public CosineRational MagnitudeSquared()
    {
        Steps.AddFormula("Squared magnitude", @"|H(e^{j\omega})|^2 = \frac{|B(e^{-j\omega})|^2}{|A(e^{-j\omega})|^2},\quad |P(e^{-j\omega})|^2 = r_0 + 2\sum_{k\ge1} r_k\,T_k(\cos\omega)");
        return CosineRational.Reduced(CosForm(Numerator), CosForm(Denominator));
    }

    private static Polynomial<Rational> CosForm(Polynomial<Rational> p)
    {
        if (p.IsZero)
        {
            return p;
        }

        int m = p.Degree;
        Polynomial<Rational> sum = Polynomial.Of(0);
        Polynomial<Rational> prev = Polynomial.Of(1), cur = Polynomial.X;   // T_0, T_1
        for (int k = 0; k <= m; k++)
        {
            var r = Rational.Zero;
            for (int i = 0; i + k <= m; i++)
            {
                r += p[i] * p[i + k];
            }

            var t = k == 0 ? prev : k == 1 ? cur : null;
            if (t is null)
            {
                var next = Polynomial.X.Scale(2) * cur - prev;
                prev = cur;
                cur = next;
                t = cur;
            }
            sum += t.Scale(k == 0 ? r : 2 * r);
        }
        return sum;
    }

    /// <summary>The complex frequency response $H(e^{j\omega})$ at one angular frequency (radians per sample), in floating point.</summary>
    public Complex ResponseAt(double omega)
    {
        if (!double.IsFinite(omega))
        {
            throw new ArgumentOutOfRangeException(nameof(omega));
        }

        var w = Complex.FromPolarCoordinates(1, -omega);
        Complex Horner(Polynomial<Rational> p)
        {
            Complex acc = Complex.Zero;
            for (int k = p.Degree; k >= 0; k--)
            {
                acc = acc * w + p[k].ToDouble();
            }

            return acc;
        }
        return Horner(Numerator) / Horner(Denominator);
    }

    /// <summary>
    /// $H(e^{j\omega})$ at a rational angular frequency (radians per sample) with real and imaginary parts to <paramref name="digits"/> decimals.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Digits outside 1 to 500.</exception>
    /// <exception cref="DivideByZeroException">A pole lies at this frequency.</exception>
    public ComplexOf<Rational> ResponseAt(Rational omega, int digits)
    {
        Precise.CheckDigits(digits);
        int work = ResponseDigits(digits);
        return Ratio(new Cx(RationalMath.Cos(omega, work), -RationalMath.Sin(omega, work)), digits, work);
    }

    /// <summary>
    /// Samples the frequency response at <paramref name="points"/> (2 to 4096) equally spaced frequencies $\omega \in [0, \pi]$:
    /// frequencies, magnitudes and phases to <paramref name="digits"/> decimals.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Points or digits out of range.</exception>
    /// <exception cref="DivideByZeroException">A pole lies at one of the frequencies.</exception>
    public ExactFrequencyResponseData FrequencyResponse(int points, int digits)
    {
        if (points < 2 || points > 4096)
        {
            throw new ArgumentOutOfRangeException(nameof(points), points, "The number of points must be between 2 and 4096.");
        }

        Precise.CheckDigits(digits);
        int work = ResponseDigits(digits);
        var pi = RationalMath.Pi(digits + 5);
        var omega = new Rational[points];
        var magnitude = new Rational[points];
        var phase = new Rational[points];
        for (int i = 0; i < points; i++)
        {
            var turns = new Rational(i, 2 * (points - 1));
            var h = Ratio(new Cx(Precise.CosTurn(turns, work), -Precise.SinTurn(turns, work)), digits + 5, work);
            omega[i] = RationalMath.Round(pi * new Rational(i, points - 1), digits);
            magnitude[i] = RationalMath.Sqrt(h.Re * h.Re + h.Im * h.Im, digits);
            phase[i] = h.Re.IsZero && h.Im.IsZero ? Rational.Zero : RationalMath.Atan2(h.Im, h.Re, digits);
        }

        return new ExactFrequencyResponseData(Sequence.Of(omega), Sequence.Of(magnitude), Sequence.Of(phase));
    }

    private int ResponseDigits(int digits)
    {
        int magnitude = 0;
        for (int i = 0; i <= Order; i++)
        {
            magnitude = Math.Max(magnitude, Math.Max(Precise.Magnitude(Numerator[i]), Precise.Magnitude(Denominator[i])));
        }

        return digits + 2 * magnitude + 20;
    }

    private ComplexOf<Rational> Ratio(Cx w, int digits, int work)
    {
        Cx Horner(Polynomial<Rational> p)
        {
            var acc = Cx.Of(0);
            for (int k = p.Degree; k >= 0; k--)
            {
                acc = (acc * w + Cx.Of(p[k])).Round(work);
            }

            return acc;
        }

        var den = Horner(Denominator);
        if (den.Re.IsZero && den.Im.IsZero)
        {
            throw new DivideByZeroException("The filter has a pole at this frequency.");
        }

        var h = Horner(Numerator) / den;
        return new ComplexOf<Rational>(RationalMath.Round(h.Re, digits), RationalMath.Round(h.Im, digits));
    }

    /// <summary>
    /// Samples the frequency response at <paramref name="points"/> equally spaced frequencies $\omega \in [0, \pi]$ (both ends included), floating point.
    /// </summary>
    public FrequencyResponseData FrequencyResponse(int points)
    {
        if (points < 2 || points > MaxResponseSamples)
        {
            throw new ArgumentOutOfRangeException(nameof(points), points, $"The number of points must be between 2 and {MaxResponseSamples}.");
        }

        var omega = new double[points];
        var mag = new double[points];
        var phase = new double[points];
        for (int i = 0; i < points; i++)
        {
            omega[i] = Math.PI * i / (points - 1);
            var h = ResponseAt(omega[i]);
            mag[i] = h.Magnitude;
            phase[i] = h.Phase;
        }
        return new FrequencyResponseData(ImmutableCollectionsMarshal.AsImmutableArray(omega), ImmutableCollectionsMarshal.AsImmutableArray(mag), ImmutableCollectionsMarshal.AsImmutableArray(phase));
    }
}

/// <summary>A frequency response sampled at $\omega_i \in [0, \pi]$: magnitude and phase in radians.</summary>
public sealed partial record FrequencyResponseData(ImmutableArray<double> Omega, ImmutableArray<double> Magnitude, ImmutableArray<double> Phase);

/// <summary>A frequency response sampled at $\omega_i \in [0, \pi]$ with rational values: magnitude and phase in radians.</summary>
public sealed record ExactFrequencyResponseData(Sequence Omega, Sequence Magnitude, Sequence Phase);

/// <summary>A rational function of $c = \cos\omega$ with rational coefficients, in lowest terms with a monic denominator.</summary>
public sealed record CosineRational(Polynomial<Rational> Numerator, Polynomial<Rational> Denominator)
{
    internal static CosineRational Reduced(Polynomial<Rational> num, Polynomial<Rational> den)
    {
        if (num.IsZero)
        {
            return new CosineRational(num, Polynomial.Of(1));
        }

        Polynomial<Rational> g;
        using (Steps.Suppress())
        {
            g = PolyMath.Gcd(num, den);
        }

        if (!g.IsConstant) { num /= g; den /= g; }
        var lc = den.LeadingCoefficient;
        return new CosineRational(num.Scale(Rational.One / lc), den.Scale(Rational.One / lc));
    }

    /// <summary>The value at a rational $c$.</summary>
    public Rational Evaluate(Rational c)
    {
        var d = Denominator.Evaluate(c);
        return d.IsZero ? throw new DivideByZeroException($"The denominator vanishes at {c}.") : Numerator.Evaluate(c) / d;
    }

    /// <summary>The function as an expression in <paramref name="c"/>.</summary>
    public Expression ToExpression(VariableExpression c)
    {
        ArgumentNullException.ThrowIfNull(c);
        return Denominator.IsConstant ? Numerator.ToExpression(c) * (Rational.One / Denominator[0]) : Numerator.ToExpression(c) / Denominator.ToExpression(c);
    }

    /// <summary>The function as an expression in the variable named <c>c</c>.</summary>
    public Expression ToExpression() => ToExpression(Expression.Variable("c"));
}
