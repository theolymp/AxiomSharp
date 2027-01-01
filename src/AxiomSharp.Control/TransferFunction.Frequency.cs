using System.Runtime.InteropServices;
using System.Collections.Immutable;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Control;

public sealed partial class TransferFunction
{
    private const int MaxOrder = 64;
    private const int MaxPoints = 100_000;

    /// <summary>
    /// The pieces of $G(j\omega)$: with $N(j\omega) = N_r + j N_i$ and $D(j\omega) = D_r + j D_i$ (real polynomials in $\omega$),
    /// $G(j\omega) = (N_r D_r + N_i D_i + j(N_i D_r - N_r D_i))/(D_r^2 + D_i^2)$ and $|G|^2 = (N_r^2 + N_i^2)/(D_r^2 + D_i^2)$.
    /// </summary>
    private sealed record Parts(Polynomial<Rational> Nr, Polynomial<Rational> Ni, Polynomial<Rational> Dr, Polynomial<Rational> Di)
    {
        public Polynomial<Rational> MagNum => Nr * Nr + Ni * Ni;
        public Polynomial<Rational> MagDen => Dr * Dr + Di * Di;
        public Polynomial<Rational> ReNum => Nr * Dr + Ni * Di;
        public Polynomial<Rational> ImNum => Ni * Dr - Nr * Di;
    }

    private Parts Split()
    {
        if (Numerator.IsZero)
        {
            throw new NotSupportedException("The zero transfer function has no frequency response worth analysing.");
        }

        if (Order > MaxOrder || Numerator.Degree > MaxOrder)
        {
            throw new NotSupportedException($"Frequency analysis is limited to degree {MaxOrder}.");
        }

        var (nr, ni) = AtJw(Numerator);
        var (dr, di) = AtJw(Denominator);
        return new Parts(nr, ni, dr, di);
    }

    // p(j w): even powers give the real part (sign (-1)^(k/2)), odd powers the imaginary part (sign (-1)^((k-1)/2))
    private static (Polynomial<Rational> Re, Polynomial<Rational> Im) AtJw(Polynomial<Rational> p)
    {
        var re = new Rational[p.Degree + 1];
        var im = new Rational[p.Degree + 1];
        for (int k = 0; k <= p.Degree; k++)
        {
            bool negative = (k / 2) % 2 == 1;
            (k % 2 == 0 ? re : im)[k] = negative ? -p[k] : p[k];
        }
        return (Polynomial.Of(re), Polynomial.Of(im));
    }

    // coefficients of u = w^2: every second coefficient starting at offset
    private static Polynomial<Rational> InU(Polynomial<Rational> p, int offset)
    {
        var c = new List<Rational>();
        for (int k = offset; k <= p.Degree; k += 2)
        {
            c.Add(p[k]);
        }

        return Polynomial.Of(c.ToArray());
    }

    private static double Horner(Polynomial<Rational> p, double x)
    {
        double y = 0;
        for (int k = p.Degree; k >= 0; k--)
        {
            y = y * x + p[k].ToDouble();
        }

        return y;
    }

    private static void CheckFrequency(double w, string name)
    {
        if (!double.IsFinite(w) || w < 0)
        {
            throw new ArgumentOutOfRangeException(name, "The angular frequency must be finite and non-negative.");
        }
    }

    private static double[] LogSpace(double from, double to, int points)
    {
        if (!double.IsFinite(from) || !double.IsFinite(to) || from <= 0 || to <= from)
        {
            throw new ArgumentOutOfRangeException(nameof(from), "Need 0 < from < to (finite).");
        }

        if (points < 2 || points > MaxPoints)
        {
            throw new ArgumentOutOfRangeException(nameof(points), $"The number of points must lie in [2, {MaxPoints}].");
        }

        double a = Math.Log10(from), b = Math.Log10(to);
        var w = new double[points];
        for (int i = 0; i < points; i++)
        {
            w[i] = Math.Pow(10, a + (b - a) * i / (points - 1));
        }

        w[0] = from;
        w[^1] = to;
        return w;
    }

    private static VariableExpression Omega => Expression.Variable("omega");

    // ---------------------------------------------------------------- exact frequency response

    /// <summary>The real part of $G(j\omega)$ as a rational function of <paramref name="w"/>.</summary>
    public Expression RealPart(VariableExpression w)
    {
        ArgumentNullException.ThrowIfNull(w);
        var p = Split();
        return (p.ReNum.ToExpression(w) / p.MagDen.ToExpression(w)).Tidy();
    }

    /// <summary>The imaginary part of $G(j\omega)$ as a rational function of <paramref name="w"/>.</summary>
    public Expression ImaginaryPart(VariableExpression w)
    {
        ArgumentNullException.ThrowIfNull(w);
        var p = Split();
        return (p.ImNum.ToExpression(w) / p.MagDen.ToExpression(w)).Tidy();
    }

    /// <summary>$G(j\omega) = \operatorname{Re} + i\operatorname{Im}$ where <c>i</c> is the symbol named <c>i</c>.</summary>
    public Expression FrequencyResponse(VariableExpression w) => RealPart(w) + Expression.Variable("i") * ImaginaryPart(w);

    /// <summary>$|G(j\omega)|^2 = (N_r^2 + N_i^2)/(D_r^2 + D_i^2)$, a rational function of $\omega^2$ (exact).</summary>
    public Expression MagnitudeSquared(VariableExpression w)
    {
        ArgumentNullException.ThrowIfNull(w);
        var p = Split();
        return (p.MagNum.ToExpression(w) / p.MagDen.ToExpression(w)).Tidy();
    }

    /// <summary>$|G(j\omega)|$. For $G = 1/(s+1)$ this is $1/\sqrt{1+\omega^2}$.</summary>
    public Expression Magnitude(VariableExpression w) => Expression.Sqrt(MagnitudeSquared(w)).Tidy();

    /// <summary>$20\log_{10}|G(j\omega)|$ in dB. For $G = 1/(s+1)$ and $\omega = 1$ this is $-3.01$ dB.</summary>
    public Expression MagnitudeDb(VariableExpression w)
        => (Expression.Constant(new Rational(10)) * Expression.Log(MagnitudeSquared(w), Expression.Constant(new Rational(10)))).Tidy();

    /// <summary>
    /// The phase of $G(j\omega)$ in radians as a sum of one $\operatorname{atan}$ term per pole and zero $p = a + jb$:
    /// the factor $(j\omega - p)$ has the argument $\operatorname{atan}((\omega - b)/(-a))$ for $a &lt; 0$ and $\pi + \operatorname{atan}(\cdot)$ for $a &gt; 0$
    /// (continuous in $\omega$), zeros add and poles subtract, a negative gain adds $-\pi$. A root at the origin contributes $\pm\pi/2$.
    /// A root $jb$ on the imaginary axis away from the origin (an undamped resonator or an ideal notch) contributes
    /// $-\pi/2 + \pi\,\operatorname{heaviside}(\omega - b)$: the phase jumps by $\pi$ at $\omega = b$, as in the limit of vanishing damping.
    /// Roots are exact when rational and carry the guaranteed error bound of <see cref="PolynomialRoots"/> otherwise.
    /// For $G = 1/(s+1)$ this is $-\operatorname{atan}\omega$.
    /// </summary>
    public Expression PhaseRadians(VariableExpression w)
    {
        ArgumentNullException.ThrowIfNull(w);
        Split();
        Expression sum = Expression.Constant(Rational.Zero);
        if (Numerator.LeadingCoefficient.IsNegative)
        {
            sum -= Expression.Pi;
        }

        foreach (var r in Zeros)
        {
            sum += r.Multiplicity * FactorPhase(r, w);
        }

        foreach (var r in Poles)
        {
            sum -= r.Multiplicity * FactorPhase(r, w);
        }

        return sum.Tidy();
    }

    private static Expression FactorPhase(PolynomialRoot r, VariableExpression w)
    {
        Rational a = r.Real, b = r.Imaginary;
        if (a.IsZero)
        {
            return b.IsZero
                ? Expression.Pi / 2
                : Expression.Pi * Transforms.Heaviside(w - Expression.Constant(b)) - Expression.Pi / 2;
        }

        var arc = Expression.Atan((w - Expression.Constant(b)) / Expression.Constant(-a));
        return a.IsNegative ? arc : Expression.Pi + arc;
    }

    /// <summary>The phase in degrees as an expression, see <see cref="PhaseRadians"/>.</summary>
    public Expression PhaseDegrees(VariableExpression w) => (PhaseRadians(w) * 180 / Expression.Pi).Tidy();

    // ---------------------------------------------------------------- numeric

    /// <summary>The same with $\omega$ given with its unit, such as <c>10.RadiansPerSecond()</c>.</summary>
    public double MagnitudeAt(AngularFrequency<double> omega) =>
        MagnitudeAt(omega.AsBaseUnit());

    /// <summary>The value at a frequency in Hz, $\omega = 2\pi f$.</summary>
    public double MagnitudeAt(Frequency<double> frequency) =>
        MagnitudeAt(2 * Math.PI * frequency.AsBaseUnit());

    /// <summary>$|G(j\omega)|$ as a double.</summary>
    public double MagnitudeAt(double omega)
    {
        CheckFrequency(omega, nameof(omega));
        var p = Split();
        return Math.Sqrt(Horner(p.MagNum, omega) / Horner(p.MagDen, omega));
    }

    /// <summary>The complex value $G(j\omega)$ as a double pair (Horner evaluation of $N(j\omega)$ and $D(j\omega)$).</summary>
    internal System.Numerics.Complex ResponseAt(double omega)
    {
        CheckFrequency(omega, nameof(omega));
        var s = new System.Numerics.Complex(0, omega);
        return ComplexHorner(Numerator, s) / ComplexHorner(Denominator, s);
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

    /// <summary>The same with $\omega$ given with its unit, such as <c>10.RadiansPerSecond()</c>.</summary>
    public double MagnitudeDbAt(AngularFrequency<double> omega) =>
        MagnitudeDbAt(omega.AsBaseUnit());

    /// <summary>The value at a frequency in Hz, $\omega = 2\pi f$.</summary>
    public double MagnitudeDbAt(Frequency<double> frequency) =>
        MagnitudeDbAt(2 * Math.PI * frequency.AsBaseUnit());

    /// <summary>$20\log_{10}|G(j\omega)|$ as a double.</summary>
    public double MagnitudeDbAt(double omega) => 20 * Math.Log10(MagnitudeAt(omega));

    private static double FactorPhaseAt(PolynomialRoot r, double w)
    {
        double a = r.Real.ToDouble(), b = r.Imaginary.ToDouble(), x = -a, y = w - b;
        if (r.Real.IsZero)
        {
            return y > 0 ? Math.PI / 2 : y < 0 ? -Math.PI / 2 : 0;
        }

        double arc = Math.Atan(y / x);
        return x > 0 ? arc : Math.PI + arc;
    }

    /// <summary>The same with $\omega$ given with its unit, such as <c>10.RadiansPerSecond()</c>.</summary>
    public double PhaseRadiansAt(AngularFrequency<double> omega) =>
        PhaseRadiansAt(omega.AsBaseUnit());

    /// <summary>The value at a frequency in Hz, $\omega = 2\pi f$.</summary>
    public double PhaseRadiansAt(Frequency<double> frequency) =>
        PhaseRadiansAt(2 * Math.PI * frequency.AsBaseUnit());

    /// <summary>The phase of $G(j\omega)$ in radians, continuous in $\omega$ (same convention as <see cref="PhaseRadians"/>; not reduced to $(-\pi, \pi]$).</summary>
    public double PhaseRadiansAt(double omega)
    {
        CheckFrequency(omega, nameof(omega));
        Split();
        return PhaseAt(Zeros, Poles, omega);
    }

    private double PhaseAt(ImmutableArray<PolynomialRoot> zeros, ImmutableArray<PolynomialRoot> poles, double w)
    {
        double sum = Numerator.LeadingCoefficient.IsNegative ? -Math.PI : 0;
        foreach (var r in zeros)
        {
            sum += r.Multiplicity * FactorPhaseAt(r, w);
        }

        foreach (var r in poles)
        {
            sum -= r.Multiplicity * FactorPhaseAt(r, w);
        }

        return sum;
    }

    /// <summary>
    /// Bode samples at <paramref name="points"/> logarithmically spaced frequencies in [<paramref name="from"/>, <paramref name="to"/>].
    /// </summary>
    /// <param name="from">First frequency, $&gt; 0$.</param>
    /// <param name="to">Last frequency, $&gt;$ <paramref name="from"/>.</param>
    /// <param name="points">Number of samples, 2 to 100000.</param>
    public BodeData Bode(double from, double to, int points)
    {
        var w = LogSpace(from, to, points);
        var p = Split();
        var zeros = Zeros;
        var poles = Poles;
        var mag = new double[points];
        var phase = new double[points];
        for (int i = 0; i < points; i++)
        {
            mag[i] = 10 * Math.Log10(Horner(p.MagNum, w[i]) / Horner(p.MagDen, w[i]));
            phase[i] = PhaseAt(zeros, poles, w[i]) * 180 / Math.PI;
        }
        return new BodeData(ImmutableCollectionsMarshal.AsImmutableArray(w), ImmutableCollectionsMarshal.AsImmutableArray(mag), ImmutableCollectionsMarshal.AsImmutableArray(phase));
    }

    /// <summary>The Nyquist curve $G(j\omega)$ at <paramref name="points"/> logarithmically spaced frequencies (same arguments as <see cref="Bode(double, double, int)"/>).</summary>
    public NyquistData Nyquist(double from, double to, int points)
    {
        var w = LogSpace(from, to, points);
        var p = Split();
        var re = new double[points];
        var im = new double[points];
        for (int i = 0; i < points; i++)
        {
            double den = Horner(p.MagDen, w[i]);
            re[i] = Horner(p.ReNum, w[i]) / den;
            im[i] = Horner(p.ImNum, w[i]) / den;
        }
        return new NyquistData(ImmutableCollectionsMarshal.AsImmutableArray(w), ImmutableCollectionsMarshal.AsImmutableArray(re), ImmutableCollectionsMarshal.AsImmutableArray(im));
    }

    // ---------------------------------------------------------------- corner frequencies

    /// <summary>
    /// The corner frequencies $|p|$ of all nonzero poles and zeros (one entry per complex-conjugate pair), ascending. Rational roots and complex
    /// pairs of a quadratic factor $a s^2 + b s + c$ with $b^2 &lt; 4ac$ (where $\omega_n = \sqrt{c/a}$) are exact.
    /// For $1/(s+1)$ the only corner is $1$ rad/s, where the magnitude is $-3.01$ dB.
    /// </summary>
    public ImmutableArray<CornerFrequency> CornerFrequencies()
    {
        Split();
        var result = new List<CornerFrequency>();
        void Collect(Polynomial<Rational> poly, bool isPole)
        {
            if (poly.IsConstant)
            {
                return;
            }

            foreach (var f in PolynomialRoots.Factor(poly.Coefficients).Factors)
            {
                var q = f.Factor;
                if (q.Degree == 1)
                {
                    var r = -q[0] / q[1];
                    if (!r.IsZero)
                    {
                        result.Add(Corner(Expression.Constant(r.IsNegative ? -r : r), isPole, f.Multiplicity));
                    }
                }
                else if (q.Degree == 2 && q[1] * q[1] - 4 * q[0] * q[2] < Rational.Zero)
                {
                    var sq = q[0] / q[2];
                    result.Add(Corner(PolynomialRoots.IsSquare(sq, out var root) ? Expression.Constant(root) : Expression.Sqrt(Expression.Constant(sq)), isPole, f.Multiplicity));
                }
                else
                {
                    foreach (var r in PolynomialRoots.RootsOfFactor(f).Where(r => !r.Imaginary.IsNegative && !(r.Real.IsZero && r.Imaginary.IsZero)))
                    {
                        var m = r.Real * r.Real + r.Imaginary * r.Imaginary;
                        result.Add(Corner(Expression.Sqrt(Expression.Constant(m)), isPole, r.Multiplicity));
                    }
                }
            }
        }
        Collect(Numerator, false);
        Collect(Denominator, true);
        return [.. result.OrderBy(c => c.Value)];
    }

    private static CornerFrequency Corner(Expression omega, bool isPole, int multiplicity)
        => new(omega.Tidy(), omega.Evaluate().ToDouble(), isPole, multiplicity);
}
