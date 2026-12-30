namespace AxiomSharp.Antennas;

public sealed partial record LinearArray
{
    /// <summary>The largest number of decimals of <see cref="Directivity(Antenna, int)"/>.</summary>
    public const int MaxElementDigits = 30;

    /// <summary>
    /// The directivity of the array of isotropic sources,
    /// $$D = \frac{(\sum w_n)^2}{\sum_{m,n} w_m w_n \cos 2\pi(p_m - p_n)\,\operatorname{sinc}(2\pi (z_m - z_n))},$$
    /// $\operatorname{sinc} x = \sin x/x$, for amplitudes $w_n \ge 0$ and a beam steered with <see cref="SteeredTo"/> (or not
    /// at all), so that all sources add in phase in the direction of the maximum.
    /// </summary>
    /// <exception cref="InvalidOperationException">Other phases or a negative amplitude: use <see cref="Directivity(int)"/>.</exception>
    public Expression Directivity()
    {
        if (_steering is null || !NonNegative())
        {
            throw new InvalidOperationException("The closed form needs amplitudes >= 0 and a steered beam; use Directivity(digits).");
        }

        Expression sum = N(0), power = N(0);
        // pairs of equal distance and equal phase difference share one term
        var pairs = new List<(Expression Distance, Expression Turn, Expression Weight)>();
        for (int m = 0; m < Count; m++)
        {
            sum += Weights[m];
            power += Weights[m] * Weights[m];
            for (int n = 0; n < m; n++)
            {
                var distance = (Positions[m] - Positions[n]).Tidy();
                var turn = (Phases[m] - Phases[n]).Tidy();
                var weight = 2 * Weights[m] * Weights[n];
                int at = pairs.FindIndex(p => p.Distance.Equals(distance) && p.Turn.Equals(turn));
                if (at < 0)
                {
                    pairs.Add((distance, turn, weight));
                }
                else
                {
                    pairs[at] = (distance, turn, pairs[at].Weight + weight);
                }
            }
        }

        power = power.Tidy();
        foreach (var (distance, turn, weight) in pairs)
        {
            var x = (2 * Fn.Pi * distance).Tidy();
            var sinc = distance.Equals(N(0)) ? N(1) : Fn.Sin(x) / x;
            power += (weight * Fn.Cos(2 * Fn.Pi * turn)).Tidy() * sinc;
        }

        return (sum * sum / power).Tidy();
    }

    // amplitudes with letters are taken as non-negative only if they are numbers that can be checked
    private bool NonNegative() => Weights.All(x => x.GetVariables().Count == 0
        && !x.Evaluate(EvaluationContext.Empty.WithDigits(30)).IsNegative);

    private (Rational[] Z, Rational[] W, Rational[] P) Values(int w)
    {
        var context = EvaluationContext.Empty.WithDigits(w);
        Rational[] Of(ImmutableArray<Expression> list) => [.. list.Select(e => e.Evaluate(context))];
        var z = Of(Positions);
        CheckAperture(z.Max() - z.Min());
        return (z, Of(Weights), Of(Phases));
    }

    private static Rational PowerAt(Rational[] z, Rational[] w, Rational[] p, Rational u, int digits)
    {
        var two = 2 * RationalMath.Pi(digits + 6);
        Rational re = Rational.Zero, im = Rational.Zero;
        for (int n = 0; n < z.Length; n++)
        {
            var angle = RationalMath.Round(two * ((z[n] * u) + p[n]), digits + 3);
            re += w[n] * RationalMath.Cos(angle, digits);
            im += w[n] * RationalMath.Sin(angle, digits);
        }

        return RationalMath.Round((re * re) + (im * im), digits);
    }

    // largest value over -1 <= u <= 1: samples, then ternary search around the best one (numerical, not a proof)
    private static Rational Maximum(Func<Rational, int, Rational> f, int samples, int digits)
    {
        int best = 0;
        var bestValue = Rational.Zero;
        for (int i = 0; i <= samples; i++)
        {
            var value = f(new Rational((2 * i) - samples, samples), 10);
            if (value > bestValue)
            {
                (best, bestValue) = (i, value);
            }
        }

        var low = new Rational((2 * Math.Max(0, best - 1)) - samples, samples);
        var high = new Rational((2 * Math.Min(samples, best + 1)) - samples, samples);
        var width = new Rational(1, System.Numerics.BigInteger.Pow(10, (digits / 2) + 3));
        while (high - low > width)
        {
            var third = (high - low) / 3;
            var m1 = RationalMath.Round(low + third, digits);
            var m2 = RationalMath.Round(high - third, digits);
            (low, high) = f(m1, digits) < f(m2, digits) ? (m1, high) : (low, m2);
        }

        var result = f((low + high) / 2, digits);
        foreach (var candidate in new[] { low, high, new Rational((2 * best) - samples, samples) })
        {
            var value = f(candidate, digits);
            result = value > result ? value : result;
        }

        return result;
    }

    private static int Samples(Rational[] z) => 32 + (16 * (int)Rational.Ceiling(z.Max() - z.Min()).Numerator);

    /// <summary>
    /// The directivity of the isotropic array to <paramref name="digits"/> decimals. For amplitudes $\ge 0$ and a steered
    /// beam the maximum is $(\sum w_n)^2$; otherwise it is found by a numerical search over $\cos\theta$.
    /// </summary>
    public Rational Directivity(int digits)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(digits);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, Antenna.MaxDigits);
        int w = digits + 20;
        var (z, a, p) = Values(w);
        var pi = RationalMath.Pi(w + 8);
        Rational power = Rational.Zero;
        for (int m = 0; m < Count; m++)
        {
            power += a[m] * a[m];
            for (int n = 0; n < m; n++)
            {
                var x = RationalMath.Round(2 * pi * (z[m] - z[n]), w + 4);
                var sinc = x.IsZero ? Rational.One : RationalMath.Sin(x, w) / x;
                var cos = RationalMath.Cos(RationalMath.Round(2 * pi * (p[m] - p[n]), w + 4), w);
                power += RationalMath.Round(2 * a[m] * a[n] * cos * sinc, w);
            }
        }

        if (RationalMath.Round(power, digits + 10).IsZero)
        {
            throw new InvalidOperationException("The array radiates nothing.");
        }

        Rational top;
        if (_steering is not null && a.All(x => !x.IsNegative))
        {
            var sum = a.Aggregate(Rational.Zero, (s, x) => s + x);
            top = sum * sum;
        }
        else
        {
            top = Maximum((u, d) => PowerAt(z, a, p, u, d), Samples(z), w);
        }

        return RationalMath.Round(top / power, digits);
    }

    /// <summary>
    /// The directivity with an element of pattern multiplication, $D = 2 U_{max}/\int_{-1}^{1} U\,du$ with
    /// $U(u) = F^2(u)\,|AF(u)|^2$, to <paramref name="digits"/> $\le 30$ decimals: maximum by numerical search, integral by
    /// <see cref="ImproperIntegrals.Quadrature"/>.
    /// </summary>
    public Rational Directivity(Antenna element, int digits)
    {
        CheckElement(element);
        ArgumentOutOfRangeException.ThrowIfNegative(digits);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, MaxElementDigits);
        int w = digits + 10;
        var (z, a, p) = Values(w + 6);
        var u = Expression.Variable("u");
        Expression re = N(0), im = N(0);
        for (int n = 0; n < Count; n++)
        {
            var angle = (2 * Fn.Pi * ((Expression.Constant(z[n]) * u) + Expression.Constant(p[n]))).Tidy();
            re += Expression.Constant(a[n]) * Fn.Cos(angle);
            im += Expression.Constant(a[n]) * Fn.Sin(angle);
        }

        var square = element.SquaredPattern(u);
        var integrand = (square * ((re * re) + (im * im))).Tidy();
        var integral = ImproperIntegrals.Quadrature(integrand, u, -1, 1, w);
        var top = Maximum((x, d) => RationalMath.Round(element.SquaredPatternAt(x, d) * PowerAt(z, a, p, x, d), d), Samples(z), w);
        return RationalMath.Round(2 * top / integral, digits);
    }
}
