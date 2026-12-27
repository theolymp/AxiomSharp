using System.Numerics;
#nullable enable

using CQ = AxiomSharp.Core.NumberSystems.ComplexOf<AxiomSharp.Core.NumberSystems.Rational>;
using PC = AxiomSharp.AdvancedFunctions.PreciseComplex;
using PM = AxiomSharp.AdvancedFunctions.PreciseComplexMath;

namespace AxiomSharp.AdvancedFunctions;

public static partial class RationalSpecialFunctions
{
    #region Elliptic integrals of complex modulus and amplitude

    /// <summary>Largest $|k|$, $|n|$ and $|\operatorname{Re}\varphi|$ of the elliptic integrals of complex arguments.</summary>
    private const int MaxEllipticArgument = 1000;

    /// <summary>
    /// Complete elliptic integral of the first kind $K(k) = R_F(0, 1-k^2, 1)$ for a complex modulus $k$ (not the parameter
    /// $m = k^2$). Branch cuts: $k^2 \in [1, \infty)$, that is $k \in (-\infty,-1] \cup [1,\infty)$; on a cut the principal
    /// root $\sqrt{1-k^2} = +i\sqrt{k^2-1}$ is taken, which is the limit from $\operatorname{Im} k^2 \lt 0$ (from
    /// $\operatorname{Im} k \lt 0$ for $k \gt 1$). Real and imaginary part have an absolute error below $10^{-d}$,
    /// $d$ = <paramref name="digits"/> $\le 1000$, $|k| \le 1000$. Example: <c>EllipticK(2, 40)</c> has the imaginary
    /// part $-K(\sqrt3/2)/2$.
    /// </summary>
    /// <exception cref="ArgumentException">$k = \pm1$ (the integral diverges).</exception>
    /// <exception cref="NotSupportedException">A limit is exceeded, or the accuracy cannot be reached.</exception>
    public static CQ EllipticK(CQ k, int digits = RationalMath.DefaultDigits)
    {
        var m = SquaredModulus(k);
        if (m == PC.One)
        {
            throw new ArgumentException("K(k) diverges at k = ±1.", nameof(k));
        }

        return Certify(digits, w => CarlsonF(PC.Zero, PC.One - m, PC.One, w));
    }

    /// <summary>
    /// Complete elliptic integral of the second kind $E(k) = R_F(0,1-k^2,1) - \frac{k^2}{3}R_D(0,1-k^2,1)$ for a complex modulus
    /// $k$; $E(\pm1) = 1$. Branch cuts, values on the cuts, accuracy and limits as for <see cref="EllipticK(CQ, int)"/>.
    /// </summary>
    public static CQ EllipticE(CQ k, int digits = RationalMath.DefaultDigits)
    {
        var m = SquaredModulus(k);
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        if (m == PC.One)
        {
            return CQ.One;
        }

        return Certify(digits, w => CarlsonF(PC.Zero, PC.One - m, PC.One, w) - m * CarlsonD(PC.Zero, PC.One - m, PC.One, w) / 3);
    }

    /// <summary>
    /// Incomplete elliptic integral of the first kind $F(\varphi,k) = \int_0^{\sin\varphi} \dfrac{dx}{\sqrt{1-x^2}\sqrt{1-k^2x^2}}$
    /// for complex $\varphi$ and $k$: with $s = \sin\varphi$ and $|\operatorname{Re}\varphi| \le \frac\pi2$,
    /// $F = s\,R_F(1-s^2, 1-k^2s^2, 1)$ (principal roots along the straight path from $0$ to $s$), and
    /// $F(\varphi + n\pi, k) = F(\varphi, k) + 2n\,K(k)$. Branch cuts: the values of $\varphi$ and $k$ with
    /// $k^2\sin^2\varphi \in [1,\infty)$ (there the principal root $+i\sqrt{k^2s^2-1}$ is taken, the limit from
    /// $\operatorname{Im}(k^2s^2) \lt 0$) and, for such arguments, jumps across the strip boundaries
    /// $\operatorname{Re}\varphi = (n + \tfrac12)\pi$; the cuts of $K$ apply when $n \ne 0$. Accuracy as for
    /// <see cref="EllipticK(CQ, int)"/>; $|k| \le 1000$, $|\operatorname{Re}\varphi| \le 1000$,
    /// $|\operatorname{Im}\varphi| \le 100$.
    /// </summary>
    /// <exception cref="ArgumentException">$n \ne 0$ and $k = \pm1$.</exception>
    /// <exception cref="NotSupportedException">A limit is exceeded, or the accuracy cannot be reached.</exception>
    public static CQ EllipticF(CQ phi, CQ k, int digits = RationalMath.DefaultDigits)
    {
        var m = SquaredModulus(k);
        var p = Amplitude(phi);
        return Certify(digits, w =>
        {
            var (n, s, c2) = Reduce(p, w);
            var value = s.IsZero ? PC.Zero : s * CarlsonF(c2, PC.One - m * s * s, PC.One, w);
            if (n.IsZero)
            {
                return value;
            }

            if (m == PC.One)
            {
                throw new ArgumentException("F(phi, ±1) diverges beyond a half period.", nameof(k));
            }

            return value + 2 * (PC)new Rational(n) * CarlsonF(PC.Zero, PC.One - m, PC.One, w);
        });
    }

    /// <summary>
    /// Incomplete elliptic integral of the second kind $E(\varphi,k) = \int_0^{\sin\varphi} \sqrt{\dfrac{1-k^2x^2}{1-x^2}}\,dx$:
    /// $E = s\,R_F - \frac{k^2}{3}s^3 R_D(1-s^2, 1-k^2s^2, 1)$, $s = \sin\varphi$, for $|\operatorname{Re}\varphi| \le \frac\pi2$ and
    /// $E(\varphi+n\pi,k) = E(\varphi,k) + 2n\,E(k)$. Branch cuts, accuracy and limits as for
    /// <see cref="EllipticF(CQ, CQ, int)"/>.
    /// </summary>
    public static CQ EllipticE(CQ phi, CQ k, int digits = RationalMath.DefaultDigits)
    {
        var m = SquaredModulus(k);
        var p = Amplitude(phi);
        return Certify(digits, w =>
        {
            var (n, s, c2) = Reduce(p, w);
            var value = PC.Zero;
            if (!s.IsZero)
            {
                var d = PC.One - m * s * s;
                value = s * CarlsonF(c2, d, PC.One, w) - m * s * s * s * CarlsonD(c2, d, PC.One, w) / 3;
            }

            if (n.IsZero)
            {
                return value;
            }

            var complete = m == PC.One
                ? PC.One
                : CarlsonF(PC.Zero, PC.One - m, PC.One, w) - m * CarlsonD(PC.Zero, PC.One - m, PC.One, w) / 3;
            return value + 2 * (PC)new Rational(n) * complete;
        });
    }

    /// <summary>
    /// Incomplete elliptic integral of the third kind
    /// $\Pi(n;\varphi,k) = \int_0^{\sin\varphi} \dfrac{dx}{(1-nx^2)\sqrt{1-x^2}\sqrt{1-k^2x^2}}$ for complex $n$, $\varphi$, $k$
    /// (argument order $n, \varphi, k$), with $\Pi(n;\varphi+j\pi,k) = \Pi(n;\varphi,k) + 2j\,\Pi(n;\tfrac\pi2,k)$. The integral is
    /// computed by Taylor expansion along the straight path from $0$ to $\sin\varphi$. Branch cuts as for
    /// <see cref="EllipticF(CQ, CQ, int)"/> (on a cut of $k$ the path passes the branch point on the side of the same limit),
    /// and in addition $n\sin^2\varphi \in [1,\infty)$ (beyond a half period $n \in [1,\infty)$), where the pole lies on the path:
    /// these arguments are rejected, principal values are not computed. Accuracy and limits as for
    /// <see cref="EllipticF(CQ, CQ, int)"/>, $|n| \le 1000$.
    /// </summary>
    /// <exception cref="ArgumentException">The pole $x^2 = 1/n$ lies on the path, or the integral diverges ($k = \pm1$ beyond a half period).</exception>
    /// <exception cref="NotSupportedException">A limit is exceeded, or the accuracy cannot be reached.</exception>
    public static CQ EllipticPi(CQ n, CQ phi, CQ k, int digits = RationalMath.DefaultDigits)
    {
        var m = SquaredModulus(k);
        var nu = Parts(n);
        CheckSize(nu, MaxEllipticArgument, "n");
        var p = Amplitude(phi);
        return Certify(digits, w =>
        {
            // next to a zero of 1 - x sin^2 (x = 1, n, k^2) the integral depends on the small difference: add the digits it loses
            var (periods, s, c2) = Reduce(p, w);
            var closest = new[] { c2, PC.One - nu * s * s, PC.One - m * s * s }.Where(x => !x.IsZero).Min(x => x.Log10Magnitude);
            int work = w + (int)Math.Ceiling(Math.Max(0, -closest));
            if (work > MaxWorkingDigits)
            {
                throw new NotSupportedException("The amplitude is too close to a singularity of the integrand.");
            }

            if (work > w)
            {
                (periods, s, _) = Reduce(p, work);
            }

            var value = s.IsZero ? PC.Zero : IncompletePi(nu, m, s, s * s, work);
            if (periods.IsZero)
            {
                return value;
            }

            if (m == PC.One)
            {
                throw new ArgumentException("Pi(n; phi, ±1) diverges beyond a half period.", nameof(k));
            }

            return value + 2 * (PC)new Rational(periods) * CompletePi(nu, m, w);
        });
    }

    private static PC SquaredModulus(CQ k)
    {
        var p = Parts(k);
        CheckSize(p, MaxEllipticArgument, "k");
        return p * p;
    }

    private static PC Amplitude(CQ phi)
    {
        var p = Parts(phi);
        if (Rational.Abs(p.Re) > MaxEllipticArgument || Rational.Abs(p.Im) > 100)
        {
            throw new NotSupportedException($"|Re phi| must not exceed {MaxEllipticArgument} and |Im phi| must not exceed 100.");
        }

        return p;
    }

    // phi = n pi + psi with |Re psi| <= pi/2; returns n, s = sin psi and cos^2 psi (from cos, to keep relative accuracy near pi/2)
    private static (System.Numerics.BigInteger N, PC Sin, PC CosSquared) Reduce(PC phi, int w)
    {
        var pi = RationalMath.Pi(w + 10);
        var n = Rational.Round(phi.Re / pi).Numerator;
        var psi = new PC(phi.Re - new Rational(n) * pi, phi.Im);
        int work = w + 8;
        var sin = RationalMath.Sin(psi.Re, work);
        var cos = RationalMath.Cos(psi.Re, work);
        if (psi.Im.IsZero)
        {
            return (n, ((PC)sin).RoundRelative(work), ((PC)(cos * cos)).RoundRelative(work));
        }

        var sinh = RationalMath.Sinh(psi.Im, work);
        var cosh = RationalMath.Cosh(psi.Im, work);
        var s = new PC(sin * cosh, cos * sinh).RoundRelative(work);
        var c = new PC(cos * cosh, -(sin * sinh)).RoundRelative(work);
        return (n, s, (c * c).RoundRelative(work));
    }

    private static PC Root(PC z, int w) => PM.Pow(z, new Rational(1, 2), w);

    // Carlson's R_F(x, y, z) by duplication with principal roots; x, y, z off the negative axis (on it: limit from above), at most one 0
    private static PC CarlsonF(PC x, PC y, PC z, int w)
    {
        int places = w + 8;
        double tolerance = -(w / 6.0 + 3);
        for (int i = 0; i < 2000; i++)
        {
            PC sx = Root(x, places), sy = Root(y, places), sz = Root(z, places);
            var l = sx * (sy + sz) + sy * sz;
            x = ((x + l) / 4).RoundRelative(places);
            y = ((y + l) / 4).RoundRelative(places);
            z = ((z + l) / 4).RoundRelative(places);
            var a = (x + y + z) / 3;
            PC dx = (a - x) / a, dy = (a - y) / a, dz = (a - z) / a;
            if (dx.Log10Magnitude < tolerance && dy.Log10Magnitude < tolerance && dz.Log10Magnitude < tolerance)
            {
                var e2 = dx * dy - dz * dz;
                var e3 = dx * dy * dz;
                var series = PC.One + (e2 / 24 - (PC)new Rational(1, 10) - (PC)new Rational(3, 44) * e3) * e2 + e3 / 14;
                return (series.RoundRelative(places) / Root(a, places)).RoundRelative(places);
            }
        }

        throw new NotSupportedException("Carlson's R_F did not converge.");
    }

    // Carlson's R_D(x, y, z); x, y, z off the negative axis (on it: limit from above), at most one of x, y zero, z != 0
    private static PC CarlsonD(PC x, PC y, PC z, int w)
    {
        int places = w + 8;
        double tolerance = -(w / 6.0 + 3);
        var sum = PC.Zero;
        var factor = Rational.One;
        for (int i = 0; i < 2000; i++)
        {
            PC sx = Root(x, places), sy = Root(y, places), sz = Root(z, places);
            var l = sx * (sy + sz) + sy * sz;
            sum = (sum + (PC)factor / (sz * (z + l)).RoundRelative(places)).RoundRelative(places);
            factor /= 4;
            x = ((x + l) / 4).RoundRelative(places);
            y = ((y + l) / 4).RoundRelative(places);
            z = ((z + l) / 4).RoundRelative(places);
            var a = (x + y + 3 * z) / 5;
            PC dx = (a - x) / a, dy = (a - y) / a, dz = (a - z) / a;
            if (dx.Log10Magnitude < tolerance && dy.Log10Magnitude < tolerance && dz.Log10Magnitude < tolerance)
            {
                var ea = dx * dy;
                var eb = dz * dz;
                var ec = ea - eb;
                var ed = ea - 6 * eb;
                var ee = ed + ec + ec;
                Rational c1 = new(3, 14), c2 = new(1, 6), c3 = new(9, 22), c4 = new(3, 26), c5 = c3 / 4, c6 = c4 * 3 / 2;
                var tail = PC.One + ed * (-(PC)c1 + (PC)c5 * ed - (PC)c6 * dz * ee)
                           + dz * ((PC)c2 * ee + dz * (-(PC)c3 * ec + dz * (PC)c4 * ea));
                var last = (PC)factor * tail.RoundRelative(places) / (a * Root(a, places)).RoundRelative(places);
                return (3 * sum + last).RoundRelative(places);
            }
        }

        throw new NotSupportedException("Carlson's R_D did not converge.");
    }

    // int_0^s dx / ((1 - n x^2) sqrt((1 - x^2)(1 - m x^2))) with x = s u
    private static PC IncompletePi(PC n, PC m, PC s, PC s2, int w)
    {
        int places = w + 10;
        var q = (m * s2).RoundRelative(places);
        var p = (n * s2).RoundRelative(places);
        if (p.Im.IsZero && p.Re >= Rational.One)
        {
            throw new ArgumentException("The pole 1 - n sin^2(theta) = 0 lies on the path; principal values are not computed.", nameof(n));
        }

        // singularities u = ±1/s, ±1/(k s), ±1/(sqrt(n) s): v = u is one of them iff v r = ±1 for the root r below
        var roots = new List<PC>();
        foreach (var square in new[] { s2, q, p })
        {
            if (!square.IsZero)
            {
                var r = Root(square, places);
                roots.Add(PC.One / r);
                roots.Add(-(PC.One / r));
            }
        }

        var a = new[] { PC.One, PC.Zero, -p };
        var b = Multiply([PC.One, PC.Zero, -s2], [PC.One, PC.Zero, -q]);
        return (s * PathIntegral([PC.One], a, b, roots, w)).RoundRelative(places);
    }

    // int_0^1 dx / ((1 - n x^2) sqrt((1 - x^2)(1 - m x^2))) with x = 2v/(1 + v^2), which removes the root at x = 1
    private static PC CompletePi(PC n, PC m, int w)
    {
        int places = w + 10;
        if (n.Im.IsZero && n.Re >= Rational.One)
        {
            throw new ArgumentException("The pole 1 - n sin^2(theta) = 0 lies on the path; principal values are not computed.", nameof(n));
        }

        // (1 + v^2)^2 - 4 c v^2 = 0 at v = ±sqrt(c) ± sqrt(c - 1)
        var roots = new List<PC>();
        foreach (var c in new[] { n, m })
        {
            var r = Root(c, places);
            var t = Root(c - PC.One, places);
            roots.AddRange([r + t, r - t, t - r, -r - t]);
        }

        PC[] square = [PC.One, PC.Zero, 2, PC.Zero, PC.One];
        PC[] a = [PC.One, PC.Zero, 2 - 4 * n, PC.Zero, PC.One];
        PC[] b = [PC.One, PC.Zero, 2 - 4 * m, PC.Zero, PC.One];
        return PathIntegral([.. square.Select(c => 2 * c)], a, b, roots, w);
    }

    private static PC[] Multiply(PC[] a, PC[] b)
    {
        var product = new PC[a.Length + b.Length - 1];
        Array.Fill(product, PC.Zero);
        for (int i = 0; i < a.Length; i++)
        {
            for (int j = 0; j < b.Length; j++)
            {
                product[i + j] += a[i] * b[j];
            }
        }

        return product;
    }

    /// <summary>
    /// $\int_0^1 N(v)\,h(v)\,dv$, $h = 1/(A\sqrt B)$, $A(0) = B(0) = 1$, along the straight path, with the root continued from
    /// $\sqrt{B(0)} = 1$. $h$ satisfies $2AB\,h' = -(2A'B + AB')\,h$, which gives its Taylor coefficients at any centre; each step
    /// covers half the distance to the nearest of the <paramref name="singularities"/>. A branch point on the path is passed on
    /// the side below the path (for a path leaving $0$ to the right).
    /// </summary>
    private static PC PathIntegral(PC[] numerator, PC[] a, PC[] b, List<PC> singularities, int w)
    {
        int places = w + 10;
        var ab = Multiply(a, b);
        var q = Array.ConvertAll(ab, c => 2 * c);
        var r = new PC[ab.Length - 1];
        Array.Fill(r, PC.Zero);
        var first = Multiply(Derivative(a), b);
        var second = Multiply(a, Derivative(b));
        for (int i = 0; i < r.Length; i++)
        {
            r[i] = -((i < first.Length ? 2 * first[i] : PC.Zero) + (i < second.Length ? second[i] : PC.Zero));
        }

        // a singularity on (0, 1): go round it through a point below the segment, without enclosing another one
        var points = singularities.ConvertAll(z => z.RoundRelative(places));
        var waypoints = new List<PC> { PC.One };
        if (points.Any(z => OnSegment(z, w)))
        {
            var height = new Rational(1, 4);
            foreach (var z in points)
            {
                if (!OnSegment(z, w) && z.Im.IsNegative && z.Re.IsPositive && z.Re < Rational.One && -z.Im <= 2 * height)
                {
                    height = -z.Im / 2;
                }
            }

            waypoints.Insert(0, new PC(new Rational(1, 2), -height));
        }

        var centre = PC.Zero;
        var value = PC.One; // h at the centre
        var sum = PC.Zero;
        int steps = 0;
        foreach (var target in waypoints)
        {
            while (centre != target)
            {
                if (++steps > 4000)
                {
                    throw new NotSupportedException("The integral needs too many steps for these arguments.");
                }

                // log10 of the distance to the nearest singularity, exact enough also when it is tiny
                double radius = double.PositiveInfinity;
                foreach (var z in points)
                {
                    radius = Math.Min(radius, (z - centre).Log10Magnitude);
                }

                var rest = target - centre;
                double length = rest.Log10Magnitude;
                if (radius < -(w + 2.0))
                {
                    throw new NotSupportedException("A singularity is too close to the path of integration.");
                }

                var step = rest;
                if (length > radius + Math.Log10(0.5))
                {
                    var fraction = RationalMath.Round((Rational)0.5 * Power10(radius - length), Math.Max(3, 3 + (int)Math.Ceiling(length - radius)));
                    step = (rest * fraction).RoundRelative(places);
                }

                var (next, integral) = TaylorStep(numerator, q, r, centre, step, value, w);
                sum = (sum + integral).Round(places);
                value = next;
                centre = step == rest ? target : centre + step;
            }
        }

        return sum;
    }

    // 10^x for a negative x as a short rational
    private static Rational Power10(double x)
    {
        int e = (int)Math.Floor(x);
        var mantissa = new Rational((long)Math.Round(Math.Pow(10, x - e) * 1000), 1000);
        return e >= 0 ? mantissa * Rational.Pow(10, e) : mantissa / Rational.Pow(10, -e);
    }

    // a singularity computed to w digits counts as lying on (0, 1] if its imaginary part is zero to that accuracy
    private static bool OnSegment(PC z, int w) =>
        z.Re.IsPositive && z.Re <= Rational.One && (z.Im.IsZero || PC.Log10Abs(z.Im) < -(w + 2.0));

    private static PC[] Derivative(PC[] p)
    {
        var d = new PC[p.Length - 1];
        for (int i = 1; i < p.Length; i++)
        {
            d[i - 1] = i * p[i];
        }

        return d;
    }

    // coefficients of p(c + t)
    private static PC[] Shifted(PC[] p, PC c, int places)
    {
        var result = (PC[])p.Clone();
        for (int i = 0; i < result.Length - 1; i++)
        {
            for (int j = result.Length - 2; j >= i; j--)
            {
                result[j] = (result[j] + c * result[j + 1]).RoundRelative(places);
            }
        }

        return result;
    }

    // one step from c to c + d: returns h(c + d) and the integral of N h over the step
    private static (PC Value, PC Integral) TaylorStep(PC[] numerator, PC[] q, PC[] r, PC c, PC d, PC value, int w)
    {
        int places = w + 10;
        var qs = Shifted(q, c, places);
        var rs = Shifted(r, c, places);
        var ns = Shifted(numerator, c, places);
        var inverse = (PC.One / qs[0]).RoundRelative(places);

        // The recurrence for u_k = h_k d^k / h_0 is linear with bounded coefficients: it runs in binary fixed point, which
        // is much faster than reducing a fraction after every operation.
        int bits = (int)(places * 3.33) + 40;
        BigInteger Fixed(Rational x) => (x.Numerator << bits) / x.Denominator;
        (BigInteger Re, BigInteger Im)[] Scaled(PC[] source, bool shift)
        {
            var result = new (BigInteger, BigInteger)[source.Length];
            var factor = shift ? d * inverse : inverse;
            for (int i = 0; i < source.Length; i++)
            {
                var x = (source[i] * factor).RoundRelative(places);
                result[i] = (Fixed(x.Re), Fixed(x.Im));
                factor = (factor * d).RoundRelative(places);
            }

            return result;
        }

        var alpha = Scaled(rs, true);
        var beta = Scaled(qs, false);
        int degrees = ns.Length;
        var one = BigInteger.One << bits;
        var u = new List<(BigInteger Re, BigInteger Im)> { (one, BigInteger.Zero) };
        var sum = u[0];
        var moments = new (BigInteger Re, BigInteger Im)[degrees];
        for (int j = 0; j < degrees; j++)
        {
            moments[j] = (one / (j + 1), BigInteger.Zero);
        }

        var tolerance = BigInteger.One << (bits - (int)(places * 3.32));
        var peak = one;
        int small = 0;
        for (int k = 0; k < 40 * places + 200; k++)
        {
            BigInteger re = 0, im = 0;
            for (int j = 0; j < alpha.Length && j <= k; j++)
            {
                var (x, y) = u[k - j];
                re += alpha[j].Re * x - alpha[j].Im * y;
                im += alpha[j].Re * y + alpha[j].Im * x;
            }

            for (int j = 1; j < beta.Length && j <= k; j++)
            {
                var (x, y) = u[k + 1 - j];
                int weight = k + 1 - j;
                re -= (beta[j].Re * x - beta[j].Im * y) * weight;
                im -= (beta[j].Re * y + beta[j].Im * x) * weight;
            }

            var next = (Re: (re >> bits) / (k + 1), Im: (im >> bits) / (k + 1));
            u.Add(next);
            sum = (sum.Re + next.Re, sum.Im + next.Im);
            for (int j = 0; j < degrees; j++)
            {
                moments[j] = (moments[j].Re + next.Re / (k + j + 2), moments[j].Im + next.Im / (k + j + 2));
            }

            var size = BigInteger.Abs(next.Re) + BigInteger.Abs(next.Im);
            peak = BigInteger.Max(peak, size);
            small = size <= (peak >> bits) * tolerance ? small + 1 : 0;
            if (small > beta.Length)
            {
                PC Back((BigInteger Re, BigInteger Im) x) =>
                    new PC(new Rational(x.Re, one), new Rational(x.Im, one)).RoundRelative(places);
                var integral = PC.Zero;
                var power = PC.One;
                for (int j = 0; j < degrees; j++)
                {
                    integral += (ns[j] * power).RoundRelative(places) * Back(moments[j]);
                    power = (power * d).RoundRelative(places);
                }

                return ((value * Back(sum)).RoundRelative(places), (integral * value * d).RoundRelative(places));
            }
        }

        throw new NotSupportedException("The Taylor series of the integrand does not converge fast enough.");
    }

    #endregion
}
