using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Control;

public sealed partial class TransferMatrix
{
    /// <summary>
    /// The $H_\infty$ norm $\sup_\omega\sigma_{\max}(G(j\omega))$ to <paramref name="digits"/> decimal places, the largest gain over all frequencies and all
    /// directions of the input; see <see cref="PeakGain(int)"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">An entry is not stable or not proper (the norm is infinite).</exception>
    /// <exception cref="NotSupportedException">More than 8 inputs and more than 8 outputs.</exception>
    public Rational HInfinityNorm(int digits) => PeakGain(digits).Gain;

    /// <summary>
    /// The largest singular value of $G(j\omega)$ over all frequencies to <paramref name="digits"/> decimal places, and a frequency at which the gain agrees with
    /// it to these digits (<c>null</c> when it is only approached for $\omega\to\infty$).
    /// </summary>
    /// <remarks>
    /// With $u=\omega^2$ the determinant $\det(\gamma^2I-G^{*}G)$ is a rational function of $u$ with rational coefficients. A level $\gamma$ above the gain at
    /// $u=0$ and $u\to\infty$ is exceeded only between two positive zeros of its numerator; the gain between them is the next level. The value is
    /// certified when a Sturm sequence counts no positive zero for a level slightly above it.
    /// </remarks>
    /// <exception cref="InvalidOperationException">An entry is not stable or not proper (the norm is infinite).</exception>
    /// <exception cref="NotSupportedException">More than 8 inputs and more than 8 outputs.</exception>
    public PeakGain PeakGain(int digits)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(digits);
        foreach (var g in _g)
        {
            if (!g.IsProper || !g.IsStable)
            {
                throw new InvalidOperationException("The peak gain is finite only for stable and proper transfer functions.");
            }
        }

        if (Math.Min(Rows, Columns) > RMat.Limit)
        {
            throw new NotSupportedException($"At most {RMat.Limit} inputs or {RMat.Limit} outputs are supported.");
        }

        var (c, q) = GainPolynomial();
        int k = c.Length - 1;

        // c[i] q^i, the coefficients of the level; the common factor is free of the level and, as a divisor of q^k, has no zero u >= 0
        var terms = new Polynomial<Rational>[k + 1];
        var common = Polynomial.Of(Rational.Zero);
        var power = Polynomial.Of(Rational.One);
        for (int i = 0; i <= k; i++)
        {
            terms[i] = c[i] * power;
            common = common.IsZero ? terms[i] : terms[i].IsZero ? common : PolyMath.Gcd(common, terms[i]);
            power *= q;
        }

        terms = [.. terms.Select(t => t / common)];

        var step = new Rational(1, BigInteger.Pow(10, digits + 3));
        for (int guard = (2 * digits) + 10; ; guard *= 2)
        {
            var context = EvaluationContext.Empty.WithDigits(guard);
            var (best, at) = (LargestAt(Rational.Zero, context), (Rational?)Rational.Zero);
            Improve(null, context);
            foreach (var pole in q.IsConstant ? [] : PolynomialRoots.Roots(q.Coefficients, context))
            {
                // near a lightly damped pole the gain is large: a good first level
                if (pole.Real > Rational.Zero)
                {
                    Improve(pole.Real, context);
                }
            }

            while (true)
            {
                var level = StateSpace.Root(best, guard) + step;
                level *= level;
                var gap = Polynomial.Of(Rational.Zero);
                for (int i = k; i >= 0; i--)
                {
                    gap = gap.Scale(level) + terms[i];
                }

                if (gap.IsConstant || Polynomial.CountRoots(gap.SturmSequence(), Rational.Zero, gap.RootBound()) == 0)
                {
                    return new(RationalMath.Round(StateSpace.Root(best, digits + 6), digits), at is { } u ? StateSpace.Root(u, digits) : null);
                }

                var zeros = PolynomialRoots.Roots(gap.Coefficients, context).Where(r => r.IsReal && r.Real > Rational.Zero).Select(r => r.Real).Order().ToList();
                var before = best;
                for (int i = 1; i < zeros.Count; i++)
                {
                    Improve((zeros[i - 1] + zeros[i]) / 2, context);
                }

                if (best <= before)
                {
                    break;                                       // the zeros were too close together for this precision
                }
            }

            void Improve(Rational? u, EvaluationContext precision)
            {
                if (LargestAt(u, precision) is var value && value > best)
                {
                    (best, at) = (value, u);
                }
            }
        }

        // the largest eigenvalue of G*G at u, or for u -> infinity
        Rational LargestAt(Rational? u, EvaluationContext context)
        {
            var coefficients = new Rational[k + 1];
            var (scale, denominator) = (Rational.One, u is { } x ? q.Evaluate(x) : q[q.Degree]);
            for (int i = k; i >= 0; i--)
            {
                coefficients[i] = (u is { } y ? c[i].Evaluate(y) : c[i][q.Degree * (k - i)]) / scale;
                scale *= denominator;
            }

            return PolynomialRoots.Roots(coefficients, context).Max(r => r.Real);
        }
    }

    // det(x I - |d|^2 G*G) at s = jw as polynomials c_i(u) x^i in u = w^2, and q(u) = |d|^2, d the common denominator of the entries
    private (Polynomial<Rational>[] C, Polynomial<Rational> Q) GainPolynomial()
    {
        var d = Polynomial.Of(Rational.One);
        foreach (var g in _g)
        {
            d = d * (g.Denominator / PolyMath.Gcd(d, g.Denominator));
        }

        // the smaller one of G*G and GG*, which share the eigenvalues that are not 0
        bool wide = Columns > Rows;
        int k = Math.Min(Rows, Columns), inner = Math.Max(Rows, Columns);
        var n = new Polynomial<Rational>[inner, k];
        for (int i = 0; i < inner; i++)
        {
            for (int j = 0; j < k; j++)
            {
                var g = wide ? _g[j, i] : _g[i, j];
                n[i, j] = g.Numerator * (d / g.Denominator);
            }
        }

        var zero = Polynomial.Of(Rational.Zero);
        var gram = new Polynomial<Rational>[k, k];
        for (int i = 0; i < k; i++)
        {
            for (int j = 0; j < k; j++)
            {
                gram[i, j] = zero;
                for (int l = 0; l < inner; l++)
                {
                    gram[i, j] += Mirror(n[l, i]) * n[l, j];
                }
            }
        }

        // Faddeev-LeVerrier: M_1 = I, c_(k-m) = -tr(A M_m)/m, M_(m+1) = A M_m + c_(k-m) I
        var c = new Polynomial<Rational>[k + 1];
        c[k] = Polynomial.Of(Rational.One);
        var product = (Polynomial<Rational>[,])gram.Clone();
        for (int m = 1; m <= k; m++)
        {
            var trace = zero;
            for (int i = 0; i < k; i++)
            {
                trace += product[i, i];
            }

            c[k - m] = trace.Scale(new Rational(-1, m));
            if (m == k)
            {
                break;
            }

            for (int i = 0; i < k; i++)
            {
                product[i, i] += c[k - m];
            }

            var next = new Polynomial<Rational>[k, k];
            for (int i = 0; i < k; i++)
            {
                for (int j = 0; j < k; j++)
                {
                    next[i, j] = zero;
                    for (int l = 0; l < k; l++)
                    {
                        next[i, j] += gram[i, l] * product[l, j];
                    }
                }
            }

            product = next;
        }

        return ([.. c.Select(InU)], InU(Mirror(d) * d));

        static Polynomial<Rational> Mirror(Polynomial<Rational> p) => Polynomial.Of([.. p.Coefficients.Select((x, i) => i % 2 == 0 ? x : -x)]);

        // an even polynomial in s with s^2 = -u
        static Polynomial<Rational> InU(Polynomial<Rational> p)
            => Polynomial.Of([.. Enumerable.Range(0, (p.Degree < 0 ? 0 : p.Degree / 2) + 1).Select(i => i % 2 == 0 ? p[2 * i] : -p[2 * i])]);
    }
}
