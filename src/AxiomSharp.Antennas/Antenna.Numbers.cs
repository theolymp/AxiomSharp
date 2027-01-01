using AxiomSharp.AdvancedFunctions;

namespace AxiomSharp.Antennas;

public sealed partial record Antenna
{
    private const int MaxSearchLength = 10;

    private static Rational Number(Expression e, string what) => e.Tidy() is ConstantExpression { Value: var v }
        ? v
        : throw new InvalidOperationException($"A value with digits needs a number as {what}, not {e}.");

    private static void Check(int digits)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(digits);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, MaxDigits);
    }

    // decimals lost by cancellation when the size is tiny
    private static int Guard(Rational size)
    {
        if (size > 37 || size < new Rational(1, System.Numerics.BigInteger.Pow(10, 30)))
        {
            throw new ArgumentOutOfRangeException(nameof(size), size, "Values are computed for sizes from 1e-30 to 37 wavelengths.");
        }

        int guard = 12;
        for (var s = size; s < Rational.One; s *= 10)
        {
            guard += 6;
        }

        return guard;
    }

    private static Rational PowerIntegral(Rational length, int w)
    {
        var a = RationalMath.Round(2 * length * RationalMath.Pi(w + 8), w + 5);
        Rational Si(Rational x) => RationalSpecialFunctions.SineIntegral(x, w);
        Rational Cin(Rational x) => RationalSpecialFunctions.EntireCosineIntegral(x, w);
        var cin = Cin(a);
        return cin + (RationalMath.Sin(a, w) * (Si(2 * a) - (2 * Si(a))) / 2)
            + (RationalMath.Cos(a, w) * ((2 * cin) - Cin(2 * a)) / 2);
    }

    /// <summary><see cref="RadiationResistance()"/> in ohms with an absolute error below $10^{-d}$, $d \le 500$.</summary>
    /// <exception cref="InvalidOperationException">The size or the impedance is not a number.</exception>
    public Rational RadiationResistance(int digits)
    {
        Check(digits);
        var size = Number(Size, "size");
        var eta = Number(Impedance, "impedance");
        int w = digits + Guard(size) + Magnitude(eta) + Magnitude(size * size * size * size);
        var pi = RationalMath.Pi(w);
        var value = Kind switch
        {
            AntennaKind.Hertzian => 2 * pi * eta * size * size / 3,
            AntennaKind.ShortDipole => pi * eta * size * size / 6,
            AntennaKind.SmallLoop => pi * eta * size * size * size * size / 6,
            AntennaKind.Dipole => eta * PowerIntegral(size, w) / (2 * pi),
            _ => eta * PowerIntegral(2 * size, w) / (4 * pi),
        };
        return RationalMath.Round(value, digits);
    }

    private static int Magnitude(Rational x)
    {
        int m = 0;
        for (var a = Rational.Abs(x); a >= 1; a /= 10)
        {
            m++;
        }

        return m;
    }

    /// <summary><see cref="InputResistance()"/> in ohms to <paramref name="digits"/> decimals.</summary>
    public Rational InputResistance(int digits)
    {
        if (!IsSinusoidal)
        {
            return RadiationResistance(digits);
        }

        Check(digits);
        CheckFed();
        var l = Number(DipoleLength, "length");

        // 1/sin^2 magnifies the error near whole lengths
        var distance = Rational.Abs(l - Rational.Floor(l + new Rational(1, 2)));
        int extra = 0;
        for (var d = l < new Rational(1, 2) ? l : distance; d < Rational.One && extra < 100; d *= 10)
        {
            extra += 2;
        }

        int w = digits + extra + 8;
        var s = RationalMath.Sin(l * RationalMath.Pi(w + 8), w);
        return RationalMath.Round(UnroundedResistance(w) / (s * s), digits);
    }

    // for the input resistance: may use more decimals than the public limit
    private Rational UnroundedResistance(int digits)
    {
        var size = Number(Size, "size");
        var eta = Number(Impedance, "impedance");
        int w = digits + Guard(size) + Magnitude(eta);
        var pi = RationalMath.Pi(w);
        return eta * PowerIntegral(Number(DipoleLength, "length"), w) / ((Kind == AntennaKind.Monopole ? 4 : 2) * pi);
    }

    // F as a function of u = cos(theta), for the dipole of length l
    private static Rational Shape(Rational l, Rational u, int w)
    {
        var pi = RationalMath.Pi(w + 6);
        var numerator = RationalMath.Cos(RationalMath.Round(l * pi * u, w + 4), w) - RationalMath.Cos(l * pi, w);
        var s = 1 - (u * u);
        return s.IsZero ? Rational.Zero : numerator / RationalMath.Sqrt(s, w);
    }

    private static Rational SquaredShape(Rational l, Rational u, int w)
    {
        var f = Shape(l, u, w);
        return RationalMath.Round(f * f, w);
    }

    // the largest F^2 over 0 <= u < 1: broadside for l <= 1, otherwise samples and a ternary search around the best one
    private static Rational MaximumOfSquare(Rational l, int w)
    {
        if (l <= Rational.One)
        {
            return SquaredShape(l, Rational.Zero, w);
        }

        if (l > MaxSearchLength)
        {
            throw new ArgumentOutOfRangeException(nameof(l), l, $"The search for the maximum stops at {MaxSearchLength} wavelengths.");
        }

        int samples = 24 * (int)Rational.Ceiling(l).Numerator;
        int best = 0;
        var bestValue = Rational.Zero;
        for (int i = 0; i < samples; i++)
        {
            var value = SquaredShape(l, new Rational(i, samples), 12);
            if (value > bestValue)
            {
                (best, bestValue) = (i, value);
            }
        }

        var low = new Rational(Math.Max(0, best - 1), samples);
        var high = new Rational(Math.Min(samples, best + 1), samples);

        // the value is flat at the maximum: an argument to half the decimals is enough
        var width = new Rational(1, System.Numerics.BigInteger.Pow(10, (w / 2) + 3));
        while (high - low > width)
        {
            var third = (high - low) / 3;
            var m1 = RationalMath.Round(low + third, w);
            var m2 = RationalMath.Round(high - third, w);
            (low, high) = SquaredShape(l, m1, w) < SquaredShape(l, m2, w) ? (m1, high) : (low, m2);
        }

        var inside = SquaredShape(l, (low + high) / 2, w);
        var broadside = SquaredShape(l, Rational.Zero, w);
        return inside > broadside ? inside : broadside;
    }

    /// <summary>
    /// The directivity to <paramref name="digits"/> decimals. Up to $\ell = 1$ it is the closed form
    /// <see cref="Directivity()"/>; for $1 \lt \ell \le 10$ the maximum is found by sampling and a ternary search (a numerical
    /// search, not a proof that no narrower lobe is higher).
    /// </summary>
    public Rational Directivity(int digits)
    {
        Check(digits);
        if (!IsSinusoidal)
        {
            return RationalMath.Round(new Rational(3, 2), digits);
        }

        var l = Number(DipoleLength, "length");
        int w = digits + (2 * Guard(l));
        var d = 2 * MaximumOfSquare(l, w) / PowerIntegral(l, w);
        return RationalMath.Round(Kind == AntennaKind.Monopole ? 2 * d : d, digits);
    }

    /// <summary>
    /// The width of the main lobe between the half-power directions, in radians: $\pi/2$ for the short elements
    /// ($\sin^2\theta = 1/2$ at $\pi/4$ and $3\pi/4$).
    /// </summary>
    /// <exception cref="InvalidOperationException">A dipole or monopole: no closed form, use <see cref="BeamWidth(int)"/>.</exception>
    public SiResult<AngleKind> BeamWidth() => IsSinusoidal
        ? throw new InvalidOperationException("The half-power angle of a dipole has no closed form; use BeamWidth(digits).")
        : new((Fn.Pi / 2).Tidy());

    /// <summary>
    /// The half-power beam width in radians to <paramref name="digits"/> decimals, by bisection for a dipole with
    /// $\ell \le 1$ (there $F$ falls monotonically from broadside). For the monopole it is the part above the ground,
    /// half of the dipole value.
    /// </summary>
    /// <exception cref="NotSupportedException">$\ell \gt 1$ (several lobes).</exception>
    public Rational BeamWidth(int digits)
    {
        Check(digits);
        if (!IsSinusoidal)
        {
            return RationalMath.Round(RationalMath.Pi(digits + 4) / 2, digits);
        }

        var l = Number(DipoleLength, "length");
        if (l > Rational.One)
        {
            throw new NotSupportedException("Beam widths are computed for dipoles up to one wavelength.");
        }

        int w = digits + (2 * Guard(l));
        var half = SquaredShape(l, Rational.Zero, w) / 2;
        Rational low = Rational.Zero, high = Rational.One;
        var width = new Rational(1, System.Numerics.BigInteger.Pow(10, digits + 4));
        while (high - low > width)
        {
            var mid = (low + high) / 2;
            (low, high) = SquaredShape(l, mid, w) > half ? (mid, high) : (low, mid);
        }

        // the lobe reaches from acos(u) to pi - acos(u): its width is 2 asin(u) = pi - 2 acos(u)
        var angle = RationalMath.Pi(digits + 6) - (2 * RationalMath.Acos(low, digits + 6));
        return RationalMath.Round(Kind == AntennaKind.Monopole ? angle / 2 : angle, digits);
    }

    // F^2 as a function of u = cos(theta), for quadrature and search of arrays
    internal Expression SquaredPattern(VariableExpression u)
    {
        if (!IsSinusoidal)
        {
            return 1 - (u * u);
        }

        var l = Expression.Constant(Number(DipoleLength, "length"));
        var f = Fn.Cos(Fn.Pi * l * u) - Fn.Cos(Fn.Pi * l);
        return f * f / (1 - (u * u));
    }

    internal Rational SquaredPatternAt(Rational u, int digits) => !IsSinusoidal
        ? 1 - (u * u)
        : SquaredShape(Number(DipoleLength, "length"), u, digits);

}
