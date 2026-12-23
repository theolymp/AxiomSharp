using System.Numerics;
using AxiomSharp.AdvancedFunctions;

namespace AxiomSharp.Calculus;

public static partial class ComplexAnalysis
{
    /// <summary>
    /// Special functions of a complex argument in rational arithmetic, accurate to <see cref="EvaluationContext.Digits"/>
    /// decimal digits (default 30). Real arguments are delegated to <see cref="RationalSpecialFunctions"/>, which returns exact
    /// values where they are rational.
    /// </summary>
    public static class SpecialComplexFunctions
    {
        private static int Digits(EvaluationContext? context) => (context ?? EvaluationContext.Empty).Digits;

        private static Rational Tolerance(int digits) => new(1, BigInteger.Pow(10, digits));

        private static Rational Abs2(ComplexOf<Rational> z) => z.Re * z.Re + z.Im * z.Im;

        internal static ComplexOf<Rational> Exp(ComplexOf<Rational> z, int digits)
        {
            var e = RationalMath.Exp(z.Re, digits);
            if (z.Im.IsZero)
            {
                return new ComplexOf<Rational>(e);
            }

            var (s, c) = RationalMath.SinCos(z.Im, digits);
            return Round(new ComplexOf<Rational>(e * c, e * s), digits);
        }

        internal static ComplexOf<Rational> Log(ComplexOf<Rational> z, int digits)
        {
            if (z.IsZero)
            {
                throw new ArgumentException("log 0 is undefined.");
            }

            return Round(new ComplexOf<Rational>(RationalMath.Ln(Abs2(z), digits) / 2, RationalMath.Atan2(z.Im, z.Re, digits)), digits);
        }

        private static ComplexOf<Rational> Sin(ComplexOf<Rational> z, int digits)
        {
            var (s, c) = RationalMath.SinCos(z.Re, digits);
            return Round(new ComplexOf<Rational>(s * RationalMath.Cosh(z.Im, digits), c * RationalMath.Sinh(z.Im, digits)), digits);
        }

        /// <summary>
        /// $\Gamma(z)$ for complex $z \notin \{0, -1, -2, \dots\}$: Stirling's series
        /// $\ln\Gamma(w) = (w - \tfrac12)\ln w - w + \tfrac12\ln 2\pi + \sum_{k=1}^{K}\frac{B_{2k}}{2k(2k - 1)w^{2k-1}}$ at
        /// $w = z + N$ with $\operatorname{Re} w \ge d + 10$, then $\Gamma(z) = \Gamma(w)/\prod_{j=0}^{N-1}(z + j)$; the reflection
        /// formula $\Gamma(z)\Gamma(1 - z) = \pi/\sin\pi z$ for $\operatorname{Re} z \lt \tfrac12$.
        /// </summary>
        public static ComplexOf<Rational> Gamma(ComplexOf<Rational> z, EvaluationContext? context = null)
        {
            int d = Digits(context);
            if (z.IsReal)
            {
                return new ComplexOf<Rational>(RationalSpecialFunctions.Gamma(z.Re, d));
            }

            int w = d + 15;
            if (z.Re < new Rational(1, 2))
            {
                var pi = RationalMath.Pi(w);
                var g1 = Gamma(ComplexOf<Rational>.One - z, EvaluationContext.Empty.WithDigits(w));
                return Round(new ComplexOf<Rational>(pi) / (Sin(new ComplexOf<Rational>(pi) * z, w) * g1), d);
            }
            int n = Math.Max(0, (int)Math.Ceiling(d + 10 - z.Re.ToDouble()));
            var zz = z + n;
            var lnz = Log(zz, w);
            var lnGamma = (zz - new ComplexOf<Rational>(new Rational(1, 2))) * lnz - zz + new ComplexOf<Rational>(RationalMath.Ln(2 * RationalMath.Pi(w), w) / 2);
            var inv = zz.Reciprocal();
            var inv2 = Round(inv * inv, w);
            var power = inv;
            var tol = Tolerance(w);
            for (int k = 1; k <= 4 * w; k++)
            {
                var term = (RationalSpecialFunctions.Bernoulli(2 * k) / (2 * k * (2 * k - 1))) * power;
                lnGamma += term;
                if (Abs2(term) < tol * tol)
                {
                    break;
                }

                power = Round(power * inv2, w);
            }
            var gamma = Exp(Round(lnGamma, w), w);
            var product = ComplexOf<Rational>.One;
            for (int j = 0; j < n; j++)
            {
                product = Round(product * (z + j), w);
            }

            return Round(gamma / product, d);
        }

        /// <summary>
        /// Riemann's $\zeta(s)$, $s \ne 1$: for $\operatorname{Re} s \ge \tfrac12$ the alternating series
        /// $\zeta(s) = \frac{1}{1 - 2^{1-s}}\sum_{k\ge1}\frac{(-1)^{k-1}}{k^{s}}$, accelerated by Chebyshev weights
        /// (error below $3(1 + 2|t|)e^{\pi|t|/2}/(3 + \sqrt8)^{n}$ for $s = \sigma + it$); otherwise the functional equation
        /// $\zeta(s) = 2^{s}\pi^{s-1}\sin\frac{\pi s}{2}\,\Gamma(1 - s)\,\zeta(1 - s)$.
        /// </summary>
        public static ComplexOf<Rational> RiemannZeta(ComplexOf<Rational> s, EvaluationContext? context = null)
        {
            int d = Digits(context);
            if (s.IsReal)
            {
                return new ComplexOf<Rational>(RationalSpecialFunctions.Zeta(s.Re, d));
            }

            int w = d + 15;
            var wctx = EvaluationContext.Empty.WithDigits(w);
            if (s.Re < new Rational(1, 2))
            {
                var one = ComplexOf<Rational>.One - s;
                var pi = RationalMath.Pi(w);
                var factor = Exp(s * Log(new ComplexOf<Rational>(2), w), w) * Exp((s - ComplexOf<Rational>.One) * new ComplexOf<Rational>(RationalMath.Ln(pi, w)), w)
                             * Sin(new ComplexOf<Rational>(pi / 2) * s, w);
                return Round(factor * Gamma(one, wctx) * RiemannZeta(one, wctx), d);
            }
            double t = Math.Abs(s.Im.ToDouble());
            int n = (int)Math.Ceiling((w + Math.Log10(3 * (1 + 2 * t)) + Math.PI * t / 2 / Math.Log(10)) / Math.Log10(3 + Math.Sqrt(8))) + 2;
            // d_k = n Σ_{i=0}^{k} (n + i - 1)! 4^i / ((n - i)! (2i)!)
            var dk = new BigInteger[n + 1];
            BigInteger acc = 0;
            for (int i = 0; i <= n; i++)
            {
                var num = RationalSpecialFunctions.Factorial(n + i - 1) * BigInteger.Pow(4, i);
                var den = RationalSpecialFunctions.Factorial(n - i) * RationalSpecialFunctions.Factorial(2 * i);
                acc += n * num / den;   // exact: the terms are integers
                dk[i] = acc;
            }
            var sum = ComplexOf<Rational>.Zero;
            for (int k = 0; k < n; k++)
            {
                var kPowMinusS = Exp(-s * new ComplexOf<Rational>(RationalMath.Ln(k + 1, w)), w);
                var term = new ComplexOf<Rational>(new Rational((k % 2 == 0 ? 1 : -1) * (dk[k] - dk[n]))) * kPowMinusS;
                sum = Round(sum + term, w);
            }
            var twoPow = Exp((ComplexOf<Rational>.One - s) * new ComplexOf<Rational>(RationalMath.Ln(2, w)), w);
            var result = -sum / (new ComplexOf<Rational>(new Rational(dk[n])) * (ComplexOf<Rational>.One - twoPow));
            return Round(result, d);
        }

        /// <summary>
        /// $\operatorname{erf} z = \frac{2}{\sqrt\pi}\sum_{n\ge0}\frac{(-1)^n z^{2n+1}}{n!\,(2n+1)}$ (entire; the series is summed with
        /// about $0.87|z|^2$ guard digits against cancellation).
        /// </summary>
        public static ComplexOf<Rational> ErrorFunction(ComplexOf<Rational> z, EvaluationContext? context = null)
        {
            int d = Digits(context);
            if (z.IsReal)
            {
                return new ComplexOf<Rational>(RationalSpecialFunctions.Erf(z.Re, d));
            }

            double a2 = Abs2(z).ToDouble();
            int w = d + 10 + (int)Math.Ceiling(0.87 * a2);
            var tol = Tolerance(w);
            var minusZ2 = -(z * z);
            var term = z;          // (-1)^n z^{2n+1}/n!
            var sum = z;
            for (int n = 1; n < 100000; n++)
            {
                term = Round(term * minusZ2 / n, w);
                var add = term / (2 * n + 1);
                sum += add;
                if (n > a2 && Abs2(add) < tol * tol)
                {
                    break;
                }
            }
            var factor = 2 / RationalMath.Sqrt(RationalMath.Pi(w), w);
            return Round(new ComplexOf<Rational>(factor) * sum, d);
        }

        /// <summary>
        /// Branch $W_k$ of the Lambert $W$ function, $W e^{W} = z$, by Halley's iteration
        /// $w \leftarrow w - \frac{f}{e^{w}(w + 1) - \frac{(w + 2) f}{2w + 2}}$, $f = we^{w} - z$, started at
        /// $L - \ln L$ with $L = \operatorname{Log} z + 2\pi i k$ (for $k = 0$ and $|z| \le 3$ at $\operatorname{Log}(1 + z)$, near
        /// $z = -1/e$ from the branch-point expansion).
        /// </summary>
        public static ComplexOf<Rational> LambertW(ComplexOf<Rational> z, EvaluationContext? context = null, int branch = 0)
        {
            int d = Digits(context);
            int w = d + 10;
            if (z.IsZero)
            {
                if (branch == 0)
                {
                    return ComplexOf<Rational>.Zero;
                }

                throw new ArgumentException("W_k(0) is -∞ for k ≠ 0.");
            }
            var pi = RationalMath.Pi(w);
            var e = RationalMath.E(w);
            ComplexOf<Rational> x;
            var nearBranch = new ComplexOf<Rational>(e) * z + ComplexOf<Rational>.One;    // e z + 1
            if (branch == 0 && Abs2(nearBranch) < new Rational(1, 4))
            {
                var p = ComplexOf<Rational>.Sqrt(new ComplexOf<Rational>(2) * nearBranch);
                x = new ComplexOf<Rational>(-1) + p - p * p / 3;
            }
            else if (branch == 0 && Abs2(z) <= 9)
            {
                x = (ComplexOf<Rational>.One + z).IsZero ? z / 2 : Log(ComplexOf<Rational>.One + z, w);
            }
            else
            {
                var L = Log(z, w) + new ComplexOf<Rational>(Rational.Zero, 2 * pi * branch);
                x = L - Log(L, w);
            }
            var tol = Tolerance(w - 5);
            for (int it = 0; it < 200; it++)
            {
                var ex = Exp(x, w);
                var f = x * ex - z;
                var x1 = x + ComplexOf<Rational>.One;
                if (x1.IsZero)
                {
                    break;
                }

                var step = f / (ex * x1 - (x + 2) * f / (2 * x1));
                x = Round(x - step, w);
                if (Abs2(step) < tol * tol)
                {
                    return Round(x, d);
                }
            }
            throw new ArithmeticException("Halley's iteration for the Lambert W function did not converge.");
        }

        /// <summary>
        /// Weierstrass' $\wp(z; g_2, g_3)$. $z$ is first reduced modulo the period lattice (see <see cref="WeierstrassPeriods"/>) to
        /// the point $z'$ of $z + \Lambda$ nearest to $0$; then the Laurent series $\wp(u) = u^{-2} + \sum_{k\ge2} c_k u^{2k-2}$ with
        /// $c_2 = g_2/20$, $c_3 = g_3/28$, $c_k = \frac{3}{(2k + 1)(k - 3)}\sum_{m=2}^{k-2} c_m c_{k-m}$ is summed at $u = z'/2^{j}$
        /// small, followed by $j$ duplications $\wp(2u) = \frac{(6\wp^2 - g_2/2)^2}{4(4\wp^3 - g_2\wp - g_3)} - 2\wp(u)$. After the
        /// reduction every intermediate point $z'/2^i$ lies in the half Voronoi cell of $0$, away from the half periods where the
        /// denominator $\wp'^2$ vanishes, so the result keeps its accuracy also near lattice points $\omega \ne 0$.
        /// </summary>
        /// <exception cref="ArithmeticException">At a pole (lattice point).</exception>
        public static ComplexOf<Rational> WeierstrassP(ComplexOf<Rational> z, ComplexOf<Rational> g2, ComplexOf<Rational> g3, EvaluationContext? context = null)
        {
            int d = Digits(context);
            if (z.IsZero)
            {
                throw new ArithmeticException("℘ has a pole at 0.");
            }

            if (!(g2 * g2 * g2 - 27 * g3 * g3).IsZero)
            {
                (ComplexOf<Rational>, ComplexOf<Rational>)? basis = null;
                try { basis = WeierstrassPeriods(g2, g3, context); }
                catch (ArithmeticException) { }   // no verified basis: evaluate without the reduction
                if (basis is var (w1, w2))
                {
                    z = ReduceModLattice(z, w1, w2, d + 20);
                    if (Abs2(z) < Tolerance(2 * (d + 10)))
                    {
                        throw new ArithmeticException("z is a pole of ℘ (a lattice point).");
                    }
                }
            }
            return WeierstrassPSeries(z, g2, g3, d);
        }

        /// <summary>
        /// A reduced basis $(\omega_1, \omega_2)$ of the period lattice $\Lambda$ of $\wp(z; g_2, g_3)$ ($g_2^3 \ne 27g_3^2$):
        /// $|\omega_1| \le |\omega_2|$, $|\operatorname{Re}(\omega_2/\omega_1)| \le \frac12$.
        /// </summary>
        /// <remarks>
        /// With the roots $e_1, e_2, e_3$ of $4t^3 - g_2t - g_3$ the arithmetic–geometric mean gives periods
        /// $\Omega = \pi / M\bigl(\sqrt{e_i - e_k}, \sqrt{e_i - e_j}\bigr)$ for the orderings of the roots (for $g_2 = 4$, $g_3 = 0$:
        /// $e = 1, 0, -1$, $\Omega = \pi/M(\sqrt2, 1) = 2.62205\ldots$, the lemniscate constant). The complex AGM takes the "right"
        /// root in every step ($|a_{n+1} - b_{n+1}| \le |a_{n+1} + b_{n+1}|$). Every candidate is checked numerically
        /// ($\wp(z_0 + \Omega) = \wp(z_0)$); two independent ones are Gauss-reduced, and halves $\omega/2$ that are periods as well
        /// are taken over, so the basis is primitive.
        /// </remarks>
        /// <exception cref="ArgumentException">$g_2^3 = 27g_3^2$ (degenerate cubic, no lattice).</exception>
        /// <exception cref="ArithmeticException">The candidates did not yield two independent periods.</exception>
        public static (ComplexOf<Rational> Omega1, ComplexOf<Rational> Omega2) WeierstrassPeriods(ComplexOf<Rational> g2, ComplexOf<Rational> g3, EvaluationContext? context = null)
        {
            if ((g2 * g2 * g2 - 27 * g3 * g3).IsZero)
            {
                throw new ArgumentException("g₂³ = 27g₃²: the cubic has a multiple root and there is no period lattice.");
            }

            int d = Digits(context);
            int w = d + 20;
            var tol = Tolerance(w);
            var e = CubicRoots(g3 / -4, g2 / -4, w);   // t³ - (g₂/4)t - g₃/4
            var pi = new ComplexOf<Rational>(RationalMath.Pi(w));
            var candidates = new List<ComplexOf<Rational>>();
            int[][] orders = [[0, 1, 2], [0, 2, 1], [1, 0, 2], [1, 2, 0], [2, 0, 1], [2, 1, 0]];
            foreach (var o in orders)
            {
                var m = Agm(Sqrt(e[o[0]] - e[o[2]], w), Sqrt(e[o[0]] - e[o[1]], w), w);
                if (Abs2(m) < tol)
                {
                    continue;
                }

                candidates.Add(Round(pi / m, w));
            }
            // check that a candidate is a period (generic test point, values compared to 12 digits)
            int check = Math.Max(30, d);
            var size = RationalMath.Round(RationalMath.Sqrt(candidates.Select(Abs2).Where(a => a > tol).DefaultIfEmpty(Rational.One).Min(), 12), 10);
            var z0 = new ComplexOf<Rational>(new Rational(3, 10) * size, new Rational(1, 7) * size);
            var p0 = WeierstrassPSeries(z0, g2, g3, check);
            var scale = Abs2(p0) + 1;
            bool IsPeriod(ComplexOf<Rational> omega) => Abs2(WeierstrassPSeries(z0 + omega, g2, g3, check) - p0) < scale * Tolerance(24);
            var periods = candidates.Where(c => Abs2(c) > tol).OrderBy(Abs2).Where(IsPeriod).ToList();
            if (periods.Count == 0)
            {
                throw new ArithmeticException("No period of ℘ found.");
            }

            var w1 = periods[0];
            ComplexOf<Rational>? second = null;
            foreach (var c in periods.Skip(1))
            {
                if (Rational.Abs((c * Conj(w1)).Im) > tol * (Abs2(c) + Abs2(w1))) { second = c; break; }
            }

            if (second is not { } w2)
            {
                throw new ArithmeticException("The period candidates of ℘ are linearly dependent.");
            }

            for (int guard = 0; guard < 64; guard++)
            {
                (w1, w2) = GaussReduce(w1, w2, w);
                ComplexOf<Rational>? half = null;
                foreach (var h in new[] { w1 / 2, w2 / 2, (w1 + w2) / 2, (w2 - w1) / 2 })
                {
                    if (IsPeriod(h)) { half = h; break; }
                }

                if (half is not { } hv)
                {
                    break;
                }
                // ω₁/2 replaces ω₁; ω₂/2, (ω₁ ± ω₂)/2 replace ω₂ (the new pair generates the finer lattice)
                if (hv == w1 / 2)
                {
                    w1 = hv;
                }
                else
                {
                    w2 = hv;
                }
            }
            Steps.Add($"Periods of ℘: ω₁ ≈ {w1.Re.ToDouble():G12} + {w1.Im.ToDouble():G12}i, ω₂ ≈ {w2.Re.ToDouble():G12} + {w2.Im.ToDouble():G12}i",
                null, "arithmetic-geometric mean");
            return (Round(w1, d + 10), Round(w2, d + 10));
        }

        private static ComplexOf<Rational> Conj(ComplexOf<Rational> z) => new(z.Re, -z.Im);

        /// <summary>Lagrange–Gauss reduction of a lattice basis.</summary>
        private static (ComplexOf<Rational>, ComplexOf<Rational>) GaussReduce(ComplexOf<Rational> a, ComplexOf<Rational> b, int w)
        {
            if (Abs2(b) < Abs2(a))
            {
                (a, b) = (b, a);
            }

            for (int guard = 0; guard < 1000; guard++)
            {
                var mu = Rational.Round((b * Conj(a)).Re / Abs2(a));
                if (mu.IsZero)
                {
                    break;
                }

                b = Round(b - new ComplexOf<Rational>(mu) * a, w);
                if (Abs2(b) < Abs2(a))
                {
                    (a, b) = (b, a);
                }
                else
                {
                    break;
                }
            }
            return (a, b);
        }

        /// <summary>The point of $z + \Lambda$ nearest to $0$.</summary>
        private static ComplexOf<Rational> ReduceModLattice(ComplexOf<Rational> z, ComplexOf<Rational> w1, ComplexOf<Rational> w2, int w)
        {
            // z = s ω₁ + t ω₂ (real s, t)
            var det = w1.Re * w2.Im - w2.Re * w1.Im;
            var s = Rational.Round((z.Re * w2.Im - w2.Re * z.Im) / det);
            var t = Rational.Round((w1.Re * z.Im - z.Re * w1.Im) / det);
            var best = Round(z - new ComplexOf<Rational>(s) * w1 - new ComplexOf<Rational>(t) * w2, w);
            var start = best;
            for (int i = -1; i <= 1; i++)
            {
                for (int k = -1; k <= 1; k++)
                {
                    var c = start - new ComplexOf<Rational>(i) * w1 - new ComplexOf<Rational>(k) * w2;
                    if (Abs2(c) < Abs2(best))
                    {
                        best = c;
                    }
                }
            }

            return best;
        }

        private static ComplexOf<Rational> Sqrt(ComplexOf<Rational> z, int w)
        {
            if (z.IsZero)
            {
                return ComplexOf<Rational>.Zero;
            }

            var m = RationalMath.Sqrt(Abs2(z), w);
            var re = RationalMath.Sqrt((m + z.Re) / 2, w);
            var im = RationalMath.Sqrt((m - z.Re) / 2, w);
            return Round(new ComplexOf<Rational>(re, z.Im.IsNegative ? -im : im), w);
        }

        /// <summary>The arithmetic–geometric mean with the right choice of the root in every step.</summary>
        private static ComplexOf<Rational> Agm(ComplexOf<Rational> a, ComplexOf<Rational> b, int w)
        {
            var tol = Tolerance(w);
            for (int i = 0; i < 400; i++)
            {
                if (Abs2(a - b) <= tol * tol * Abs2(a))
                {
                    return a;
                }

                var a1 = Round((a + b) / 2, w);
                var b1 = Sqrt(a * b, w);
                if (Abs2(a1 - b1) > Abs2(a1 + b1))
                {
                    b1 = -b1;
                }

                (a, b) = (a1, b1);
            }
            return a;
        }

        /// <summary>The roots of $t^3 + pt + q$ (Durand–Kerner iteration).</summary>
        private static ComplexOf<Rational>[] CubicRoots(ComplexOf<Rational> q, ComplexOf<Rational> p, int w)
        {
            ComplexOf<Rational> F(ComplexOf<Rational> t) => t * t * t + p * t + q;
            var seed = new ComplexOf<Rational>(new Rational(2, 5), new Rational(9, 10));
            var r = new[] { ComplexOf<Rational>.One, seed, seed * seed };
            var tol = Tolerance(w);
            for (int it = 0; it < 500; it++)
            {
                Rational change = Rational.Zero;
                for (int i = 0; i < 3; i++)
                {
                    var den = ComplexOf<Rational>.One;
                    for (int k = 0; k < 3; k++)
                    {
                        if (k != i)
                        {
                            den *= r[i] - r[k];
                        }
                    }

                    if (den.IsZero)
                    {
                        den = new ComplexOf<Rational>(tol);
                    }

                    var step = Round(F(r[i]) / den, w);
                    r[i] = Round(r[i] - step, w);
                    change = Rational.Max(change, Abs2(step));
                }
                if (change < tol * tol)
                {
                    break;
                }
            }
            return r;
        }

        private static ComplexOf<Rational> WeierstrassPSeries(ComplexOf<Rational> z, ComplexOf<Rational> g2, ComplexOf<Rational> g3, int d)
        {
            // scale: |u| ≤ 1/10, |u|^4 |g2| ≤ 1/100, |u|^6 |g3| ≤ 1/100
            double a = Math.Sqrt(Abs2(z).ToDouble());
            double limit = Math.Min(0.1, Math.Min(Math.Pow(0.01 / Math.Max(1e-300, Math.Sqrt(Abs2(g2).ToDouble())), 0.25),
                Math.Pow(0.01 / Math.Max(1e-300, Math.Sqrt(Abs2(g3).ToDouble())), 1.0 / 6)));
            int j = 0;
            while (a / Math.Pow(2, j) > limit && j < 200)
            {
                j++;
            }

            int w = d + 10 + 2 * j;
            var tol = Tolerance(w);
            var u = Round(z / new ComplexOf<Rational>(new Rational(BigInteger.Pow(2, j))), w);
            var u2 = Round(u * u, w);
            var c = new List<ComplexOf<Rational>> { ComplexOf<Rational>.Zero, ComplexOf<Rational>.Zero, g2 / 20, g3 / 28 };
            var p = u2.Reciprocal() + c[2] * u2;
            var power = u2;                    // u^{2k-2} for k = 2
            for (int k = 3; k < 2000; k++)
            {
                if (k >= c.Count)
                {
                    var s = ComplexOf<Rational>.Zero;
                    for (int m = 2; m <= k - 2; m++)
                    {
                        s += c[m] * c[k - m];
                    }

                    c.Add(Round(new ComplexOf<Rational>(new Rational(3, (2 * k + 1) * (k - 3))) * s, w));
                }
                power = Round(power * u2, w);
                var term = c[k] * power;
                p += term;
                if (k > 4 && Abs2(term) < tol * tol)
                {
                    break;
                }
            }
            p = Round(p, w);
            for (int i = 0; i < j; i++)
            {
                var p2 = p * p;
                var num = 6 * p2 - g2 / 2;
                var den = 4 * (4 * p2 * p - g2 * p - g3);
                if (den.IsZero)
                {
                    throw new ArithmeticException("z is a pole of ℘ (a lattice point).");
                }

                p = Round(num * num / den - 2 * p, w);
            }
            return Round(p, d);
        }
    }
}
