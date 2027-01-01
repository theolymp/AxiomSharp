using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using AxiomSharp.SignalProcessing;

namespace AxiomSharp.Control;

/// <summary>
/// A discrete-time transfer function $H(z) = N(z)/D(z)$ with rational coefficients and sample time $T_s$, in lowest terms with a monic denominator.
/// </summary>
/// <remarks>
/// Stability is decided exactly by the Jury test (all poles strictly inside the unit circle); the step response is computed by the
/// difference equation $y_k = \sum_{j=0}^{n} b_{n-j} u_{k-j} - \sum_{j=1}^{n} a_{n-j} y_{k-j}$ (exact rational samples).
/// </remarks>
public sealed partial class DiscreteTransferFunction : IEquatable<DiscreteTransferFunction>
{
    /// <summary>The largest number of samples a response may have.</summary>
    public const int MaxSamples = 10000;

    private readonly TransferFunction _g;

    /// <summary>The numerator polynomial $N(z)$.</summary>
    public Polynomial<Rational> Numerator => _g.Numerator;

    /// <summary>The monic denominator polynomial $D(z)$.</summary>
    public Polynomial<Rational> Denominator => _g.Denominator;

    /// <summary>The sample time $T_s > 0$.</summary>
    public Rational SampleTime { get; }

    /// <summary>The same with the times given with their unit, such as <c>100.Milliseconds()</c>.</summary>
    public DiscreteTransferFunction(Polynomial<Rational> numerator, Polynomial<Rational> denominator, DurationValue sampleTime)
        : this(numerator, denominator, sampleTime.Seconds)
    {
    }

    /// <summary>Creates $N/D$ (common factors cancel exactly) with sample time <paramref name="sampleTime"/>.</summary>
    /// <exception cref="ArgumentException">The sample time is not positive or the degree exceeds 64.</exception>
    public DiscreteTransferFunction(Polynomial<Rational> numerator, Polynomial<Rational> denominator, Rational sampleTime)
    {
        ArgumentNullException.ThrowIfNull(numerator);
        ArgumentNullException.ThrowIfNull(denominator);
        if (!(sampleTime > Rational.Zero))
        {
            throw new ArgumentException("The sample time must be positive.", nameof(sampleTime));
        }

        if (numerator.Degree > 64 || denominator.Degree > 64)
        {
            throw new ArgumentException("The degree is limited to 64.", nameof(numerator));
        }

        _g = new TransferFunction(numerator, denominator);
        SampleTime = sampleTime;
    }

    /// <summary>The same with the times given with their unit, such as <c>100.Milliseconds()</c>.</summary>
    public static DiscreteTransferFunction Of(ReadOnlySpan<Rational> numerator, ReadOnlySpan<Rational> denominator, DurationValue sampleTime) =>
        Of(numerator, denominator, sampleTime.Seconds);

    /// <summary>Creates a transfer function from coefficients in descending powers of $z$: <c>DiscreteTransferFunction.Of([1, 1], [2, 0], 2)</c> is $(z+1)/(2z)$.</summary>
    public static DiscreteTransferFunction Of(ReadOnlySpan<Rational> numerator, ReadOnlySpan<Rational> denominator, Rational sampleTime)
    {
        var g = TransferFunction.Of(numerator, denominator);
        return new DiscreteTransferFunction(g.Numerator, g.Denominator, sampleTime);
    }

    /// <summary>The order $n = \deg D$.</summary>
    public int Order => _g.Order;

    /// <summary>Whether $\deg N \le \deg D$ (a causal system).</summary>
    public bool IsProper => _g.IsProper;

    /// <summary>The poles in the $z$-plane, exact where possible.</summary>
    public ImmutableArray<PolynomialRoot> Poles => _g.Poles;

    /// <summary>The zeros in the $z$-plane.</summary>
    public ImmutableArray<PolynomialRoot> Zeros => _g.Zeros;

    /// <summary>The DC gain $H(1) = N(1)/D(1)$ (the final value of the step response of a stable system), or <c>null</c> when $z = 1$ is a pole.</summary>
    public Rational? DcGain
    {
        get
        {
            var d = Denominator.Evaluate(Rational.One);
            return d.IsZero ? null : Numerator.Evaluate(Rational.One) / d;
        }
    }

    /// <summary>The value $H(z_0)$ at a rational point that is not a pole.</summary>
    public Rational Evaluate(Rational z0) => _g.Evaluate(z0);

    /// <summary>The same with $\omega$ given with its unit, such as <c>10.RadiansPerSecond()</c>.</summary>
    public System.Numerics.Complex FrequencyResponseAt(AngularFrequency<double> omega) =>
        FrequencyResponseAt(omega.AsBaseUnit());

    /// <summary>The value at a frequency in Hz, $\omega = 2\pi f$.</summary>
    public System.Numerics.Complex FrequencyResponseAt(Frequency<double> frequency) =>
        FrequencyResponseAt(2 * Math.PI * frequency.AsBaseUnit());

    /// <summary>
    /// The discrete frequency response $G(e^{j\omega T_s})$ at angular frequency $\omega$ (rad per time unit, $0 \le \omega$); it is periodic
    /// with period $2\pi/T_s$, and $\omega T_s = \pi$ is the Nyquist frequency.
    /// </summary>
    /// <param name="omega">The angular frequency, finite and non-negative.</param>
    /// <exception cref="ArgumentOutOfRangeException">The frequency is negative or not finite.</exception>
    /// <exception cref="NotSupportedException">A pole lies on the unit circle at this frequency.</exception>
    public System.Numerics.Complex FrequencyResponseAt(double omega)
    {
        if (!double.IsFinite(omega) || omega < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(omega), "The angular frequency must be finite and non-negative.");
        }

        double theta = omega * SampleTime.ToDouble();
        var z = new System.Numerics.Complex(Math.Cos(theta), Math.Sin(theta));
        var den = ComplexHorner(Denominator, z);
        if (den.Magnitude < 1e-12)
        {
            throw new NotSupportedException("A pole lies on the unit circle at this frequency.");
        }

        return ComplexHorner(Numerator, z) / den;
    }

    /// <summary>The same with $\omega$ given with its unit (rad/s); a frequency in Hz does not fit, since $2\pi f$ is not rational.</summary>
    public ComplexOf<Rational> FrequencyResponseAt(AngularValue omega, int digits) =>
        FrequencyResponseAt(omega.RadiansPerSecond, digits);

    /// <summary>
    /// $H(e^{j\omega T_s})$ with the real and the imaginary part accurate to <paramref name="digits"/> decimal places. At $\omega = 0$ the
    /// value is $H(1)$ exactly. Otherwise cosine and sine are evaluated by <see cref="RationalMath"/> and the polynomials in rational complex
    /// arithmetic; the working precision is raised until an error bound meets the request, also right next to a pole on the unit circle.
    /// </summary>
    /// <param name="omega">The angular frequency, non-negative.</param>
    /// <param name="digits">The decimal places, at least 1.</param>
    /// <exception cref="ArgumentOutOfRangeException">The frequency is negative or <paramref name="digits"/> is not positive.</exception>
    /// <exception cref="NotSupportedException">$\omega = 0$ and $z = 1$ is a pole.</exception>
    public ComplexOf<Rational> FrequencyResponseAt(Rational omega, int digits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(omega, Rational.Zero, nameof(omega));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(digits);
        var theta = omega * SampleTime;
        if (theta.IsZero)
        {
            return DcGain is { } dc
                ? new ComplexOf<Rational>(dc, Rational.Zero)
                : throw new NotSupportedException("A pole lies on the unit circle at this frequency.");
        }

        // e^{j theta} is transcendental for a rational theta != 0, so it is never a pole and the loop ends
        for (int work = digits + 20; ; work *= 2)
        {
            var z = new ComplexOf<Rational>(RationalMath.Cos(theta, work), RationalMath.Sin(theta, work));
            var (den, denError) = Horner(Denominator, z, work);
            var norm = den.Re * den.Re + den.Im * den.Im;
            if (norm <= 4 * denError * denError)
            {
                continue;
            }

            var (num, numError) = Horner(Numerator, z, work);
            var h = num * new ComplexOf<Rational>(den.Re / norm, -den.Im / norm);

            // |N/D - n/d| <= (eN + |n/d| eD) / (|d| - eD), and |d| - eD >= |d|/2 by the test above
            var bound = numError + (Rational.Abs(h.Re) + Rational.Abs(h.Im)) * denError;
            if (4 * bound * bound <= norm * Rational.Pow(new Rational(1, 10), 2 * digits + 2))
            {
                return new ComplexOf<Rational>(RationalMath.Round(h.Re, digits + 1), RationalMath.Round(h.Im, digits + 1));
            }
        }
    }

    // p(z) with every step rounded to `work` places, and a bound for its error when |z| is 1 up to 2 10^-work
    private static (ComplexOf<Rational> Value, Rational Error) Horner(Polynomial<Rational> p, ComplexOf<Rational> z, int work)
    {
        ComplexOf<Rational> y = Rational.Zero;
        Rational weight = Rational.Zero;
        for (int k = p.Degree; k >= 0; k--)
        {
            y = y * z + p[k];
            y = new ComplexOf<Rational>(RationalMath.Round(y.Re, work), RationalMath.Round(y.Im, work));
            weight += Rational.Abs(p[k]) * (k + 1);
        }

        return (y, weight * 4 * Rational.Pow(new Rational(1, 10), work));
    }

    private static System.Numerics.Complex ComplexHorner(Polynomial<Rational> p, System.Numerics.Complex x)
    {
        var y = System.Numerics.Complex.Zero;
        for (int k = p.Degree; k >= 0; k--)
        {
            y = y * x + p[k].ToDouble();
        }

        return y;
    }

    /// <summary>The $H_\infty$ norm $\max_\omega|H(e^{j\omega T_s})|$ to <paramref name="digits"/> decimal places, the gain of <see cref="PeakGain(int)"/>.</summary>
    /// <exception cref="InvalidOperationException">The transfer function is not stable or not proper.</exception>
    public Rational HInfinityNorm(int digits) => PeakGain(digits).Gain;

    /// <summary>The largest gain over $0\le\omega\le\pi/T_s$ and its frequency to <paramref name="digits"/> decimal places; see <see cref="DiscreteTransferMatrix.PeakGain(int)"/>.</summary>
    /// <exception cref="InvalidOperationException">The transfer function is not stable or not proper.</exception>
    public PeakGain PeakGain(int digits)
        => new DiscreteTransferMatrix(TransferMatrix.Of(new[,] { { new TransferFunction(Numerator, Denominator) } }), SampleTime).PeakGain(digits);

    /// <summary>The Jury test of the denominator, with the conditions checked.</summary>
    public JuryResult Jury() => SignalProcessing.Jury.Analyze(Denominator);

    /// <summary>Whether all poles lie strictly inside the unit circle (exact, by the Jury criterion).</summary>
    public bool IsStable => Order == 0 || Jury().IsStable;

    /// <summary>$H(z)$ as an expression in <paramref name="z"/>.</summary>
    public Expression ToExpression(VariableExpression z) => _g.ToExpression(z);

    /// <summary>The response to the input samples <paramref name="input"/> (zero initial state) by the difference equation, as many samples as inputs.</summary>
    /// <exception cref="NotSupportedException">The system is not proper.</exception>
    public Rational[] Response(IReadOnlyList<Rational> input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.Count > MaxSamples)
        {
            throw new ArgumentException($"At most {MaxSamples} samples are supported.", nameof(input));
        }

        if (!IsProper)
        {
            throw new NotSupportedException("An improper transfer function is not causal.");
        }

        int n = Order;
        var y = new Rational[input.Count];
        using var section = Steps.Section("Difference equation");
        Steps.Add("y[k] = sum_j b[n-j] u[k-j] - sum_{j>=1} a[n-j] y[k-j]");
        for (int k = 0; k < y.Length; k++)
        {
            Rational v = Rational.Zero;
            for (int j = 0; j <= n && j <= k; j++)
            {
                v += Numerator[n - j] * input[k - j];
            }

            for (int j = 1; j <= n && j <= k; j++)
            {
                v -= Denominator[n - j] * y[k - j];
            }

            y[k] = v;
        }
        return y;
    }

    /// <summary>The unit step response $y_0, \dots, y_{N-1}$ by recursion.</summary>
    public Rational[] StepResponse(int samples)
    {
        if (samples < 0 || samples > MaxSamples)
        {
            throw new ArgumentOutOfRangeException(nameof(samples), $"Between 0 and {MaxSamples} samples.");
        }

        return Response([.. Enumerable.Repeat(Rational.One, samples)]);
    }

    /// <summary>The unit impulse response (the sequence $h_k$) by recursion.</summary>
    public Rational[] ImpulseResponse(int samples)
    {
        if (samples < 0 || samples > MaxSamples)
        {
            throw new ArgumentOutOfRangeException(nameof(samples), $"Between 0 and {MaxSamples} samples.");
        }

        var u = new Rational[samples];
        if (samples > 0)
        {
            u[0] = Rational.One;
        }

        return Response(u);
    }

    /// <summary>
    /// The transfer function with a pure delay of <paramref name="samples"/> sampling periods, $z^{-d}H(z) = N(z)/(z^d D(z))$: the output
    /// is the output of $H$ shifted by $d$ samples, $y_k = y^{H}_{k-d}$, with zeros before the first sample.
    /// </summary>
    /// <param name="samples">The delay $d \ge 0$ in samples.</param>
    /// <exception cref="ArgumentOutOfRangeException">The delay is negative.</exception>
    /// <exception cref="ArgumentException">The resulting degree exceeds 64.</exception>
    public DiscreteTransferFunction Delay(int samples)
    {
        if (samples < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(samples), "The delay must not be negative.");
        }

        if (samples == 0)
        {
            return this;
        }

        var shift = new Rational[samples + 1];
        shift[samples] = Rational.One;
        return new(Numerator, Denominator * Polynomial.Of(shift), SampleTime);
    }

    /// <summary>The series connection (both sample times must agree).</summary>
    public static DiscreteTransferFunction operator *(DiscreteTransferFunction g, DiscreteTransferFunction h)
    {
        Same(g, h);
        return new(g.Numerator * h.Numerator, g.Denominator * h.Denominator, g.SampleTime);
    }

    /// <summary>The parallel connection (both sample times must agree).</summary>
    public static DiscreteTransferFunction operator +(DiscreteTransferFunction g, DiscreteTransferFunction h)
    {
        Same(g, h);
        return new(g.Numerator * h.Denominator + h.Numerator * g.Denominator, g.Denominator * h.Denominator, g.SampleTime);
    }

    /// <summary>The closed loop $H/(1 + H K)$ (negative feedback; unity feedback by default).</summary>
    public DiscreteTransferFunction Feedback(DiscreteTransferFunction? h = null)
    {
        var f = h ?? new DiscreteTransferFunction(Polynomial.Of(1), Polynomial.Of(1), SampleTime);
        Same(this, f);
        var c = _g.Feedback(f._g);
        return new(c.Numerator, c.Denominator, SampleTime);
    }

    private static void Same(DiscreteTransferFunction g, DiscreteTransferFunction h)
    {
        ArgumentNullException.ThrowIfNull(g); ArgumentNullException.ThrowIfNull(h);
        if (g.SampleTime != h.SampleTime)
        {
            throw new ArgumentException("The sample times differ.");
        }
    }

    /// <inheritdoc />
    public bool Equals(DiscreteTransferFunction? other) => other is not null && SampleTime == other.SampleTime && _g == other._g;

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as DiscreteTransferFunction);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(_g, SampleTime);

    /// <summary>Equality of the reduced representations and the sample times.</summary>
    public static bool operator ==(DiscreteTransferFunction? a, DiscreteTransferFunction? b) => a is null ? b is null : a.Equals(b);

    /// <summary>Negation of <c>==</c>.</summary>
    public static bool operator !=(DiscreteTransferFunction? a, DiscreteTransferFunction? b) => !(a == b);

    /// <inheritdoc />
    public override string ToString()
        => Denominator.IsConstant ? Numerator.ToString("z") : $"({Numerator.ToString("z")}) / ({Denominator.ToString("z")})";

    /// <summary>LaTeX of $H(z) = N(z)/D(z)$ (the right-hand side only).</summary>
    public string ToLatex()
        => Denominator.IsConstant ? Numerator.ToLatex("z") : $"\\frac{{{Numerator.ToLatex("z")}}}{{{Denominator.ToLatex("z")}}}";
}
