using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Physics;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Quantum;

/// <summary>
/// The quantum numbers $n \ge 1$, $0 \le l \lt n$, $-l \le m \le l$ of a bound state. Impossible combinations are refused;
/// the <c>default</c> value ($n = 0$) is no state and is refused where it is used.
/// </summary>
public readonly record struct OrbitalNumbers
{
    /// <summary>The largest principal quantum number that is supported.</summary>
    public const int Largest = 30;

    /// <summary>The numbers $(n, l, m)$.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The combination is impossible.</exception>
    public OrbitalNumbers(int n, int l, int m = 0)
    {
        if (n is < 1 or > Largest)
        {
            throw new ArgumentOutOfRangeException(nameof(n), $"The principal quantum number must lie between 1 and {Largest}, not {n}.");
        }

        if (l < 0 || l >= n)
        {
            throw new ArgumentOutOfRangeException(nameof(l), $"The angular number l = {l} must satisfy 0 <= l < n = {n}.");
        }

        if (m < -l || m > l)
        {
            throw new ArgumentOutOfRangeException(nameof(m), $"The magnetic number m = {m} must satisfy |m| <= l = {l}.");
        }

        (N, L, M) = (n, l, m);
    }

    /// <summary>The principal quantum number.</summary>
    public int N { get; }

    /// <summary>The angular momentum quantum number.</summary>
    public int L { get; }

    /// <summary>The magnetic quantum number.</summary>
    public int M { get; }

    /// <inheritdoc />
    public override string ToString() => $"(n={N}, l={L}, m={M})";
}

/// <summary>Whether a transition gives off or takes up a photon.</summary>
public enum PhotonProcess
{
    /// <summary>The energy falls: a photon is emitted.</summary>
    Emission = 1,

    /// <summary>The energy rises: a photon is absorbed.</summary>
    Absorption,

    /// <summary>Both states have the same energy.</summary>
    Degenerate,
}

/// <summary>A transition between two states: the photon and the electric dipole selection rule $\Delta l = \pm1$, $|\Delta m| \le 1$.</summary>
public sealed record OrbitalTransition(PhotonProcess Process, SiResult<Energy> PhotonEnergy, SiResult<Frequency> Frequency,
    SiResult<Length>? Wavelength, bool DipoleAllowed);

/// <summary>
/// A bound state of one electron in the field of a point charge $Z$, without spin, fine structure or the motion of the nucleus.
/// Lengths are Bohr radii $a_0$, wave functions have the unit $a_0^{-3/2}$.
/// </summary>
public sealed class HydrogenState
{
    // L_k^(alpha)(x), ascending
    private readonly Rational[] _laguerre;

    /// <summary>The state with the given numbers and nuclear charge.</summary>
    /// <exception cref="ArgumentException">The numbers are the default value.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The charge is not between 1 and 200.</exception>
    public HydrogenState(OrbitalNumbers numbers, int charge = 1)
    {
        if (numbers.N == 0)
        {
            throw new ArgumentException("No quantum numbers were given (default value).", nameof(numbers));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(charge, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(charge, 200);
        (Numbers, Charge) = (numbers, charge);
        var (k, alpha) = (numbers.N - numbers.L - 1, (2 * numbers.L) + 1);
        _laguerre = new Rational[k + 1];
        for (var j = 0; j <= k; j++)
        {
            var value = new Rational(Factorial(k + alpha), Factorial(k - j) * Factorial(alpha + j) * Factorial(j));
            _laguerre[j] = j % 2 == 0 ? value : -value;
        }
    }

    /// <summary>The state $(n, l, m)$.</summary>
    public static HydrogenState Of(int n, int l, int m = 0, int charge = 1) => new(new(n, l, m), charge);

    /// <summary>The quantum numbers.</summary>
    public OrbitalNumbers Numbers { get; }

    /// <summary>The nuclear charge $Z$.</summary>
    public int Charge { get; }

    /// <summary>The CODATA 2022 value of the Rydberg energy $13.605693122990\,\mathrm{eV}$, a measured value.</summary>
    public static SiResult<Energy> RydbergCodata2022 { get; } =
        new(Expression.Constant(new Rational(13_605_693_122_990, 1_000_000_000_000) * PhysicalConstants.ElementaryCharge));

    /// <summary>The CODATA 2022 value of the Bohr radius $5.29177210544 \cdot 10^{-11}\,\mathrm{m}$, a measured value.</summary>
    public static SiResult<Length> BohrRadiusCodata2022 { get; } =
        new(Expression.Constant(new Rational(529_177_210_544, BigInteger.Pow(10, 22))));

    private static BigInteger Factorial(int n)
    {
        var result = BigInteger.One;
        for (var i = 2; i <= n; i++)
        {
            result *= i;
        }

        return result;
    }

    // x = 2 Z r / n
    private Rational Scale => new(2 * Charge, Numbers.N);

    private Rational NormSquared
    {
        get
        {
            var (n, l) = (Numbers.N, Numbers.L);
            return Scale * Scale * Scale * new Rational(Factorial(n - l - 1), 2 * n * Factorial(n + l));
        }
    }

    private static Expression C(Rational value) => Expression.Constant(value);

    private static Expression Sum(Rational[] coefficients, Expression x) => Polynomial.Of(coefficients).ToExpression(x);

    /// <summary>The radial function $R_{nl}(r)$, $r$ in Bohr radii; normalised by $\int R^2 r^2\,dr = 1$.</summary>
    public Expression Radial(Expression r)
    {
        ArgumentNullException.ThrowIfNull(r);
        var x = C(Scale) * r;
        var power = Numbers.L == 0 ? C(1) : Expression.Pow(x, C(Numbers.L));
        return (Expression.Sqrt(C(NormSquared)) * power * Expression.Exp(-x / C(2)) * Sum(_laguerre, x)).Simplify();
    }

    // P_l as ascending coefficients by (k+1) P_{k+1} = (2k+1) c P_k - k P_{k-1}
    private static Rational[] Legendre(int l)
    {
        Rational[] before = [1], now = [0, 1];
        if (l == 0)
        {
            return before;
        }

        for (var k = 1; k < l; k++)
        {
            var next = new Rational[k + 2];
            for (var i = 0; i < next.Length; i++)
            {
                var shifted = i > 0 ? now[i - 1] * ((2 * k) + 1) : Rational.Zero;
                var old = i < before.Length ? before[i] * k : Rational.Zero;
                next[i] = (shifted - old) / (k + 1);
            }

            (before, now) = (now, next);
        }

        return now;
    }

    /// <summary>
    /// The polar part of the spherical harmonic, $\sqrt{\frac{2l+1}{4\pi}\frac{(l-|m|)!}{(l+|m|)!}} P_l^{|m|}(\cos\theta)$,
    /// without the Condon-Shortley sign, for $0 \le \theta \le \pi$.
    /// </summary>
    public Expression Polar(Expression theta)
    {
        ArgumentNullException.ThrowIfNull(theta);
        var (l, m) = (Numbers.L, Math.Abs(Numbers.M));
        var p = Legendre(l);
        for (var d = 0; d < m; d++)
        {
            p = [.. Enumerable.Range(1, p.Length - 1).Select(i => p[i] * i)];
        }

        var norm = new Rational((2 * l) + 1, 4) * new Rational(Factorial(l - m), Factorial(l + m));
        var sine = m == 0 ? C(1) : Expression.Pow(Expression.Sin(theta), C(m));
        return (Expression.Sqrt(C(norm) / Expression.Pi) * sine * Sum(p, Expression.Cos(theta))).Simplify();
    }

    /// <summary>
    /// The real orbital: $R_{nl}$ times the polar part, times $\sqrt2\cos m\varphi$ for $m \gt 0$ and $\sqrt2 \sin|m|\varphi$
    /// for $m \lt 0$. For $m \ne 0$ it is a sum of the complex states $\pm m$.
    /// </summary>
    public Expression RealOrbital(Expression r, Expression theta, Expression phi)
    {
        ArgumentNullException.ThrowIfNull(phi);
        var m = Numbers.M;
        var azimuth = m == 0 ? C(1)
            : Expression.Sqrt(C(2)) * (m > 0 ? Expression.Cos(C(m) * phi) : Expression.Sin(C(-m) * phi));
        return (Radial(r) * Polar(theta) * azimuth).Simplify();
    }

    /// <summary>The probability density $|\psi_{nlm}|^2$ of the complex state, which does not depend on $\varphi$.</summary>
    public Expression Density(Expression r, Expression theta)
    {
        var (radial, polar) = (Radial(r), Polar(theta));
        return (radial * radial * polar * polar).Simplify();
    }

    /// <summary>The radial probability density $P(r) = r^2 R_{nl}(r)^2$.</summary>
    public Expression RadialDistribution(Expression r)
    {
        var radial = Radial(r);
        return (r * r * radial * radial).Simplify();
    }

    // integral of x^shift a(x) b(x) e^{-x} over the half line, shift >= 0
    private static Rational Moment(Rational[] a, Rational[] b, int shift)
    {
        var sum = Rational.Zero;
        for (var i = 0; i < a.Length; i++)
        {
            for (var j = 0; j < b.Length; j++)
            {
                if (!a[i].IsZero && !b[j].IsZero)
                {
                    sum += a[i] * b[j] * new Rational(Factorial(shift + i + j), BigInteger.One);
                }
            }
        }

        return sum;
    }

    private static Rational Pow(Rational value, int exponent)
    {
        var result = Rational.One;
        for (var i = 0; i < Math.Abs(exponent); i++)
        {
            result *= value;
        }

        return exponent < 0 ? Rational.One / result : result;
    }

    /// <summary>The exact expectation value $\langle r^k\rangle$ in $a_0^k$.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The integral diverges ($k \le -2l-3$), or $k$ exceeds 100.</exception>
    public Rational Expectation(int power)
    {
        var shift = (2 * Numbers.L) + 2 + power;
        if (shift < 0 || power > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(power),
                $"<r^{power}> of {Numbers} {(shift < 0 ? "diverges at the origin" : "is not supported above r^100")}.");
        }

        return NormSquared * Pow(Rational.One / Scale, power + 3) * Moment(_laguerre, _laguerre, shift);
    }

    /// <summary>The energy in Rydberg units, $-Z^2/n^2$.</summary>
    public Rational EnergyInRydberg => new(-Charge * Charge, Numbers.N * Numbers.N);

    /// <summary>The expectation value of the kinetic energy in Rydberg units, from the derivative of the wave function.</summary>
    public Rational KineticExpectation
    {
        get
        {
            // R' = (2Z/n) N e^{-x/2} x^{l-1} q(x) with q = l L + x L' - x L / 2
            var l = Numbers.L;
            var q = new Rational[_laguerre.Length + 1];
            for (var j = 0; j < _laguerre.Length; j++)
            {
                q[j] += _laguerre[j] * (l + j);
                q[j + 1] -= _laguerre[j] / 2;
            }

            var derivative = NormSquared / Scale * Moment(q, q, 2 * l);
            var centrifugal = l == 0 ? Rational.Zero : NormSquared / Scale * (l * (l + 1)) * Moment(_laguerre, _laguerre, 2 * l);
            return derivative + centrifugal;
        }
    }

    /// <summary>The expectation value of the potential energy $-2Z/r$ in Rydberg units.</summary>
    public Rational PotentialExpectation => -2 * Charge * Expectation(-1);

    /// <summary>The overlap $\langle\psi|\varphi\rangle$ with a state of the same nucleus; exact, 0 for orthogonal states.</summary>
    /// <exception cref="ArgumentException">The states belong to different nuclear charges.</exception>
    public Expression Overlap(HydrogenState other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (other.Charge != Charge)
        {
            throw new ArgumentException($"The states belong to the charges {Charge} and {other.Charge}.", nameof(other));
        }

        if (other.Numbers.L != Numbers.L || other.Numbers.M != Numbers.M)
        {
            return C(0);
        }

        var l = Numbers.L;
        var rate = (Scale + other.Scale) / 2;
        var sum = Rational.Zero;
        for (var i = 0; i < _laguerre.Length; i++)
        {
            for (var j = 0; j < other._laguerre.Length; j++)
            {
                var p = (2 * l) + i + j + 2;
                sum += _laguerre[i] * other._laguerre[j] * Pow(Scale, l + i) * Pow(other.Scale, l + j)
                    * new Rational(Factorial(p), BigInteger.One) / Pow(rate, p + 1);
            }
        }

        return sum.IsZero ? C(0) : (Expression.Sqrt(C(NormSquared * other.NormSquared)) * C(sum)).Simplify();
    }

    /// <summary>The number of spheres on which the wave function vanishes, $n - l - 1$.</summary>
    public int RadialNodes => Numbers.N - Numbers.L - 1;

    /// <summary>The number of nodal planes and cones, $l$.</summary>
    public int AngularNodes => Numbers.L;

    /// <summary>The radii of the spherical nodes in $a_0$, with <paramref name="digits"/> correct decimals.</summary>
    public ImmutableArray<Rational> NodeRadii(int digits = 30) =>
        [.. OrbitalRoots.Of(_laguerre, Digits(digits)).Select(x => RationalMath.Round(x / Scale, digits))];

    private static int Digits(int digits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, 500);
        return digits;
    }

    // (l+1) L + x L' - x L / 2: its roots are the extrema of r R
    private Rational[] Extrema
    {
        get
        {
            var q = new Rational[_laguerre.Length + 1];
            for (var j = 0; j < _laguerre.Length; j++)
            {
                q[j] += _laguerre[j] * (Numbers.L + 1 + j);
                q[j + 1] -= _laguerre[j] / 2;
            }

            return q;
        }
    }

    // the root x with the largest x^(2l+2) e^(-x) L(x)^2
    private Rational Best(IEnumerable<Rational> roots, int digits) => roots.MaxBy(x =>
    {
        var value = Rational.Zero;
        for (var j = _laguerre.Length - 1; j >= 0; j--)
        {
            value = (value * x) + _laguerre[j];
        }

        return RationalMath.Round(
            Pow(x, (2 * Numbers.L) + 2) * value * value * RationalMath.Exp(-x, digits + 60), digits + 40);
    });

    /// <summary>The most likely radius in $a_0$ with <paramref name="digits"/> correct decimals: the highest maximum of $P(r)$.</summary>
    public Rational MostLikelyRadius(int digits) =>
        RationalMath.Round(Best(OrbitalRoots.Of(Extrema, Digits(digits) + 5), digits) / Scale, digits);

    /// <summary>
    /// The most likely radius in $a_0$ in closed form, for at most one radial node ($n - l \le 2$; $n^2/Z$ for none);
    /// <c>null</c> otherwise: use <see cref="MostLikelyRadius(int)"/>.
    /// </summary>
    public Expression? MostLikelyRadius()
    {
        var q = Extrema;
        if (RadialNodes == 0)
        {
            return C(-q[0] / q[1] / Scale);
        }

        if (RadialNodes > 1)
        {
            return null;
        }

        var root = Expression.Sqrt(C((q[1] * q[1]) - (4 * q[0] * q[2])));
        Expression[] candidates = [(C(-q[1]) + root) / C(2 * q[2]), (C(-q[1]) - root) / C(2 * q[2])];
        var best = Best(candidates.Select(c => c.Evaluate(40)), 30);
        var x = candidates.MinBy(c => Rational.Abs(c.Evaluate(40) - best))!;
        return (x / C(Scale)).Simplify();
    }

    /// <summary>The energy $-Z^2 R_y / n^2$ for the given Rydberg energy.</summary>
    public SiResult<Energy> Energy(Si<Energy> rydberg) => new((C(EnergyInRydberg) * rydberg.Value).Simplify());

    /// <summary>The transition to <paramref name="target"/>.</summary>
    public OrbitalTransition TransitionTo(HydrogenState target, Si<Energy> rydberg)
    {
        ArgumentNullException.ThrowIfNull(target);
        var difference = target.EnergyInRydberg - EnergyInRydberg;
        var process = difference.IsZero ? PhotonProcess.Degenerate
            : difference.IsNegative ? PhotonProcess.Emission : PhotonProcess.Absorption;
        var energy = (C(Rational.Abs(difference)) * rydberg.Value).Simplify();
        var frequency = (energy / C(PhysicalConstants.Planck)).Simplify();
        var wavelength = difference.IsZero ? null
            : new SiResult<Length>((C(PhysicalConstants.Planck * PhysicalConstants.SpeedOfLight) / energy).Simplify());
        var allowed = Math.Abs(target.Numbers.L - Numbers.L) == 1 && Math.Abs(target.Numbers.M - Numbers.M) <= 1;
        return new(process, new(energy), new(frequency), wavelength, allowed);
    }

    /// <summary>
    /// A section through the real orbital as SVG: the plane $x z$ ($y z$ for $m \lt 0$), blue where it is positive, red where
    /// it is negative, stronger where $|\psi|$ is larger. Axes in Bohr radii. Drawn in floating point.
    /// </summary>
    public string SectionSvg(int cells = 121)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(cells, 11);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(cells, 401);
        var half = (2.2 * Numbers.N * Numbers.N / Charge) + (2.0 / Charge);
        var (l, m) = (Numbers.L, Math.Abs(Numbers.M));
        var radial = _laguerre.Select(c => c.ToDouble()).ToArray();
        var p = Legendre(l).Select(c => c.ToDouble()).ToArray();
        for (var d = 0; d < m; d++)
        {
            p = [.. Enumerable.Range(1, p.Length - 1).Select(i => p[i] * i)];
        }

        double Horner(double[] a, double x)
        {
            var value = 0.0;
            for (var j = a.Length - 1; j >= 0; j--)
            {
                value = (value * x) + a[j];
            }

            return value;
        }

        var values = new double[cells, cells];
        var largest = 0.0;
        for (var i = 0; i < cells; i++)
        {
            for (var k = 0; k < cells; k++)
            {
                var u = half * (((2.0 * i) + 1) / cells - 1);
                var z = half * (((2.0 * k) + 1) / cells - 1);
                var r = Math.Sqrt((u * u) + (z * z));
                var cos = r > 0 ? z / r : 1;
                var x = Scale.ToDouble() * r;
                var value = Math.Pow(x, l) * Math.Exp(-x / 2) * Horner(radial, x) * Math.Pow(Math.Abs(u) / Math.Max(r, 1e-300), m) * Horner(p, cos);
                // left of the axis the azimuth is phi + pi
                if (u < 0 && m % 2 == 1)
                {
                    value = -value;
                }

                values[i, k] = value;
                largest = Math.Max(largest, Math.Abs(value));
            }
        }

        return OrbitalSvg.Draw(values, largest, half, Numbers.M < 0 ? "y in a0" : "x in a0", "z in a0", $"n={Numbers.N}, l={l}, m={Numbers.M}");
    }

    /// <inheritdoc />
    public override string ToString() => Charge == 1 ? $"hydrogen {Numbers}" : $"hydrogen-like Z={Charge} {Numbers}";
}
