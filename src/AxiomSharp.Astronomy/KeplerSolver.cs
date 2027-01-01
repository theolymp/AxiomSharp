namespace AxiomSharp.Astronomy;

// Newton's method for the two forms of Kepler's equation inside a bracket that contains the only root; a step that
// leaves the bracket is replaced by bisection, so it converges for every eccentricity.
internal static class KeplerSolver
{
    // the largest number of digits that a magnitude may add to the working precision
    private const int MagnitudeLimit = 200;

    public static Rational Number(Expression value, int digits)
    {
        if (!value.GetVariables().IsEmpty)
        {
            throw new NotSupportedException($"Kepler's equation is solved numerically and needs numbers, not {value}.");
        }

        return value is ConstantExpression { Value: var c } ? c : value.Evaluate(digits);
    }

    // extra digits for the size of the results and for the sensitivity near e = 1
    public static int Guard(Expression e, params ReadOnlySpan<Expression> sizes)
    {
        var guard = 15 + Magnitude(Rational.One / Rational.Abs(Rational.One - Number(e, 2 * MagnitudeLimit)));
        foreach (var size in sizes)
        {
            guard += 2 * Magnitude(Number(size, 20));
        }

        return guard;
    }

    private static int Magnitude(Rational value)
    {
        var digits = (Rational.Abs(value).Numerator / Rational.Abs(value).Denominator).ToString().Length;
        return digits <= MagnitudeLimit
            ? digits
            : throw new ArgumentOutOfRangeException(nameof(value), $"A number with {digits} digits is too large for Kepler's equation here.");
    }

    public static Rational Elliptic(Rational e, Rational m, int digits)
    {
        // reduce to one turn around zero
        var turn = 2 * RationalMath.Pi(digits + MagnitudeLimit);
        var turns = Nearest(m / turn);
        var reduced = RationalMath.Round(m - turns * turn, digits);
        var x = Solve(y => (y - e * RationalMath.Sin(y, digits) - reduced, Rational.One - e * RationalMath.Cos(y, digits)),
            reduced - e, reduced + e, reduced, digits);
        return x + turns * turn;
    }

    // the integer nearest to the value (the denominator of a Rational is positive)
    private static Rational Nearest(Rational value)
    {
        var numerator = 2 * value.Numerator + value.Denominator;
        var quotient = BigInteger.DivRem(numerator, 2 * value.Denominator, out var remainder);
        return new Rational(remainder.Sign < 0 ? quotient - 1 : quotient);
    }

    public static Rational Hyperbolic(Rational e, Rational m, int digits)
    {
        var size = Rational.Abs(m);
        var low = ArSinh(size / e, digits) - Rational.One / 1000;
        var high = ArSinh(size / (e - Rational.One), digits) + Rational.One / 1000;
        var x = Solve(y => (e * RationalMath.Sinh(y, digits) - y - size, e * RationalMath.Cosh(y, digits) - Rational.One),
            low, high, high, digits);
        return m.Numerator.Sign < 0 ? -x : x;
    }

    public static OrbitPoint Point(int digits, Rational nu, Rational r, Rational x, Rational y, Rational vx, Rational vy, Rational speed)
    {
        Expression Rounded(Rational value) => Expression.Constant(RationalMath.Round(value, digits));
        return new OrbitPoint(Rounded(nu), Rounded(r), Rounded(x), Rounded(y), Rounded(vx), Rounded(vy), Rounded(speed), false);
    }

    private static Rational ArSinh(Rational x, int digits)
        => RationalMath.Ln(x + RationalMath.Sqrt(x * x + Rational.One, digits), digits);

    private static Rational Solve(Func<Rational, (Rational Value, Rational Slope)> f, Rational low, Rational high, Rational start, int digits)
    {
        var tolerance = Rational.One / new Rational(BigInteger.Pow(10, digits - 5));
        var x = start;
        for (var i = 0; i < 4 * digits + 500; i++)
        {
            var (value, slope) = f(x);
            if (value.Numerator.IsZero)
            {
                return x;
            }

            if (value.Numerator.Sign > 0)
            {
                high = x;
            }
            else
            {
                low = x;
            }

            var next = slope.Numerator.Sign > 0 ? RationalMath.Round(x - value / slope, digits) : low;
            var newton = next > low && next < high;
            if (!newton)
            {
                next = RationalMath.Round((low + high) / 2, digits);
            }

            // a small Newton step or a narrow bracket: the root is within the tolerance
            if ((newton && Rational.Abs(next - x) < tolerance) || high - low < tolerance)
            {
                return next;
            }

            x = next;
        }

        throw new InvalidOperationException("Kepler's equation did not converge.");
    }
}
