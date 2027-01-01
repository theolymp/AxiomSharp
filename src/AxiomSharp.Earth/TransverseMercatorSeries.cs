namespace AxiomSharp.Earth;

// The Krueger series of the transverse Mercator projection in binary fixed point: an integer v stands for v / 2^bits.
// With the third flattening n and z = e^{2 i phi} the meridian arc has ds/dphi = a (1 - e^2) (1 + n)^3 |1 + n z|^-3, so the
// binomial series of (1 + n z)^{-3/2} gives the rectifying latitude mu as a sine series in phi. The coefficients alpha of
// mu - chi in chi and beta of mu - chi in mu are Fourier integrals over phi, taken by the trapezoidal rule.
internal readonly struct TransverseMercatorSeries
{
    private const double BitsPerDigit = 3.3219280948873622;

    private readonly int _bits;

    private TransverseMercatorSeries(int bits) => _bits = bits;

    private BigInteger One => BigInteger.One << _bits;

    // The number of terms of alpha and beta. Their term j is of the order n^j, and the map limits |eta| to 1, where
    // sin 2j(xi + i eta) grows like e^{2j}: the first dropped term is below (n e^2)^terms <= 10^-work.
    public static int Terms(double n, int work) => (int)Math.Ceiling(work / -Math.Log10(n * Math.Exp(2))) + 2;

    public static (Rational[] Alpha, Rational[] Beta, Rational Radius) Coefficients(Rational a, Ellipsoid ellipsoid, int work)
    {
        var n = ellipsoid.ThirdFlattening;
        int terms = Terms(n.ToDouble(), work);

        // the term j enters the map with a factor up to e^{2.02 j} (|eta| <= 1.01): the coefficients are kept that much finer
        int fine = work + (int)Math.Ceiling(2.02 * terms / Math.Log(10));
        var fixedPoint = new TransverseMercatorSeries((int)Math.Ceiling(fine * BitsPerDigit) + 48);
        var (meridian, mean) = fixedPoint.Meridian(fixedPoint.From(n));
        var (alpha, beta) = fixedPoint.Quadrature(meridian, fixedPoint.From(ellipsoid.EccentricitySquared), terms, fine);
        var radius = a * (1 - (n * n)) * (1 - n) * fixedPoint.To(mean);
        return ([.. alpha.Select(v => EarthMath.R(fixedPoint.To(v), fine))], [.. beta.Select(v => EarthMath.R(fixedPoint.To(v), fine))],
            EarthMath.R(radius, work));
    }

    // sum c_j sin(2j z) and sum 2j c_j cos(2j z) for complex z = re + i im, by Clenshaw's recurrence
    // b_j = c_j + 2 cos(2z) b_{j+1} - b_{j+2}
    public static (Rational Re, Rational Im, Rational SlopeRe, Rational SlopeIm) Sum(Rational[] c, Rational re, Rational im, int work)
    {
        if (c.Length == 0)
        {
            return (Rational.Zero, Rational.Zero, Rational.Zero, Rational.Zero);
        }

        // a rounding error made at the term j grows like e^{2j |im|} on the way down: guard bits for the largest j
        int guard = (int)Rational.Ceiling(3 * Rational.Abs(im) * c.Length).Numerator + 16; // 3 > 2 / ln 2
        var fixedPoint = new TransverseMercatorSeries((int)Math.Ceiling(work * BitsPerDigit) + guard);
        int digits = work + (int)Math.Ceiling(guard / BitsPerDigit);
        var (s, cos) = EarthMath.SinCos(2 * re, digits);
        var exp = RationalMath.Exp(EarthMath.R(2 * im, digits), digits);
        var (sinX, cosX, grow) = (fixedPoint.From(s), fixedPoint.From(cos), fixedPoint.From(exp));
        var decay = (BigInteger.One << (2 * fixedPoint._bits)) / grow;
        var (cosh, sinh) = ((grow + decay) / 2, (grow - decay) / 2);
        var (cosRe, cosIm) = (fixedPoint.Mul(cosX, cosh), -fixedPoint.Mul(sinX, sinh));
        var (sinRe, sinIm) = (fixedPoint.Mul(sinX, cosh), fixedPoint.Mul(cosX, sinh));

        var coefficients = new BigInteger[c.Length];
        var slopes = new BigInteger[c.Length];
        for (int j = 0; j < c.Length; j++)
        {
            coefficients[j] = fixedPoint.From(c[j]);
            slopes[j] = 2 * (j + 1) * coefficients[j];
        }

        var (b1Re, b1Im, _, _) = fixedPoint.Clenshaw(coefficients, cosRe, cosIm);
        var (d1Re, d1Im, d2Re, d2Im) = fixedPoint.Clenshaw(slopes, cosRe, cosIm);
        Rational Out(BigInteger value) => EarthMath.R(fixedPoint.To(value), work);
        return (Out(fixedPoint.Mul(b1Re, sinRe) - fixedPoint.Mul(b1Im, sinIm)),
            Out(fixedPoint.Mul(b1Re, sinIm) + fixedPoint.Mul(b1Im, sinRe)),
            Out(fixedPoint.Mul(d1Re, cosRe) - fixedPoint.Mul(d1Im, cosIm) - d2Re),
            Out(fixedPoint.Mul(d1Re, cosIm) + fixedPoint.Mul(d1Im, cosRe) - d2Im));
    }

    private (BigInteger B1Re, BigInteger B1Im, BigInteger B2Re, BigInteger B2Im) Clenshaw(BigInteger[] c, BigInteger cosRe, BigInteger cosIm)
    {
        BigInteger b1Re = default, b1Im = default, b2Re = default, b2Im = default;
        for (int j = c.Length - 1; j >= 0; j--)
        {
            var re = c[j] + (2 * (Mul(cosRe, b1Re) - Mul(cosIm, b1Im))) - b2Re;
            var im = (2 * (Mul(cosRe, b1Im) + Mul(cosIm, b1Re))) - b2Im;
            (b2Re, b2Im, b1Re, b1Im) = (b1Re, b1Im, re, im);
        }

        return (b1Re, b1Im, b2Re, b2Im);
    }

    // mu = phi + sum m_k sin 2k phi with m_k = c_k / (k c_0), c_k = sum_p t_{p+k} t_p and t_p = binom(-3/2, p) n^p;
    // also c_0, the mean of |1 + n z|^-3. The terms below one unit of the last place are dropped.
    private (BigInteger[] Coefficients, BigInteger Mean) Meridian(BigInteger n)
    {
        var t = new List<BigInteger>();
        for (var term = One; !term.IsZero; term = -Mul(term, n) * ((2 * t.Count) + 1) / (2 * t.Count))
        {
            t.Add(term);
        }

        var c = new BigInteger[t.Count];
        for (int k = 0; k < t.Count; k++)
        {
            for (int p = 0; p + k < t.Count; p++)
            {
                c[k] += Mul(t[p + k], t[p]);
            }
        }

        var m = new BigInteger[t.Count - 1];
        for (int k = 1; k < t.Count; k++)
        {
            m[k - 1] = (c[k] << _bits) / (k * c[0]);
        }

        return (m, c[0]);
    }

    // alpha_j and beta_j = 4/pi times the integral over [0, pi/2] of (mu - chi) sin(2j x) dx with x = chi and x = mu, by the
    // trapezoidal rule with count points per period pi; it adds the harmonics count, 2 count, ... of the integrand to its mean.
    // The integrand is analytic in z = e^{2i phi} up to its singularities at z = -n and -1/n. On the circle |z| = 1/(2n)
    // the shift chi - phi stays bounded by about 1/2, so sin(2j chi) is at most about (2n)^-j e^j there and the error of
    // the coefficient j is about (2n)^{count - j} e^j. With count = 5 terms / 2 + 8 this, times the factor e^{2.02 j} of the
    // map, stays below the truncation error (n e^2)^terms of the series for j <= terms and f <= 1/100.
    private (BigInteger[] Alpha, BigInteger[] Beta) Quadrature(BigInteger[] meridian, BigInteger e2, int terms, int digits)
    {
        int count = (((5 * terms) + 17) / 2) & ~1; // even: pi/2 is a node, where the integrand vanishes
        var slopes = new BigInteger[meridian.Length];
        for (int k = 0; k < slopes.Length; k++)
        {
            slopes[k] = 2 * (k + 1) * meridian[k];
        }

        var one = One;
        digits += 20;
        var (stepSin, stepCos) = EarthMath.SinCos(EarthMath.R(RationalMath.Pi(digits) / count, digits), digits);
        var (ds, dc) = (From(stepSin), From(stepCos));
        var (s, c) = (BigInteger.Zero, one);
        var alpha = new BigInteger[terms];
        var beta = new BigInteger[terms];
        for (int node = 1; node < count / 2; node++)
        {
            (s, c) = (Mul(s, dc) + Mul(c, ds), Mul(c, dc) - Mul(s, ds));

            // x = e atanh(e sin phi), a series in e^2 alone, without a square root
            var x = BigInteger.Zero;
            var q = Mul(e2, Mul(s, s));
            var power = Mul(e2, s);
            for (int k = 1; !power.IsZero; k += 2, power = Mul(power, q))
            {
                x += power / k;
            }

            // tan chi = sinh(gd^-1 phi - x) = (sin phi cosh x - sinh x) / cos phi
            var (sinh, cosh) = Taylor(x, alternate: false);
            var tangent = Mul(s, cosh) - sinh;
            var h = RationalMath.IntegerSqrt((tangent * tangent) + (c * c));
            var (sinChi, cosChi) = ((tangent << _bits) / h, (c << _bits) / h);

            // chi - phi is small: its tangent and the arctan series
            var ratio = ((Mul(sinChi, c) - Mul(cosChi, s)) << _bits) / (Mul(cosChi, c) + Mul(sinChi, s));
            var chiShift = BigInteger.Zero;
            var square = -Mul(ratio, ratio);
            power = ratio;
            for (int k = 1; !power.IsZero; k += 2, power = Mul(power, square))
            {
                chiShift += power / k;
            }

            var (sin2, cos2) = (2 * Mul(s, c), Mul(c, c) - Mul(s, s));
            var (b1, _, _, _) = Clenshaw(meridian, cos2, default);
            var muShift = Mul(b1, sin2);
            var (d1, _, d2, _) = Clenshaw(slopes, cos2, default);
            var muRate = one + Mul(d1, cos2) - d2;
            var difference = muShift - chiShift;
            var chiRate = ((one - e2) << _bits) / Mul(one - Mul(e2, Mul(s, s)), h);
            Accumulate(alpha, 2 * Mul(sinChi, cosChi), Mul(cosChi, cosChi) - Mul(sinChi, sinChi), Mul(difference, chiRate));

            var (sinShift, cosShift) = Taylor(2 * muShift, alternate: true);
            Accumulate(beta, Mul(sin2, cosShift) + Mul(cos2, sinShift), Mul(cos2, cosShift) - Mul(sin2, sinShift), Mul(difference, muRate));
        }

        for (int j = 0; j < terms; j++)
        {
            alpha[j] = 4 * alpha[j] / count;
            beta[j] = 4 * beta[j] / count;
        }

        return (alpha, beta);
    }

    // sums_j += weight sin(j y)
    private void Accumulate(BigInteger[] sums, BigInteger sin, BigInteger cos, BigInteger weight)
    {
        var (previous, current) = (BigInteger.Zero, sin);
        for (int j = 0; j < sums.Length; j++)
        {
            sums[j] += Mul(weight, current);
            (previous, current) = (current, (2 * Mul(cos, current)) - previous);
        }
    }

    // sinh and cosh of x, or sin and cos if the terms alternate; |x| < 1
    private (BigInteger Odd, BigInteger Even) Taylor(BigInteger x, bool alternate)
    {
        var (odd, even) = (BigInteger.Zero, BigInteger.Zero);
        var term = One;
        for (int k = 0; !term.IsZero; k++, term = Mul(term, x) / k)
        {
            var signed = alternate && (k & 2) != 0 ? -term : term;
            if ((k & 1) == 0)
            {
                even += signed;
            }
            else
            {
                odd += signed;
            }
        }

        return (odd, even);
    }

    private BigInteger From(Rational value) => (value.Numerator << _bits) / value.Denominator;

    private Rational To(BigInteger value) => new(value, One);

    // truncated toward zero: a plain shift would keep a negative term at -1 for ever
    private BigInteger Mul(BigInteger x, BigInteger y)
    {
        var product = x * y;
        return product.Sign >= 0 ? product >> _bits : -(-product >> _bits);
    }
}
