namespace AxiomSharp.Earth;

// numeric helpers: every intermediate value is rounded to the working precision, so that the fractions stay small
internal static class EarthMath
{
    public const int MaxDigits = 100;
    private const int Guard = 25;

    public static int Work(int digits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, MaxDigits);
        return digits + Guard;
    }

    public static Rational Number(Expression value, int work, string name)
    {
        if (value.GetVariables().Count > 0)
        {
            throw new NotSupportedException($"The {name} {value} has letters: this computation needs numbers.");
        }

        return RationalMath.Round(value.Evaluate(work), work);
    }

    public static bool IsNumber(Expression value) => value.GetVariables().Count == 0;

    // zero to within the rounding of the working precision
    public static bool Negligible(Rational value, int work) => Rational.Abs(value) < Tiny(work - 8);

    public static Rational Tiny(int decimals) => new(BigInteger.One, BigInteger.Pow(10, decimals));

    // how far beyond the edge of a map a place may lie because its coordinates were rounded: micrometres on the earth
    public static Rational Edge { get; } = Tiny(12);

    public static Expression Constant(Rational value) => Expression.Constant(value);

    // a rounded result, marked: it is printed as decimals and never taken for an exact number
    public static Expression Rounded(Rational value, int digits) => ConstantExpression.Approximately(RationalMath.Round(value, digits), digits);

    // a computed latitude, rounded; rounding must not carry it beyond a pole
    public static Expression Latitude(Rational latitude, int digits, int work)
    {
        var rounded = RationalMath.Round(latitude, digits);
        var half = RationalMath.Pi(work) / 2;
        return Rational.Abs(rounded) > half || Negligible(Rational.Abs(latitude) - half, work)
            ? latitude.Sign < 0 ? -Expression.Pi / 2 : Expression.Pi / 2
            : ConstantExpression.Approximately(rounded, digits);
    }

    // the angle in (-pi, pi]
    public static Rational Wrap(Rational angle, int work)
    {
        var pi = RationalMath.Pi(work);
        var turn = 2 * pi;
        var turns = Floor((angle + pi) / turn);
        var wrapped = angle - turns * turn;
        return Negligible(wrapped + pi, work) ? pi : wrapped;
    }

    public static BigInteger Floor(Rational value)
    {
        var q = BigInteger.DivRem(value.Numerator, value.Denominator, out var r);
        return r < 0 ? q - 1 : q;
    }

    // a computed longitude from (-pi, pi], rounded; the date line is +pi, and rounding must not carry a value beyond it,
    // where it would come back as "the rounded number minus a whole turn"
    public static Expression Longitude(Rational longitude, int decimals, int work, Expression rounded)
    {
        var pi = RationalMath.Pi(work);
        var size = Rational.Abs(longitude);
        if (pi - size < Tiny(decimals + 3))
        {
            return Expression.Pi;
        }

        if (Rational.Abs(rounded.Evaluate(work)) <= pi)
        {
            return rounded;
        }

        var inward = new Rational(Floor(size / Tiny(decimals))) * Tiny(decimals);
        return ConstantExpression.Approximately(longitude.Sign < 0 ? -inward : inward, decimals);
    }

    // the angle in (-pi, pi] as an expression: whole turns are subtracted symbolically
    public static Expression Normalize(Expression angle)
    {
        if (!IsNumber(angle))
        {
            return angle.Simplify();
        }

        const int Work = 60;
        var pi = RationalMath.Pi(Work);
        var x = angle.Evaluate(Work);
        var turns = Floor((x + pi) / (2 * pi));
        if (Negligible(x + pi - 2 * pi * turns, Work))
        {
            turns--;
        }

        return turns.IsZero ? angle.Simplify() : (angle - 2 * Constant(new Rational(turns)) * Expression.Pi).Simplify();
    }

    public static (Rational Sin, Rational Cos) SinCos(Rational x, int work) => RationalMath.SinCos(x, work);

    public static Rational Atan2(Rational y, Rational x, int work) => RationalMath.Atan2(y, x, work);

    public static Rational Sqrt(Rational x, int work) => x.Sign <= 0 ? Rational.Zero : RationalMath.Round(RationalMath.Sqrt(x, work), work);

    public static Rational Hypot(Rational x, Rational y, int work) => Sqrt(x * x + y * y, work);

    public static Rational R(Rational x, int work) => RationalMath.Round(x, work);

    public static Rational Atanh(Rational x, int work) => R(RationalMath.Ln((1 + x) / (1 - x), work) / 2, work);
}

// The integral from 0 to sigma of an even function of period pi, from its cosine series. The coefficients come from the
// trapezoidal rule, which converges geometrically for the analytic integrands here (ratio q per term).
internal sealed class PeriodicIntegral
{
    private readonly Rational[] _a;
    private readonly int _work;

    public PeriodicIntegral(Func<Rational, Rational> ofSinSquared, double ratio, int work)
    {
        _work = work;
        int terms = ratio <= 0 ? 1 : (int)Math.Ceiling(work * Math.Log(10) / -Math.Log(ratio)) + 2;
        int n = 2 * terms;
        var pi = RationalMath.Pi(work);
        var cos = new Rational[n];
        for (int j = 0; j < n; j++)
        {
            cos[j] = EarthMath.R(RationalMath.Cos(2 * pi * j / n, work), work);
        }

        var g = new Rational[n];
        for (int j = 0; j < n; j++)
        {
            g[j] = ofSinSquared(EarthMath.R((1 - cos[j]) / 2, work));
        }

        _a = new Rational[terms];
        for (int m = 0; m < terms; m++)
        {
            var sum = Rational.Zero;
            for (int j = 0; j < n; j++)
            {
                sum += g[j] * cos[(int)((long)m * j % n)];
            }

            _a[m] = EarthMath.R((m == 0 ? 1 : 2) * sum / n, work);
        }
    }

    // the mean value of the integrand: the integral grows by pi times it per half turn
    public Rational Mean => _a[0];

    public Rational At(Rational sigma)
    {
        var (s2, c2) = EarthMath.SinCos(2 * sigma, _work);
        var previous = Rational.Zero;
        var current = s2;
        var sum = _a[0] * sigma;
        for (int m = 1; m < _a.Length; m++)
        {
            sum += _a[m] * current / (2 * m);
            (previous, current) = (current, EarthMath.R(2 * c2 * current - previous, _work));
        }

        return EarthMath.R(sum, _work);
    }

    // the decay ratio of the coefficients of functions of sqrt(1 + k2 sin^2)
    public static double Ratio(double k2)
    {
        var w = Math.Sqrt(1 + k2);
        return Math.Abs((w - 1) / (w + 1));
    }
}

internal static class RationalSigns
{
    extension(Rational value)
    {
        public int Sign => value.Numerator.Sign;
    }
}
