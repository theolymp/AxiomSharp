namespace AxiomSharp.Physics;

// sum of P_i(t) exp(-a_i t) with rational approximations of the coefficients: zeros by Rolle's theorem. exp(a_1 t) times the
// sum is monotone between the zeros of its derivative, which has one power of t or one term less, and so on recursively.
internal sealed class ExponentialPolynomial
{
    private const int Digits = 100;
    private static readonly Rational Unit = new Rational(BigInteger.Pow(10, 110));
    private static readonly Rational Tiny = new Rational(1, BigInteger.Pow(10, 60));
    private static readonly Rational Width = new Rational(1, BigInteger.Pow(10, 30));

    private readonly List<(Rational Rate, Rational[] Poly)> _terms;

    public ExponentialPolynomial(IEnumerable<(Rational Rate, Rational[] Poly)> terms)
        => _terms = [.. terms.GroupBy(t => t.Rate).Select(g => (g.Key, Trim(g.Select(t => t.Poly).Aggregate(Add))))
            .Where(t => t.Item2.Length > 0).OrderBy(t => t.Key)];

    public bool IsZero => _terms.Count == 0;

    // the limit at infinity: the constant term of rate zero
    public Rational Limit => _terms.Count > 0 && _terms[0].Rate.IsZero ? _terms[0].Poly[0] : Rational.Zero;

    public ExponentialPolynomial Derivative() => new(_terms.Select(t => (t.Rate, Differentiate(t.Poly, t.Rate))));

    public Rational Value(Rational t) => Sum(t, Rational.Zero);

    // zeros with a change of sign on (0, infinity), each as an interval of half width about 1e-30 relative to the zero
    public List<(Rational Middle, Rational HalfWidth, int SignBefore)> SignChanges()
    {
        var result = new List<(Rational, Rational, int)>();
        if (IsZero)
        {
            return result;
        }

        var least = _terms[0].Rate;
        var shifted = new ExponentialPolynomial(_terms.Select(t => (t.Rate - least, t.Poly)));
        var derivative = shifted.Derivative();
        if (derivative.IsZero)
        {
            return result;
        }

        List<Rational> points = [Rational.Zero, .. derivative.SignChanges().Select(c => c.Middle)];
        var atInfinity = shifted._terms[0].Rate.IsZero ? SignOf(shifted._terms[0].Poly[^1]) : 0;
        for (var i = 0; i < points.Count; i++)
        {
            var low = points[i];
            var before = SignAt(low);
            if (before == 0)
            {
                before = SignAt(low + Width * (low + Rational.One));
            }

            Rational high;
            if (i + 1 < points.Count)
            {
                high = points[i + 1];
                if (before * SignAt(high) >= 0)
                {
                    continue;
                }
            }
            else
            {
                if (before * atInfinity >= 0)
                {
                    continue;
                }

                high = low + Rational.One;
                while (SignAt(high) == before)
                {
                    high = high * new Rational(2);
                }
            }

            while (high - low > Width * high)
            {
                var middle = Round((low + high) / new Rational(2));
                var sign = SignAt(middle);
                if (sign == 0)
                {
                    (low, high) = (middle - Width * middle / new Rational(4), middle + Width * middle / new Rational(4));
                    break;
                }

                (low, high) = sign == before ? (middle, high) : (low, middle);
            }

            result.Add(((low + high) / new Rational(2), (high - low) / new Rational(2), before));
        }

        return result;
    }

    // the sign does not change with the factor exp(a_1 t), which keeps the leading term away from underflow
    private int SignAt(Rational t)
    {
        var sum = Sum(t, _terms[0].Rate);
        return Rational.Abs(sum) < Tiny ? 0 : SignOf(sum);
    }

    private static int SignOf(Rational value) => value > Rational.Zero ? 1 : value < Rational.Zero ? -1 : 0;

    private Rational Sum(Rational t, Rational shift)
    {
        var total = Rational.Zero;
        foreach (var (rate, poly) in _terms)
        {
            var exponent = (shift - rate) * t;
            if (exponent < new Rational(-800))
            {
                continue;
            }

            var value = Rational.Zero;
            for (var i = poly.Length - 1; i >= 0; i--)
            {
                value = Round(value * t + poly[i]);
            }

            total += Round(value * RationalMath.Exp(Round(exponent), Digits));
        }

        return total;
    }

    internal static Rational Round(Rational value) => new Rational((value * Unit).Numerator / (value * Unit).Denominator) / Unit;

    private static Rational[] Add(Rational[] a, Rational[] b)
        => [.. Enumerable.Range(0, Math.Max(a.Length, b.Length)).Select(i => (i < a.Length ? a[i] : Rational.Zero) + (i < b.Length ? b[i] : Rational.Zero))];

    private static Rational[] Differentiate(Rational[] p, Rational rate)
        => [.. Enumerable.Range(0, p.Length).Select(i => Round((i + 1 < p.Length ? p[i + 1] * new Rational(i + 1) : Rational.Zero) - rate * p[i]))];

    // drop vanishing leading coefficients (cancellation leaves rounding noise)
    private static Rational[] Trim(Rational[] p)
    {
        var length = p.Length;
        while (length > 0 && Rational.Abs(p[length - 1]) < Tiny)
        {
            length--;
        }

        return p[..length];
    }
}
