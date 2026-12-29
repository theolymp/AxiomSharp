using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// A two-way crossover: a low-pass and a high-pass with the common denominator $D(p)$, $p = s/(2\pi f_0)$,
/// $H_{low} = 1/D$ and $H_{high} = p^n/D$. Linkwitz-Riley crossovers have $D = B_{n/2}^2$, Butterworth crossovers of odd order
/// $D = B_n$ with the Butterworth polynomial $B_m(p) = \prod_k (p^2 + 2\sin\tfrac{(2k-1)\pi}{2m}p + 1)$, times $p + 1$ for odd $m$.
/// </summary>
/// <remarks>
/// The sum of the two ways has magnitude 1 at every frequency (it is all-pass) for the polarity <see cref="HighPassInverted"/>:
/// Linkwitz-Riley of order 2 needs an inverted high-pass, orders 4 and 8 do not; a Butterworth crossover of odd order is all-pass
/// with either polarity. The bilinear transform maps the unit circle to the imaginary axis, so the digital pair has the same property.
/// </remarks>
public sealed class CrossoverNetwork
{
    private readonly int _butterworth;   // order m of the Butterworth polynomial
    private readonly int _power;         // 2 for Linkwitz-Riley, 1 for Butterworth

    private CrossoverNetwork(int butterworth, int power, Expression frequency)
    {
        var requirements = new List<string>();
        Frequency = AnalogPrototype.Positive(frequency, nameof(frequency), requirements);
        Requirements = requirements;
        _butterworth = butterworth;
        _power = power;
    }

    /// <summary>A Linkwitz-Riley crossover of order 2, 4 or 8: each way is $-6.02$ dB at $f_0$.</summary>
    /// <example><code>var (low, high) = CrossoverNetwork.LinkwitzRiley(4, 2000).Digital(48000, 30);</code></example>
    public static CrossoverNetwork LinkwitzRiley(int order, Expression frequency) => order is 2 or 4 or 8
        ? new CrossoverNetwork(order / 2, 2, frequency)
        : throw new ArgumentOutOfRangeException(nameof(order), order, "Linkwitz-Riley crossovers are offered for the orders 2, 4 and 8.");

    /// <summary>A Butterworth crossover of order 1, 3, 5 or 7: each way is $-3.01$ dB at $f_0$.</summary>
    public static CrossoverNetwork Butterworth(int order, Expression frequency) => order is 1 or 3 or 5 or 7
        ? new CrossoverNetwork(order, 1, frequency)
        : throw new ArgumentOutOfRangeException(nameof(order), order, "Butterworth crossovers are offered for the odd orders 1 to 7.");

    /// <summary>The order of each way.</summary>
    public int Order => _butterworth * _power;

    /// <summary>Whether this is a Linkwitz-Riley crossover.</summary>
    public bool IsLinkwitzRiley => _power == 2;

    /// <summary>The crossover frequency $f_0$.</summary>
    public Expression Frequency { get; }

    /// <summary>The conditions on the letters in the frequency.</summary>
    public IReadOnlyList<string> Requirements { get; }

    /// <summary>Whether the high-pass way must be inverted so that the sum is all-pass (true for Linkwitz-Riley of order 2 only).</summary>
    public bool HighPassInverted => _power == 2 && _butterworth % 2 != 0;

    /// <summary>The analog low-pass $1/D(s/(2\pi f_0))$.</summary>
    public Expression LowPass(VariableExpression s) => Product(Sections(false, false), s);

    /// <summary>The analog high-pass $p^n/D(p)$, without any inversion.</summary>
    public Expression HighPass(VariableExpression s) => Product(Sections(true, false), s);

    /// <summary>The analog sum of both ways with the polarity of <see cref="HighPassInverted"/>.</summary>
    public Expression Sum(VariableExpression s) => HighPassInverted ? LowPass(s) - HighPass(s) : LowPass(s) + HighPass(s);

    /// <summary>
    /// Proves in exact arithmetic whether $H_{low} \pm H_{high}$ (minus with <paramref name="invertHighPass"/>) is all-pass:
    /// $N(p)N(-p) = D(p)D(-p)$ holds as polynomials, so $|N(j\omega)| = |D(j\omega)|$ at every $\omega$. The coefficients are
    /// sines of rational multiples of $\pi$, computed as cyclotomic numbers.
    /// </summary>
    public bool IsSumAllPass(bool invertHighPass)
    {
        CyclotomicNumber[] d = [CyclotomicNumber.One];
        for (int power = 0; power < _power; power++)
        {
            foreach (var factor in ExactFactors())
            {
                d = Multiply(d, factor);
            }
        }

        var n = new CyclotomicNumber[d.Length];
        Array.Fill(n, CyclotomicNumber.Zero);
        n[0] = CyclotomicNumber.One;
        n[Order] = invertHighPass ? -CyclotomicNumber.One : CyclotomicNumber.One;
        var left = Multiply(n, Mirror(n));
        var right = Multiply(d, Mirror(d));
        return left.Zip(right).All(pair => (pair.First - pair.Second).IsZero);
    }

    /// <summary>Whether the sum with the polarity of <see cref="HighPassInverted"/> is all-pass (proven).</summary>
    public bool IsSumAllPass() => IsSumAllPass(HighPassInverted);

    /// <summary>
    /// The exact digital sections of both ways at a sample rate (bilinear transform, pre-warped at $f_0$). The high-pass includes
    /// the inversion of <see cref="HighPassInverted"/>, so that the two outputs are simply added.
    /// </summary>
    public (FilterSections Low, FilterSections High) Digital(Rational sampleRate)
    {
        var k = AnalogPrototype.Prewarp(Frequency, sampleRate);
        FilterSections Way(bool high) =>
            new(AnalogPrototype.One, [.. Sections(high, HighPassInverted && high).Select(section => section.Bilinear(k))])
            {
                Requirements = AnalogPrototype.Below(Frequency, sampleRate, Requirements),
            };
        return (Way(false), Way(true));
    }

    /// <summary>
    /// Both ways as filters with coefficients rounded to at least <paramref name="digits"/> decimals (more for small values); the high-pass includes the inversion
    /// of <see cref="HighPassInverted"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Digits outside 1 to 500, or the frequency not below half the sample rate.</exception>
    public (DigitalFilter Low, DigitalFilter High) Digital(Rational sampleRate, int digits)
    {
        Precise.CheckDigits(digits);
        var k = AnalogPrototype.Prewarp(Frequency, sampleRate);
        DigitalFilter Way(bool high) => AnalogPrototype.ToFilter(
            [.. Sections(high, HighPassInverted && high).Select(section => (section, k))], 1, digits);
        return (Way(false), Way(true));
    }

    private Expression Product(List<AnalogPrototype> sections, VariableExpression s)
    {
        ArgumentNullException.ThrowIfNull(s);
        var h = sections[0].Transfer(s, Frequency);
        for (int i = 1; i < sections.Count; i++)
        {
            h *= sections[i].Transfer(s, Frequency);
        }

        return h;
    }

    private List<AnalogPrototype> Sections(bool high, bool inverted)
    {
        var (zero, one) = (AnalogPrototype.Zero, AnalogPrototype.One);
        var sections = new List<AnalogPrototype>();
        for (int power = 0; power < _power; power++)
        {
            for (int k = 1; k <= _butterworth / 2; k++)
            {
                sections.Add(new(high ? [zero, zero, one] : [one, zero, zero], [one, Middle(k), one]));
            }

            if (_butterworth % 2 != 0)
            {
                sections.Add(new(high ? [zero, one] : [one, zero], [one, one]));
            }
        }

        if (inverted)
        {
            sections[0] = sections[0] with { Numerator = [.. sections[0].Numerator.Select(c => c == zero ? c : -c)] };
        }

        return sections;
    }

    // 2 sin((2k - 1) pi / (2m)) in radicals where they exist
    private Expression Middle(int k)
    {
        static Expression C(Rational r) => Expression.Constant(r);
        var half = C(new Rational(1, 2));
        return (_butterworth, k) switch
        {
            (2, 1) => Expression.Sqrt(C(2)),
            (3, 1) => C(1),
            (4, 1) => Expression.Sqrt(C(2) - Expression.Sqrt(C(2))),
            (4, 2) => Expression.Sqrt(C(2) + Expression.Sqrt(C(2))),
            (5, 1) => half * (Expression.Sqrt(C(5)) - 1),
            (5, 2) => half * (Expression.Sqrt(C(5)) + 1),
            _ => C(2) * Expression.Sin(Expression.Pi * C(new Rational(2 * k - 1, 2 * _butterworth))),
        };
    }

    private IEnumerable<CyclotomicNumber[]> ExactFactors()
    {
        for (int k = 1; k <= _butterworth / 2; k++)
        {
            yield return [CyclotomicNumber.One, new Rational(2) * CyclotomicNumber.SinPi(new Rational(2 * k - 1, 2 * _butterworth)), CyclotomicNumber.One];
        }

        if (_butterworth % 2 != 0)
        {
            yield return [CyclotomicNumber.One, CyclotomicNumber.One];
        }
    }

    // p -> -p
    private static CyclotomicNumber[] Mirror(CyclotomicNumber[] c) => [.. c.Select((v, i) => i % 2 == 0 ? v : -v)];

    private static CyclotomicNumber[] Multiply(CyclotomicNumber[] a, CyclotomicNumber[] b)
    {
        var r = new CyclotomicNumber[a.Length + b.Length - 1];
        Array.Fill(r, CyclotomicNumber.Zero);
        for (int i = 0; i < a.Length; i++)
        {
            for (int j = 0; j < b.Length; j++)
            {
                r[i + j] += a[i] * b[j];
            }
        }

        return r;
    }

    /// <inheritdoc/>
    public override string ToString() => $"{(IsLinkwitzRiley ? "Linkwitz-Riley" : "Butterworth")} {Order} f={Frequency}";
}
