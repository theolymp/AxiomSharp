using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// Elliptic (Cauer) low-pass, high-pass, band-pass and band-stop filters: equiripple in the passband and in the stopband, with the sharpest transition
/// of all IIR designs of the same order, by the bilinear transform $s = (1 - z^{-1})/(1 + z^{-1})$.
/// </summary>
/// <remarks>
/// The analog prototype has the squared magnitude $1/(1 + \varepsilon^2 R_N^2(\Omega))$ with $\varepsilon = \sqrt{10^{R_p/10} - 1}$ and
/// the elliptic rational function $R_N$ in $\Omega$, equiripple with $|R_N| \le 1$ on $[0, 1]$. Its selectivity is $k = \Omega_p/\Omega_s$
/// and its discrimination is $k_1 = \varepsilon/\sqrt{10^{A_s/10} - 1}$ (with $A_s$ the stopband attenuation in dB). The order is
/// $N = \lceil K'(k_1)K(k)/(K(k_1)K'(k)) \rceil$ and the selectivity is then adjusted to $K'(k)/K(k) = K'(k_1)/(N K(k_1))$,
/// which keeps the passband edge exact and moves the stopband edge inward. The poles are $j\,\mathrm{cd}((u_i - j v_0)K, k)$ with
/// $u_i = (2i - 1)/N$, $v_0 = F/(N K(k_1))$ and $F = \operatorname{sc}^{-1}(1/\varepsilon, k_1')$; the finite zeros are
/// $\pm j/(k\,\mathrm{cd}(u_i K, k))$ for $i \le \lfloor N/2 \rfloor$, and the zeros at infinity become $z = -1$ (low-pass) or $z = 1$ (high-pass).
/// Everything is computed in rational arithmetic: $K'/K$ by the arithmetic-geometric mean, the selectivity from the nome
/// $q = e^{-\pi K'/K}$ as $k = \theta_2^2/\theta_3^2$, $\mathrm{cd}$ as a quotient of theta series and $F$ by Bulirsch's algorithm.
/// The overloads taking <see cref="Rational"/> give <c>digits</c> decimals, the ones taking <c>double</c> are rounded to <c>double</c>
/// precision at the end; the factors of the zeros known exactly ($z = \mp 1$ of an odd order) are multiplied in afterwards.
/// The finite zeros are irrational in general, so $\cos\omega$ of each zero pair is taken to <c>digits</c> digits. The numerator is $b_0$
/// times the exact product of the factors $1 - 2\cos\omega\, z^{-1} + z^{-2}$ and $1 \pm z^{-1}$: it is (anti)palindromic, the zeros lie exactly
/// on the unit circle and those at $z = \mp 1$ are exact.
/// </remarks>
public static class EllipticFilter
{
    /// <summary>The highest order supported.</summary>
    public const int MaxOrder = Butterworth.MaxOrder;

    /// <summary>
    /// The order needed for a passband ripple of <paramref name="rippleDb"/> dB, a stopband attenuation of <paramref name="stopbandDb"/> dB and
    /// the edges $f_p$ and $f_s$ in cycles per sample. A passband edge below the stopband edge gives the low-pass, the reverse gives the high-pass.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The ripple, attenuation or edges are out of range, or the order exceeds <see cref="MaxOrder"/>.</exception>
    public static int Order(double rippleDb, double stopbandDb, double passEdge, double stopEdge)
        => Order(Db(rippleDb), Db(stopbandDb), Edge(passEdge), Edge(stopEdge), BandDesign.RoundedDigits);

    /// <summary>
    /// The low-pass filter with passband ripple <paramref name="rippleDb"/> (dB) up to the passband edge <paramref name="passEdge"/>
    /// and stopband attenuation <paramref name="stopbandDb"/> (dB) from the stopband edge <paramref name="stopEdge"/>.
    /// Both edges are in cycles per sample with $0 &lt; f_p &lt; f_s &lt; 0.5$. The order is the smallest one meeting both specifications.
    /// The passband edge is met exactly; the stopband starts at or below the requested edge.
    /// </summary>
    /// <remarks>The gain is $1$ at DC for odd orders and $10^{-R_p/20}$ for even orders.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The ripple, attenuation, edges or resulting order are out of range.</exception>
    public static DigitalFilter LowPassAt(double rippleDb, double stopbandDb, double passEdge, double stopEdge)
    {
        if (!(passEdge < stopEdge))
        {
            throw new ArgumentOutOfRangeException(nameof(stopEdge), stopEdge, "The low-pass needs passEdge < stopEdge.");
        }

        return Realize(Db(rippleDb), Db(stopbandDb), Edge(passEdge), Edge(stopEdge), highPass: false, BandDesign.RoundedDigits).ToRounded();
    }

    /// <summary>
    /// The high-pass filter with passband ripple <paramref name="rippleDb"/> (dB) down to the passband edge <paramref name="passEdge"/>
    /// and stopband attenuation <paramref name="stopbandDb"/> (dB) below the stopband edge <paramref name="stopEdge"/>.
    /// Both edges are in cycles per sample with $0 &lt; f_s &lt; f_p &lt; 0.5$.
    /// </summary>
    /// <remarks>The gain is $1$ at Nyquist for odd orders and $10^{-R_p/20}$ for even orders.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The ripple, attenuation, edges or resulting order are out of range.</exception>
    public static DigitalFilter HighPassAt(double rippleDb, double stopbandDb, double passEdge, double stopEdge)
    {
        if (!(stopEdge < passEdge))
        {
            throw new ArgumentOutOfRangeException(nameof(stopEdge), stopEdge, "The high-pass needs stopEdge < passEdge.");
        }

        return Realize(Db(rippleDb), Db(stopbandDb), Edge(passEdge), Edge(stopEdge), highPass: true, BandDesign.RoundedDigits).ToRounded();
    }

    /// <summary>
    /// The band-pass with passband ripple <paramref name="rippleDb"/> (dB) between <paramref name="passLower"/> and <paramref name="passUpper"/>
    /// and stopband attenuation <paramref name="stopbandDb"/> (dB) below <paramref name="stopLower"/> and above <paramref name="stopUpper"/>.
    /// The edges are in cycles per sample with $0 &lt; f_{s1} &lt; f_{p1} &lt; f_{p2} &lt; f_{s2} &lt; 0.5$. The filter has order $2N$ with
    /// $N$ from <see cref="BandPassOrder(double, double, double, double, double, double)"/>.
    /// </summary>
    /// <remarks>
    /// Both passband edges are met exactly. The transformation is geometrically symmetric in $\Omega = \tan(\pi f)$, so the stricter of
    /// the two stopband edges sets the order and the other one has some margin.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The ripple, attenuation, edges or resulting order are out of range.</exception>
    public static DigitalFilter BandPassAt(double rippleDb, double stopbandDb, double passLower, double passUpper, double stopLower, double stopUpper)
        => Band(Db(rippleDb), Db(stopbandDb), Edge(passLower), Edge(passUpper), Edge(stopLower), Edge(stopUpper), stop: false, BandDesign.RoundedDigits).ToRounded();

    /// <summary>
    /// The band-stop with passband ripple <paramref name="rippleDb"/> (dB) below <paramref name="passLower"/> and above <paramref name="passUpper"/>
    /// and stopband attenuation <paramref name="stopbandDb"/> (dB) between <paramref name="stopLower"/> and <paramref name="stopUpper"/>.
    /// The edges are in cycles per sample with $0 &lt; f_{p1} &lt; f_{s1} &lt; f_{s2} &lt; f_{p2} &lt; 0.5$. The filter has order $2N$ with
    /// $N$ from <see cref="BandStopOrder(double, double, double, double, double, double)"/>.
    /// </summary>
    /// <remarks>Both passband edges are met exactly; the stricter of the two stopband edges sets the order.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The ripple, attenuation, edges or resulting order are out of range.</exception>
    public static DigitalFilter BandStopAt(double rippleDb, double stopbandDb, double passLower, double passUpper, double stopLower, double stopUpper)
        => Band(Db(rippleDb), Db(stopbandDb), Edge(passLower), Edge(passUpper), Edge(stopLower), Edge(stopUpper), stop: true, BandDesign.RoundedDigits).ToRounded();

    /// <summary>The prototype order $N$ of <see cref="BandPassAt(double, double, double, double, double, double)"/> (the filter has order $2N$).</summary>
    /// <exception cref="ArgumentOutOfRangeException">The ripple, attenuation, edges or resulting order are out of range.</exception>
    public static int BandPassOrder(double rippleDb, double stopbandDb, double passLower, double passUpper, double stopLower, double stopUpper)
        => BandPassOrder(Db(rippleDb), Db(stopbandDb), Edge(passLower), Edge(passUpper), Edge(stopLower), Edge(stopUpper), BandDesign.RoundedDigits);

    /// <summary>The prototype order $N$ of <see cref="BandStopAt(double, double, double, double, double, double)"/> (the filter has order $2N$).</summary>
    /// <exception cref="ArgumentOutOfRangeException">The ripple, attenuation, edges or resulting order are out of range.</exception>
    public static int BandStopOrder(double rippleDb, double stopbandDb, double passLower, double passUpper, double stopLower, double stopUpper)
        => BandStopOrder(Db(rippleDb), Db(stopbandDb), Edge(passLower), Edge(passUpper), Edge(stopLower), Edge(stopUpper), BandDesign.RoundedDigits);

    /// <summary>The highest order of <see cref="LowPassOfOrder(int, Rational, Rational, Rational, int)"/> and its companions.</summary>
    public const int MaxChosenOrder = 12;

    /// <summary>
    /// The low-pass of the given order (1 to <see cref="MaxChosenOrder"/>) with passband ripple <paramref name="rippleDb"/> (dB) up to the
    /// passband edge <paramref name="edge"/> ($0 &lt; f_p &lt; 0.5$ cycles per sample) and stopband attenuation <paramref name="stopbandDb"/> (dB),
    /// coefficients to <paramref name="digits"/> decimals, and more where poles so close to the unit circle need them to stay inside. The stopband edge is not chosen: it follows from the degree equation
    /// $K'(k)/K(k) = K'(k_1)/(N K(k_1))$ as $\tan(\pi f_s) = \tan(\pi f_p)/k$, see <see cref="LowPassStopEdge"/>.
    /// </summary>
    /// <remarks>The gain is $1$ at DC for odd orders and $10^{-R_p/20}$ for even orders.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The order, ripple, attenuation, edge or digits are out of range.</exception>
    /// <example><code>EllipticFilter.LowPassOfOrder(5, 1, 40, new Rational(1, 8))</code></example>
    public static DigitalFilter LowPassOfOrder(int order, Rational rippleDb, Rational stopbandDb, Rational edge, int digits = RationalMath.DefaultDigits)
        => Stable(order, rippleDb, stopbandDb, edge, highPass: false, digits);

    /// <summary>
    /// The high-pass of the given order, as <see cref="LowPassOfOrder(int, Rational, Rational, Rational, int)"/> with the passband above
    /// <paramref name="edge"/> and $\tan(\pi f_s) = k\tan(\pi f_p)$, see <see cref="HighPassStopEdge"/>.
    /// </summary>
    /// <remarks>The gain is $1$ at Nyquist for odd orders and $10^{-R_p/20}$ for even orders.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">The order, ripple, attenuation, edge or digits are out of range.</exception>
    public static DigitalFilter HighPassOfOrder(int order, Rational rippleDb, Rational stopbandDb, Rational edge, int digits = RationalMath.DefaultDigits)
        => Stable(order, rippleDb, stopbandDb, edge, highPass: true, digits);

    /// <summary>The low-pass of a given order for <c>double</c> arguments; the coefficients are rounded to <c>double</c> precision at the end.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The order, ripple, attenuation or edge is out of range.</exception>
    public static DigitalFilter LowPassOfOrder(int order, double rippleDb, double stopbandDb, double edge)
        => Rounded(OfOrder(order, Db(rippleDb), Db(stopbandDb), Edge(edge), highPass: false, BandDesign.RoundedDigits).ToRounded());

    /// <summary>The high-pass of a given order for <c>double</c> arguments; the coefficients are rounded to <c>double</c> precision at the end.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The order, ripple, attenuation or edge is out of range.</exception>
    public static DigitalFilter HighPassOfOrder(int order, double rippleDb, double stopbandDb, double edge)
        => Rounded(OfOrder(order, Db(rippleDb), Db(stopbandDb), Edge(edge), highPass: true, BandDesign.RoundedDigits).ToRounded());

    /// <summary>
    /// The low-pass of <see cref="LowPassOfOrder(int, Rational, Rational, Rational, int)"/> as sections of second order (and one of first
    /// order for odd orders), the form in which a filter of higher order is run with <c>double</c> samples. Every pole pair goes with
    /// the zero pair of the same index, the pair closest to the edge comes last, and every section has the gain 1 at DC; <see cref="FilterSections.Gain"/>
    /// is 1 for odd orders and $10^{-R_p/20}$ for even orders.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The order, ripple, attenuation, edge or digits are out of range.</exception>
    /// <example><code>EllipticFilter.LowPassSections(8, 1, 40, new Rational(1, 24))</code></example>
    public static FilterSections LowPassSections(int order, Rational rippleDb, Rational stopbandDb, Rational edge, int digits = RationalMath.DefaultDigits)
        => SectionsOfOrder(order, rippleDb, stopbandDb, edge, highPass: false, digits);

    /// <summary>
    /// The high-pass of <see cref="HighPassOfOrder(int, Rational, Rational, Rational, int)"/> as sections, as
    /// <see cref="LowPassSections"/> with the gain 1 of every section at Nyquist.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The order, ripple, attenuation, edge or digits are out of range.</exception>
    public static FilterSections HighPassSections(int order, Rational rippleDb, Rational stopbandDb, Rational edge, int digits = RationalMath.DefaultDigits)
        => SectionsOfOrder(order, rippleDb, stopbandDb, edge, highPass: true, digits);

    /// <summary>
    /// The stopband edge $f_s$ (cycles per sample) of <see cref="LowPassOfOrder(int, Rational, Rational, Rational, int)"/> to
    /// <paramref name="digits"/> decimals, rounded up: from $f_s$ on the attenuation is at least <paramref name="stopbandDb"/>, and
    /// <see cref="LowPassAt(Rational, Rational, Rational, Rational, int)"/> with this edge gives the filter of the same order.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The order, ripple, attenuation, edge or digits are out of range.</exception>
    public static Rational LowPassStopEdge(int order, Rational rippleDb, Rational stopbandDb, Rational edge, int digits = RationalMath.DefaultDigits)
        => StopEdge(order, rippleDb, stopbandDb, edge, highPass: false, digits);

    /// <summary>The stopband edge of <see cref="HighPassOfOrder(int, Rational, Rational, Rational, int)"/>, rounded down.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The order, ripple, attenuation, edge or digits are out of range.</exception>
    public static Rational HighPassStopEdge(int order, Rational rippleDb, Rational stopbandDb, Rational edge, int digits = RationalMath.DefaultDigits)
        => StopEdge(order, rippleDb, stopbandDb, edge, highPass: true, digits);

    /// <summary><see cref="Order(double, double, double, double)"/> for exact specifications.</summary>
    public static int Order(Rational rippleDb, Rational stopbandDb, Rational passEdge, Rational stopEdge, int digits = RationalMath.DefaultDigits)
    {
        Precise.CheckDigits(digits);
        return Plan(rippleDb, stopbandDb, passEdge, stopEdge, Work(digits)).Order;
    }

    /// <summary>The low-pass of <see cref="LowPassAt(double, double, double, double)"/> with coefficients to <paramref name="digits"/> decimals.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The ripple, attenuation, edges or resulting order are out of range.</exception>
    public static DigitalFilter LowPassAt(Rational rippleDb, Rational stopbandDb, Rational passEdge, Rational stopEdge, int digits = RationalMath.DefaultDigits)
    {
        if (!(passEdge < stopEdge))
        {
            throw new ArgumentOutOfRangeException(nameof(stopEdge), stopEdge, "The low-pass needs passEdge < stopEdge.");
        }

        return Realize(rippleDb, stopbandDb, passEdge, stopEdge, highPass: false, digits).ToFilter();
    }

    /// <summary>The high-pass of <see cref="HighPassAt(double, double, double, double)"/> with coefficients to <paramref name="digits"/> decimals.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The ripple, attenuation, edges or resulting order are out of range.</exception>
    public static DigitalFilter HighPassAt(Rational rippleDb, Rational stopbandDb, Rational passEdge, Rational stopEdge, int digits = RationalMath.DefaultDigits)
    {
        if (!(stopEdge < passEdge))
        {
            throw new ArgumentOutOfRangeException(nameof(stopEdge), stopEdge, "The high-pass needs stopEdge < passEdge.");
        }

        return Realize(rippleDb, stopbandDb, passEdge, stopEdge, highPass: true, digits).ToFilter();
    }

    /// <summary>The band-pass with coefficients to <paramref name="digits"/> decimals.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The ripple, attenuation, edges or resulting order are out of range.</exception>
    public static DigitalFilter BandPassAt(Rational rippleDb, Rational stopbandDb, Rational passLower, Rational passUpper, Rational stopLower,
        Rational stopUpper, int digits = RationalMath.DefaultDigits)
        => Band(rippleDb, stopbandDb, passLower, passUpper, stopLower, stopUpper, stop: false, digits).ToFilter();

    /// <summary>The band-stop with coefficients to <paramref name="digits"/> decimals.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The ripple, attenuation, edges or resulting order are out of range.</exception>
    public static DigitalFilter BandStopAt(Rational rippleDb, Rational stopbandDb, Rational passLower, Rational passUpper, Rational stopLower,
        Rational stopUpper, int digits = RationalMath.DefaultDigits)
        => Band(rippleDb, stopbandDb, passLower, passUpper, stopLower, stopUpper, stop: true, digits).ToFilter();

    /// <summary>The prototype order of the band-pass for exact specifications.</summary>
    public static int BandPassOrder(Rational rippleDb, Rational stopbandDb, Rational passLower, Rational passUpper, Rational stopLower,
        Rational stopUpper, int digits = RationalMath.DefaultDigits)
    {
        Precise.CheckDigits(digits);
        return PlanBand(rippleDb, stopbandDb, passLower, passUpper, stopLower, stopUpper, stop: false, Work(digits)).Order;
    }

    /// <summary>The prototype order of the band-stop for exact specifications.</summary>
    public static int BandStopOrder(Rational rippleDb, Rational stopbandDb, Rational passLower, Rational passUpper, Rational stopLower,
        Rational stopUpper, int digits = RationalMath.DefaultDigits)
    {
        Precise.CheckDigits(digits);
        return PlanBand(rippleDb, stopbandDb, passLower, passUpper, stopLower, stopUpper, stop: true, Work(digits)).Order;
    }

    /// <summary>
    /// The low-pass, or with <paramref name="highPass"/> the high-pass, of a given order 1, 2 or 4 with exact coefficients in radicals,
    /// for the pre-warped passband edge $t = \tan(\omega_p/2)$. The selectivity $k$ is fitted to the order, the ripple and the attenuation
    /// as in <see cref="LowPassAt(Rational, Rational, Rational, Rational, int)"/>, so the stopband starts at the pre-warped edge $t/k$
    /// (low-pass) or $tk$ (high-pass). With $d = \sqrt{(10^{R_p/10}-1)/(10^{A_s/10}-1)}$ the moduli are $\kappa_0 = d$,
    /// $\kappa_i = 2\sqrt{\kappa_{i-1}}/(1+\kappa_{i-1})$ (Landen transformation) and $k = \kappa_m$ for $N = 2^m$ ($N \le 4$: at order 8 the nested radicals take minutes to evaluate). The elliptic
    /// rational function is the composition of $x \mapsto (2x^2 - 1 - \kappa_{i-1})/(1 + \kappa_{i-1} - 2\kappa_{i-1}x^2)$,
    /// which is inverted step by step in real radicals for the poles and zeros. The gain is $10^{-R_p/20}$ at DC (low-pass) or
    /// Nyquist (high-pass) for orders 2 and 4, and 1 for order 1.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The order, ripple, attenuation or $t$ is out of range.</exception>
    /// <exception cref="NotSupportedException">Orders 3 and 5 to 8 (no radical form is offered for them);
    /// use <see cref="LowPassSections"/> with <c>digits</c>.</exception>
    /// <example><code>EllipticFilter.Sections(2, 1, 20, 1).ToFilter(20)</code></example>
    public static FilterSections Sections(int order, Rational rippleDb, Rational stopbandDb, Rational t, bool highPass = false)
    {
        CheckExact(order, rippleDb, stopbandDb);
        Chebyshev.Check(order, MaxOrder, t);
        using var section = Steps.Section("Elliptic exact sections");
        var (gain, prototype) = ExactPrototype(order, rippleDb, stopbandDb);
        return SectionTransform.LowHigh(gain, prototype, order, t, highPass);
    }

    /// <summary>
    /// The band-pass, or with <paramref name="stop"/> the band-stop, of order 1, 2 or 4 (the filter has twice that order) with exact
    /// coefficients, for the pre-warped passband edges $t_1 &lt; t_2$. The prototype of <see cref="Sections"/> is taken at
    /// $s = q/(Br)$ (band-pass) or $s = Br/q$ (band-stop) with $q = (1-w)^2 + t_1 t_2 (1+w)^2$, $r = 1 - w^2$, $B = t_2 - t_1$ and $w = z^{-1}$.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The order, ripple, attenuation or edges are out of range.</exception>
    /// <exception cref="NotSupportedException">Orders 3 and 5 to 8.</exception>
    public static FilterSections BandSections(int order, Rational rippleDb, Rational stopbandDb, Rational lower, Rational upper, bool stop = false)
    {
        CheckExact(order, rippleDb, stopbandDb);
        Chebyshev.Check(order, MaxOrder, lower);
        using var section = Steps.Section("Elliptic exact band sections");
        var (gain, prototype) = ExactPrototype(order, rippleDb, stopbandDb);
        return SectionTransform.Band(gain, prototype, order, lower, upper, stop);
    }

    private static void CheckExact(int order, Rational rippleDb, Rational stopbandDb)
    {
        CheckSpecification(rippleDb, stopbandDb);
        if (order < 1 || order > MaxOrder)
        {
            throw new ArgumentOutOfRangeException(nameof(order), order, $"The order must be between 1 and {MaxOrder}.");
        }

        if (order is not (1 or 2 or 4))
        {
            throw new NotSupportedException($"Exact elliptic coefficients are offered for the orders 1, 2 and 4, not for {order}. Use LowPassOfOrder or HighPassOfOrder for coefficients to a chosen number of digits.");
        }

        if (!(rippleDb < stopbandDb))
        {
            throw new ArgumentOutOfRangeException(nameof(stopbandDb), stopbandDb, "The stopband attenuation is too small for the passband ripple.");
        }
    }

    // the unit-edge prototype of order 2^m in radicals
    private static (Expression Gain, List<SectionTransform.Analog> Sections) ExactPrototype(int order, Rational rippleDb, Rational stopbandDb)
    {
        var eps = Expression.Sqrt(Expression.Pow(10, rippleDb / 10) - 1);
        if (order == 1)
        {
            return (1, [new SectionTransform.Analog([1], [1, eps])]);
        }

        int layers = System.Numerics.BitOperations.Log2((uint)order);
        var kappa = new Expression[layers];
        kappa[0] = eps / Expression.Sqrt(Expression.Pow(10, stopbandDb / 10) - 1);
        for (int i = 1; i < layers; i++)
        {
            kappa[i] = 2 * Expression.Sqrt(kappa[i - 1]) / (1 + kappa[i - 1]);
        }

        Steps.AddFormula("Discrimination", $@"d = {kappa[0].ToLatex()}");

        // the squared poles: solve R(x) = j/eps from the outermost layer inwards; x^2 = (1 + kappa)(1 + y)/(2 (1 + kappa y))
        var d = kappa[0];
        Expression two = 2;
        var inverse = 1 / eps;
        var common = (1 + d) / (two * (1 + d * d * inverse * inverse));
        List<(Expression Re, Expression Im)> squares = [(common * (1 + d * inverse * inverse), common * (inverse * (1 - d)))];
        // the zeros: R(x) has its poles where the outermost layer has x^2 = (1 + d)/(2 d)
        List<Expression> zeros = [(1 + d) / (two * d)];
        for (int i = 1; i < layers; i++)
        {
            var k = kappa[i];
            var next = new List<(Expression, Expression)>();
            foreach (var (re, im) in squares)
            {
                // the principal root u + j v of the square; the sign of v is the sign of the imaginary part
                var modulus = Expression.Sqrt(re * re + im * im);
                var u = Expression.Sqrt((modulus + re) / 2);
                var v = im / (two * u);
                foreach (var sign in (ReadOnlySpan<int>)[1, -1])
                {
                    var (x, y) = (sign * u, sign * v);
                    var scale = (1 + k) / (two * ((1 + k * x) * (1 + k * x) + k * k * y * y));
                    next.Add((scale * ((1 + x) * (1 + k * x) + k * y * y), scale * (y * (1 - k))));
                }
            }

            squares = next;
            zeros = [.. zeros.SelectMany(z =>
            {
                var root = Expression.Sqrt(z);
                return new[] { (1 + k) * (1 + root) / (two * (1 + k * root)), (1 + k) * (root - 1) / (two * (k * root - 1)) };
            })];
        }

        var sections = new List<SectionTransform.Analog>(squares.Count);
        for (int i = 0; i < squares.Count; i++)
        {
            var (re, im) = squares[i];
            // s^2 = -x^2 gives s^2 + 2 sigma s + m with m = |x^2| and sigma^2 = (m - Re x^2)/2
            var m = Expression.Sqrt(re * re + im * im);
            var sigma = Expression.Sqrt((m - re) / 2);
            var zero = zeros[i];
            sections.Add(new SectionTransform.Analog([m * zero, 0, m], [zero * m, zero * two * sigma, zero]));
        }

        return (Expression.Pow(10, -rippleDb / 20), sections);
    }

    // double arguments are read as their shortest decimal form (decibels) or as Rational.FromDouble reads them (edges)
    private static Rational Db(double value) =>
        double.IsFinite(value) ? Rational.FromShortestDecimal(value) : throw new ArgumentOutOfRangeException(nameof(value), value, "The value must be finite.");

    private static Rational Edge(double value) =>
        double.IsFinite(value) ? Rational.FromDouble(value) : throw new ArgumentOutOfRangeException(nameof(value), value, "The edge must be finite.");

    private static int Work(int digits) => digits + 30;

    private static Transfer Realize(Rational rippleDb, Rational stopbandDb, Rational passEdge, Rational stopEdge, bool highPass, int digits)
    {
        Precise.CheckDigits(digits);
        int work = Work(digits);
        var p = Plan(rippleDb, stopbandDb, passEdge, stopEdge, work);
        int scaled = work + 2 * p.Order * (Precise.Magnitude(passEdge) + Precise.Magnitude(Precise.Half - passEdge));
        if (scaled > work)
        {
            p = Plan(rippleDb, stopbandDb, passEdge, stopEdge, scaled);
        }

        return Realization.LowHigh(p.Poles, p.Zeros, p.Order, Precise.Prewarp(passEdge, scaled), highPass, p.Target, digits, scaled);
    }

    private static Prototype PlanOrder(int order, Rational rippleDb, Rational stopbandDb, Rational edge, int work)
    {
        if (order < 1 || order > MaxChosenOrder)
        {
            throw new ArgumentOutOfRangeException(nameof(order), order, $"The order must be between 1 and {MaxChosenOrder}.");
        }

        CheckSpecification(rippleDb, stopbandDb);
        if (!(edge.IsPositive && edge < Precise.Half))
        {
            throw new ArgumentOutOfRangeException(nameof(edge), edge, "The edge must be in (0, 0.5) cycles per sample.");
        }

        var (eps, k1) = Discrimination(rippleDb, stopbandDb, work);
        return Fit(order, rippleDb, eps, k1, Ratio(k1, work), work);
    }

    private static Transfer OfOrder(int order, Rational rippleDb, Rational stopbandDb, Rational edge, bool highPass, int digits)
    {
        var (p, decimals, work) = PrototypeOfOrder(order, rippleDb, stopbandDb, edge, highPass, digits);
        return Realization.LowHigh(p.Poles, p.Zeros, order, Precise.Prewarp(edge, work), highPass, p.Target, decimals, work);
    }

    private static FilterSections SectionsOfOrder(int order, Rational rippleDb, Rational stopbandDb, Rational edge, bool highPass, int digits)
    {
        var (p, decimals, work) = PrototypeOfOrder(order, rippleDb, stopbandDb, edge, highPass, digits);
        var t = Precise.Prewarp(edge, work);
        var sections = new List<FilterSection>();
        if (order % 2 == 1)
        {
            // the middle pole is real; its imaginary part is rounding noise
            Add([new Cx(p.Poles[order / 2].Re, 0)], []);
        }

        // Poles[i] and Poles[order - 1 - i] are conjugate, Zeros[i] belongs to the same index; index 0 is the pair closest to the edge
        for (int i = (order / 2) - 1; i >= 0; i--)
        {
            var pole = p.Poles[i];
            Add([pole, new Cx(pole.Re, -pole.Im)], [p.Zeros[i]]);
        }

        return new FilterSections(ConstantExpression.Approximately(RationalMath.Round(p.Target, decimals)), sections);

        void Add(Cx[] poles, ZeroPair[] zeros)
        {
            var h = Realization.LowHigh(poles, zeros, poles.Length, t, highPass, Rational.One, decimals, work);
            if (!h.ToFilter().IsStable)
            {
                throw Unresolved(order);
            }

            sections.Add(new FilterSection([.. h.B.Select(Expression.Constant)], [.. h.A.Select(Expression.Constant)]));
        }
    }

    // the prototype, the decimals of the coefficients and the working digits for a filter of a given order
    private static (Prototype Prototype, int Decimals, int Work) PrototypeOfOrder(
        int order, Rational rippleDb, Rational stopbandDb, Rational edge, bool highPass, int digits)
    {
        Precise.CheckDigits(digits);
        var p = PlanOrder(order, rippleDb, stopbandDb, edge, Work(digits));
        // poles close to the unit circle make |A| small there: one more decimal for every leading zero of each 1 - |z|^2, so that the
        // rounding of the coefficients stays far below |A|
        var t = Precise.Prewarp(edge, Work(digits));
        int decimals = digits;
        foreach (var pole in p.Poles)
        {
            // the analog pole s = x + jy, scaled to the edge, has 1 - |z|^2 = -4x / ((1 - x)^2 + y^2) at z = (1 + s)/(1 - s)
            var scale = highPass ? t / (pole.Re * pole.Re + pole.Im * pole.Im) : t;
            Rational x = scale * pole.Re, y = scale * pole.Im;
            var distance = -4 * x / ((1 - x) * (1 - x) + y * y);
            decimals += distance.IsPositive && distance < 1 ? Precise.Magnitude(distance) : 0;
        }

        decimals = Math.Min(decimals, Precise.MaxDigits);
        int work = Work(decimals) + 2 * order * (Precise.Magnitude(edge) + Precise.Magnitude(Precise.Half - edge));
        if (work > Work(digits))
        {
            p = PlanOrder(order, rippleDb, stopbandDb, edge, work);
        }

        return (p, decimals, work);
    }

    private static DigitalFilter Stable(int order, Rational rippleDb, Rational stopbandDb, Rational edge, bool highPass, int digits)
    {
        var filter = OfOrder(order, rippleDb, stopbandDb, edge, highPass, digits).ToFilter();
        return filter.IsStable ? filter : throw Unresolved(order);
    }

    private static DigitalFilter Rounded(DigitalFilter filter) => filter.IsStable ? filter : throw Unresolved(filter.Order);

    private static ArgumentOutOfRangeException Unresolved(int order) => new("edge",
        $"The elliptic filter of order {order} has poles too close to the unit circle for coefficients of this precision; use exact arguments with more digits or a lower order.");

    private static Rational StopEdge(int order, Rational rippleDb, Rational stopbandDb, Rational edge, bool highPass, int digits)
    {
        Precise.CheckDigits(digits);
        int work = Work(digits);
        var p = PlanOrder(order, rippleDb, stopbandDb, edge, work);
        var t = Precise.Prewarp(edge, work);
        var stop = highPass ? t * p.Selectivity : t / p.Selectivity;
        var f = RationalMath.Round(RationalMath.Atan(stop, work) / RationalMath.Pi(work), work);
        // one unit of the last decimal outward, away from the passband
        var unit = new Rational(1, BigInteger.Pow(10, digits));
        var rounded = RationalMath.Round(f, digits);
        return highPass ? rounded - unit : rounded + unit;
    }

    private static Transfer Band(Rational rippleDb, Rational stopbandDb, Rational passLower, Rational passUpper, Rational stopLower, Rational stopUpper,
        bool stop, int digits)
    {
        Precise.CheckDigits(digits);
        int order = PlanBand(rippleDb, stopbandDb, passLower, passUpper, stopLower, stopUpper, stop, Work(digits)).Order;
        Prototype? cached = null;
        Prototype Get(int work) => cached ??= PlanBand(rippleDb, stopbandDb, passLower, passUpper, stopLower, stopUpper, stop, work + 20);
        return BandDesign.Design(w => Get(w).Poles, w => Get(w).Zeros, order, passLower, passUpper, stop, w => Get(w).Target, digits);
    }

    private static Prototype PlanBand(Rational rippleDb, Rational stopbandDb, Rational passLower, Rational passUpper, Rational stopLower,
        Rational stopUpper, bool stop, int work)
    {
        CheckSpecification(rippleDb, stopbandDb);
        BandDesign.CheckEdges(passLower, passUpper);
        bool ordered = stop
            ? passLower < stopLower && stopLower < stopUpper && stopUpper < passUpper
            : stopLower.IsPositive && stopLower < passLower && passUpper < stopUpper && stopUpper < Precise.Half;
        if (!ordered)
        {
            throw new ArgumentOutOfRangeException(nameof(stopLower), stopLower,
                stop ? "The band-stop needs passLower < stopLower < stopUpper < passUpper." : "The band-pass needs 0 < stopLower < passLower and passUpper < stopUpper < 0.5.");
        }

        var w1 = Precise.Prewarp(passLower, work);
        var w2 = Precise.Prewarp(passUpper, work);
        // prototype frequency of a stopband edge (above 1 by the ordering); the smaller one is the stricter
        Rational Mapped(Rational f)
        {
            var w = Precise.Prewarp(f, work);
            var q = Rational.Abs((w * w - w1 * w2) / ((w2 - w1) * w));
            return stop ? 1 / q : q;
        }

        var kSpec = RationalMath.Round(1 / Smaller(Mapped(stopLower), Mapped(stopUpper)), work);
        return DesignPrototype(rippleDb, stopbandDb, kSpec, work);
    }

    private static Rational Smaller(Rational a, Rational b) => a < b ? a : b;

    private sealed record Prototype(int Order, Cx[] Poles, ZeroPair[] Zeros, Rational Target, Rational Selectivity);

    private static Prototype Plan(Rational rippleDb, Rational stopbandDb, Rational passEdge, Rational stopEdge, int work)
    {
        CheckSpecification(rippleDb, stopbandDb);
        if (!(passEdge.IsPositive && passEdge < Precise.Half && stopEdge.IsPositive && stopEdge < Precise.Half && passEdge != stopEdge))
        {
            throw new ArgumentOutOfRangeException(nameof(passEdge), passEdge, "The edges must lie in (0, 0.5) cycles per sample and differ.");
        }

        // selectivity of the pre-warped edges, always below 1
        Rational tp = Precise.Prewarp(passEdge, work), ts = Precise.Prewarp(stopEdge, work);
        var kSpec = RationalMath.Round(passEdge < stopEdge ? tp / ts : ts / tp, work);
        return DesignPrototype(rippleDb, stopbandDb, kSpec, work);
    }

    private static void CheckSpecification(Rational rippleDb, Rational stopbandDb)
    {
        Chebyshev.CheckDecibels(rippleDb, 10, nameof(rippleDb));
        Chebyshev.CheckDecibels(stopbandDb, 100, nameof(stopbandDb));
    }

    // the ripple parameter eps and the discrimination k1 = eps / sqrt(10^(As/10) - 1)
    private static (Rational Eps, Rational K1) Discrimination(Rational rippleDb, Rational stopbandDb, int work)
    {
        var eps = Chebyshev.RippleEps(rippleDb, work);
        var a = Precise.Exp10(stopbandDb / 20, work);
        var k1 = RationalMath.Round(eps / RationalMath.Sqrt(a * a - 1, work), work);
        if (!(k1 < 1))
        {
            throw new ArgumentOutOfRangeException(nameof(stopbandDb), stopbandDb, "The stopband attenuation is too small for the passband ripple.");
        }

        return (eps, k1);
    }

    // the unit-edge prototype (passband edge 1, stopband edge 1/k) with the order and the selectivity fitted to the specification
    private static Prototype DesignPrototype(Rational rippleDb, Rational stopbandDb, Rational kSpec, int work)
    {
        var (eps, k1) = Discrimination(rippleDb, stopbandDb, work);
        var k1Ratio = Ratio(k1, work);
        var needed = k1Ratio / Ratio(kSpec, work);
        if (needed > MaxOrder)
        {
            throw new ArgumentOutOfRangeException(nameof(stopbandDb), stopbandDb, $"The required order {Rational.Ceiling(needed)} exceeds {MaxOrder}.");
        }

        return Fit(Math.Max(1, (int)Rational.Ceiling(needed).Numerator), rippleDb, eps, k1, k1Ratio, work);
    }

    // the prototype of order n, with the selectivity k from the degree equation
    private static Prototype Fit(int n, Rational rippleDb, Rational eps, Rational k1, Rational k1Ratio, int work)
    {
        // the nome of the fitted selectivity: K'(k)/K(k) = K'(k1)/(n K(k1))
        var pi = RationalMath.Pi(work + 5);
        var target = RationalMath.Round(k1Ratio / n, work);
        // 1 - k is about 8 e^(-pi/target): when that is below the working precision, the two edges and the poles cannot be told apart
        if (pi > target * (work - 10) * new Rational(23, 10))
        {
            throw new ArgumentOutOfRangeException("stopbandDb",
                $"The stopband attenuation is so close to the passband ripple {rippleDb.ToDouble()} dB that the transition band of order {n} cannot be resolved; raise the attenuation or the digits.");
        }

        var rootQ = RationalMath.Exp(-pi * target * Precise.Half, work);
        var q = RationalMath.Round(rootQ * rootQ, work);
        var tiny = RationalMath.Pow(10, -work, work);

        var (theta2, theta3) = Thetas(q, tiny, work);
        var ratio = theta2 / theta3;
        var k = RationalMath.Round(4 * rootQ * ratio * ratio, work);

        var f = El1(1 / eps, k1, work);
        var bigK1 = pi / (2 * Agm(1, RationalMath.Sqrt(1 - k1 * k1, work), work));
        var v0 = RationalMath.Round(f / (n * bigK1), work);

        // cd(u K, k) = theta3(0) theta2(v) / (theta2(0) theta3(v)) with v = pi u / 2
        Cx Cd(Rational re, Rational im) => (theta3 / theta2 * ThetaQuotient(pi * re * Precise.Half, pi * im * Precise.Half, q, tiny, work)).Round(work);

        var i1 = new Cx(0, 1);
        var poles = new List<Cx>();
        for (int i = 1; i <= n; i++)
        {
            var p = (i1 * Cd(new Rational(2 * i - 1, n), -v0)).Round(work);
            if (p.Re.IsNegative)
            {
                poles.Add(p);
            }
        }

        if (poles.Count != n)
        {
            throw new InvalidOperationException("The elliptic pole selection did not yield the order.");
        }

        var zeros = new List<ZeroPair>();
        for (int i = 1; i <= n / 2; i++)
        {
            var z = (i1 / (k * Cd(new Rational(2 * i - 1, n), 0))).Round(work);
            zeros.Add(new ZeroPair(RationalMath.Round(z.Im * z.Im, work), Exact: false));
        }

        return new Prototype(n, poles.ToArray(), zeros.ToArray(), Chebyshev.DcValue(n, rippleDb, work), k);
    }

    // (sum q^(m(m+1)), 1 + 2 sum q^(m^2))
    private static (Rational Theta2, Rational Theta3) Thetas(Rational q, Rational tiny, int work)
    {
        Rational two = 0, three = 1;
        // square = q^(m^2), power = q^m
        Rational square = 1, power = 1;
        for (int m = 0; square > tiny; m++)
        {
            if (m > 0)
            {
                three += 2 * square;
            }

            two += RationalMath.Round(square * power, work);
            square = RationalMath.Round(square * power * power * q, work);
            power = RationalMath.Round(power * q, work);
        }

        return (two, three);
    }

    // sum q^(m(m+1)) cos((2m+1)v) / (1 + 2 sum q^(m^2) cos(2mv)) for complex v = x + iy
    private static Cx ThetaQuotient(Rational x, Rational y, Rational q, Rational tiny, int work)
    {
        var cos = RationalMath.Cos(x, work);
        var sin = RationalMath.Sin(x, work);
        var grow = RationalMath.Exp(Rational.Abs(y), work);
        var up = RationalMath.Exp(-y, work) * new Cx(cos, sin);         // e^(iv)
        var down = RationalMath.Exp(y, work) * new Cx(cos, -sin);       // e^(-iv)
        up = up.Round(work);
        down = down.Round(work);
        Cx up2 = (up * up).Round(work), down2 = (down * down).Round(work);

        Cx numerator = Cx.Of(0), denominator = Cx.Of(1);
        Cx oddUp = up, oddDown = down, evenUp = Cx.Of(1), evenDown = Cx.Of(1);
        // square = q^(m^2), power = q^m; bound = the largest modulus of the next terms
        Rational square = 1, power = 1, bound = grow;
        for (int m = 0; square * bound > tiny; m++)
        {
            if (m > 0)
            {
                denominator = (denominator + square * (evenUp + evenDown)).Round(work);
            }

            numerator = (numerator + RationalMath.Round(square * power, work) * (Precise.Half * (oddUp + oddDown))).Round(work);
            square = RationalMath.Round(square * power * power * q, work);
            power = RationalMath.Round(power * q, work);
            bound = RationalMath.Round(bound * grow * grow, work);
            oddUp = (oddUp * up2).Round(work);
            oddDown = (oddDown * down2).Round(work);
            evenUp = (evenUp * up2).Round(work);
            evenDown = (evenDown * down2).Round(work);
        }

        return numerator / denominator;
    }

    // K'(k)/K(k) = agm(1, k') / agm(1, k)
    private static Rational Ratio(Rational k, int work) =>
        RationalMath.Round(Agm(1, RationalMath.Sqrt(1 - k * k, work), work) / Agm(1, k, work), work);

    // the arithmetic-geometric mean
    private static Rational Agm(Rational a, Rational b, int work)
    {
        var tolerance = RationalMath.Pow(10, -(work - 3), work);
        for (int i = 0; i < 100 && Rational.Abs(a - b) > tolerance; i++)
        {
            (a, b) = (RationalMath.Round((a + b) * Precise.Half, work), RationalMath.Sqrt(a * b, work));
        }

        return (a + b) * Precise.Half;
    }

    // Bulirsch's el1(x, kc) = F(atan x, sqrt(1 - kc^2)) for x > 0
    private static Rational El1(Rational x, Rational kc, int work)
    {
        var tolerance = RationalMath.Pow(10, -(work / 2), work);
        var y = RationalMath.Round(1 / x, work);
        Rational m = 1;
        BigInteger turns = 0;
        for (int i = 0; i < 100; i++)
        {
            var e = RationalMath.Round(m * kc, work);
            var g = m;
            m += kc;
            y = RationalMath.Round(y - e / y, work);
            if (y.IsZero)
            {
                y = RationalMath.Sqrt(e, work) * tolerance * tolerance;
            }

            if (Rational.Abs(g - kc) <= tolerance * g)
            {
                break;
            }

            kc = 2 * RationalMath.Sqrt(e, work);
            turns *= 2;
            if (y.IsNegative)
            {
                turns++;
            }
        }

        if (y.IsNegative)
        {
            turns++;
        }

        return (RationalMath.Atan(m / y, work) + RationalMath.Pi(work) * turns) / m;
    }
}
