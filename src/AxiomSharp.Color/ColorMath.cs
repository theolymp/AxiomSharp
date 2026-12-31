namespace AxiomSharp.Colors;

// Arithmetic shared by the colour types: IEEE types use System.Math, every other number type goes through exact
// rationals and RationalMath with a requested number of decimal digits.
internal static class ColorMath<T>
    where T : struct, INumber<T>
{
    private static readonly bool Integral = typeof(T) == typeof(int) || typeof(T) == typeof(long) || typeof(T) == typeof(short)
        || typeof(T) == typeof(byte) || typeof(T) == typeof(sbyte) || typeof(T) == typeof(uint) || typeof(T) == typeof(ulong)
        || typeof(T) == typeof(ushort) || typeof(T) == typeof(BigInteger) || typeof(T) == typeof(Int128) || typeof(T) == typeof(UInt128)
        || typeof(T) == typeof(nint) || typeof(T) == typeof(nuint) || typeof(T) == typeof(char);

    internal static readonly bool IsIeee = typeof(T) == typeof(double) || typeof(T) == typeof(float) || typeof(T) == typeof(Half);

    internal static T From(Rational value)
    {
        RequireFractions();
        return IsIeee ? T.CreateChecked(value.ToDouble()) : T.CreateChecked(value);
    }

    internal static Rational Exact(T value)
    {
        Require(value);
        return Rational.CreateChecked(value);
    }

    internal static void RequireFractions()
    {
        if (Integral)
        {
            throw new NotSupportedException($"Colour components need a number type with fractions, not {typeof(T).Name}.");
        }
    }

    internal static void Require(T value)
    {
        RequireFractions();
        if (!T.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), "A colour component must be a finite number.");
        }
    }

    internal static void Require(T a, T b, T c)
    {
        Require(a);
        Require(b);
        Require(c);
    }

    internal static void RequireUnit(T value, string name)
    {
        Require(value);
        if (value < T.Zero || value > T.One)
        {
            throw new ArgumentOutOfRangeException(name, $"{name} = {value} lies outside [0, 1]; clip or reduce the chroma first.");
        }
    }

    // value^exponent for value >= 0
    internal static T Pow(T value, Rational exponent, int digits)
        => IsIeee
            ? T.CreateChecked(Math.Pow(double.CreateChecked(value), exponent.ToDouble()))
            : From(ColorDigits.Trim(RationalMath.Pow(Exact(value), exponent, ColorDigits.Work(digits)), digits));

    internal static T Cbrt(T value, int digits)
        => IsIeee
            ? T.CreateChecked(Math.Cbrt(double.CreateChecked(value)))
            : From(ColorDigits.Trim(RationalMath.Root(Exact(value), 3, ColorDigits.Work(digits)), digits));

    internal static T Sqrt(T value, int digits)
        => IsIeee
            ? T.CreateChecked(Math.Sqrt(double.CreateChecked(value)))
            : From(ColorDigits.Trim(RationalMath.Sqrt(Exact(value), ColorDigits.Work(digits)), digits));

    internal static T Exp(T value, int digits)
        => IsIeee
            ? T.CreateChecked(Math.Exp(double.CreateChecked(value)))
            : From(ColorDigits.Trim(RationalMath.Exp(Exact(value), ColorDigits.Work(digits)), digits));

    internal static T CosDegrees(T degrees, int digits) => IsIeee
        ? T.CreateChecked(Math.Cos(double.CreateChecked(degrees) * (Math.PI / 180)))
        : From(ColorDigits.CosDegrees(Exact(degrees), digits));

    internal static T SinDegrees(T degrees, int digits) => IsIeee
        ? T.CreateChecked(Math.Sin(double.CreateChecked(degrees) * (Math.PI / 180)))
        : From(ColorDigits.CosDegrees(Exact(degrees) - 90, digits));

    // the angle of (x, y) in [0, 360); (0, 0) gives 0
    internal static T AngleDegrees(T y, T x, int digits)
    {
        if (x == T.Zero && y == T.Zero)
        {
            return T.Zero;
        }

        if (IsIeee)
        {
            var d = Math.Atan2(double.CreateChecked(y), double.CreateChecked(x)) * (180 / Math.PI);
            return T.CreateChecked(d < 0 ? d + 360 : d);
        }

        return From(ColorDigits.AngleDegrees(Exact(y), Exact(x), digits));
    }

    // chroma that only comes from rounding: exact types have none
    internal static bool IsGrey(T a, T b)
        => IsIeee
            ? Math.Abs(double.CreateChecked(a)) < 1e-9 * Scale && Math.Abs(double.CreateChecked(b)) < 1e-9 * Scale
            : a == T.Zero && b == T.Zero;

    private static double Scale => typeof(T) == typeof(double) ? 1 : 1e5;

    internal static T Mod(T value, T modulus)
    {
        var r = value % modulus;
        return r < T.Zero ? r + modulus : r;
    }
}

// Digit handling of the rounded (non-IEEE) path.
internal static class ColorDigits
{
    internal const int Max = 1000;

    internal static void Check(int digits)
    {
        if (digits < 1 || digits > Max)
        {
            throw new ArgumentOutOfRangeException(nameof(digits), digits, $"Digits must be between 1 and {Max}.");
        }
    }

    internal static int Work(int digits)
    {
        Check(digits);
        return digits + 10;
    }

    internal static Rational Trim(Rational value, int digits) => RationalMath.Round(value, digits + 5);

    internal static Rational CosDegrees(Rational degrees, int digits)
    {
        Check(digits);
        var d = degrees % 360;
        if (d < 0)
        {
            d += 360;
        }

        // the only angles in whole multiples of 60 and 90 degrees with a rational cosine
        if (d == 0)
        {
            return 1;
        }

        if (d == 60 || d == 300)
        {
            return new Rational(1, 2);
        }

        if (d == 90 || d == 270)
        {
            return 0;
        }

        if (d == 120 || d == 240)
        {
            return new Rational(-1, 2);
        }

        if (d == 180)
        {
            return -1;
        }

        return Trim(RationalMath.Cos(d * RationalMath.Pi(Work(digits) + 3) / 180, Work(digits)), digits);
    }

    internal static Rational AngleDegrees(Rational y, Rational x, int digits)
    {
        Check(digits);
        if (y == 0)
        {
            return x >= 0 ? 0 : 180;
        }

        if (x == 0)
        {
            return y > 0 ? 90 : 270;
        }

        var w = Work(digits);
        var d = RationalMath.Atan2(y, x, w + 3) * 180 / RationalMath.Pi(w + 3);
        if (d < 0)
        {
            d += 360;
        }

        return Trim(d, digits);
    }
}
