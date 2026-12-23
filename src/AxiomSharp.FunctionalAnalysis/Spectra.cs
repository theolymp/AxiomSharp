using System.Collections.Immutable;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using BigInteger = System.Numerics.BigInteger;
using LA = AxiomSharp.LinearAlgebra;

namespace AxiomSharp.FunctionalAnalysis;

/// <summary>
/// One point of the spectrum of a finite-dimensional operator: an eigenvalue $\lambda$ with its algebraic multiplicity.
/// <paramref name="IsExact"/> is true when <paramref name="Value"/> is the exact eigenvalue (rational real and imaginary
/// parts). Otherwise <paramref name="Value"/> is accurate to the requested digits and, for roots of a quadratic or an irreducible
/// cubic factor, <paramref name="ExactReal"/>/<paramref name="ExactImaginary"/> hold the closed forms.
/// </summary>
/// <param name="Value">The eigenvalue $\lambda = \operatorname{Re}\lambda + i\operatorname{Im}\lambda$.</param>
/// <param name="Multiplicity">Algebraic multiplicity (multiplicity as a root of the characteristic polynomial).</param>
/// <param name="IsExact">Whether <paramref name="Value"/> is exact.</param>
/// <param name="ExactReal">Closed form of the real part, when known.</param>
/// <param name="ExactImaginary">Closed form of the imaginary part, when known.</param>
public sealed record SpectralValue(ComplexOf<Rational> Value, int Multiplicity, bool IsExact, Expression? ExactReal = null, Expression? ExactImaginary = null);

/// <summary>
/// Spectra of finite-dimensional operators: all complex roots of the characteristic polynomial
/// $\chi_A(\lambda) = \det(\lambda I - A)$ of a rational matrix.
/// </summary>
/// <remarks>
/// The characteristic polynomial comes from the LinearAlgebra module and is exact. Rational roots are found with the
/// rational root theorem (candidates $\pm p/q$ with $p \mid a_0$, $q \mid a_n$) and are exact. The rest is split by the
/// squarefree decomposition $\chi = \prod_r f_r^{\,r}$ (from $\gcd(\chi, \chi')$), so every root of $f_r$ has multiplicity $r$.
/// A quadratic $f_r$ is solved in closed form, $\lambda = \frac{-b \pm \sqrt{b^2 - 4ac}}{2a}$ (complex conjugate pair for
/// $b^2 \lt 4ac$); higher degrees use the simultaneous Weierstrass (Durand-Kerner) iteration
/// $z_k \leftarrow z_k - f(z_k) / \prod_{j \ne k}(z_k - z_j)$ in rational complex arithmetic until the corrections are below
/// $10^{-d}$, and the roots of an irreducible cubic also get their closed form (<see cref="CubicFormula"/>).
/// </remarks>
public static class FiniteSpectrum
{
    /// <summary>Characteristic polynomial $\det(\lambda I - A)$ (monic, degree $n$) of a square rational matrix.</summary>
    public static Polynomial<Rational> CharacteristicPolynomial(ImmutableArray<ImmutableArray<Rational>> matrix)
    {
        var cp = LA.Decompositions.CharacteristicPolynomial(ToMatrix(matrix), "lambda");
        var p = Polynomial<Rational>.FromExpression(cp, "lambda");
        Steps.AddFormula("Characteristic polynomial", $@"\det(\lambda I - A) = {p.ToLatex("\\lambda")}", "characteristic polynomial");
        return p;
    }

    /// <summary>All eigenvalues (complex ones included) of a square rational matrix, sorted by real then imaginary part.</summary>
    public static ImmutableArray<SpectralValue> Eigenvalues(ImmutableArray<ImmutableArray<Rational>> matrix, EvaluationContext? context = null)
    {
        if (matrix.Any(r => r.Length != matrix.Length))
        {
            throw new ArgumentException("The spectrum needs a square matrix.");
        }

        return Roots(CharacteristicPolynomial(matrix), context);
    }

    /// <summary>All complex roots of a polynomial with rational coefficients, with multiplicities (see the remarks).</summary>
    public static ImmutableArray<SpectralValue> Roots(Polynomial<Rational> p, EvaluationContext? context = null)
    {
        if (p.Degree < 1)
        {
            return [];
        }

        int digits = (context ?? EvaluationContext.Empty).Digits;
        var result = new List<SpectralValue>();

        // exact rational roots, divided out with their multiplicity
        var rest = p;
        foreach (var r in RationalRootCandidates(p))
        {
            int mult = 0;
            while (rest.Degree >= 1 && rest.Evaluate(r).IsZero)
            {
                rest = DivideByLinear(rest, r);
                mult++;
            }
            if (mult > 0)
            {
                result.Add(new SpectralValue(new ComplexOf<Rational>(r), mult, true));
                Steps.AddFormula("Rational root (rational root theorem)", $@"\lambda = {LatexFormatter.Format(r)}\ (\text{{multiplicity}}\ {mult})", "rational root theorem");
            }
        }

        // squarefree decomposition of the rest: s_1 = rest / gcd(rest, rest'), s_{r+1} = s_r of gcd ... ; f_r = s_r / s_{r+1}
        var sq = new List<Polynomial<Rational>>();
        var q = rest;
        while (q.Degree >= 1)
        {
            var g = PolyMath.Gcd(q, q.Derivative());
            sq.Add(q / g);
            q = g;
        }
        for (int r = 0; r < sq.Count; r++)
        {
            var f = r + 1 < sq.Count ? sq[r] / sq[r + 1] : sq[r];
            if (f.Degree < 1)
            {
                continue;
            }

            result.AddRange(RootsOfSquarefree(f.MakeMonic(), r + 1, digits));
        }
        result.Sort((a, b) => a.Value.Re != b.Value.Re ? a.Value.Re.CompareTo(b.Value.Re) : a.Value.Im.CompareTo(b.Value.Im));
        return [.. result];
    }

    private static IEnumerable<SpectralValue> RootsOfSquarefree(Polynomial<Rational> f, int mult, int digits)
    {
        if (f.Degree == 1)
        {
            yield return new SpectralValue(new ComplexOf<Rational>(-f[0] / f[1]), mult, true);
            yield break;
        }
        if (f.Degree == 2)
        {
            var (a, b, c) = (f[2], f[1], f[0]);
            var disc = b * b - 4 * a * c;
            Steps.AddFormula("Quadratic factor", $@"\lambda = \frac{{{LatexFormatter.Format(-b)} \pm \sqrt{{{LatexFormatter.Format(disc)}}}}}{{{LatexFormatter.Format(2 * a)}}}", "quadratic formula");
            var root = RationalMath.Sqrt(Rational.Abs(disc), digits);
            bool exact = root * root == Rational.Abs(disc);
            var rootExpr = Expression.Sqrt(Expression.Constant(Rational.Abs(disc)));
            var den = Expression.Constant(2 * a);
            if (disc.IsNegative)
            {
                var re = -b / (2 * a);
                foreach (var s in new[] { -1, 1 })
                {
                    yield return new SpectralValue(new ComplexOf<Rational>(re, s * root / (2 * a)), mult, exact,
                        Expression.Constant(re), (s < 0 ? -rootExpr : rootExpr) / den);
                }
            }
            else
            {
                foreach (var s in new[] { -1, 1 })
                {
                    yield return new SpectralValue(new ComplexOf<Rational>((-b + s * root) / (2 * a)), mult, exact,
                        (Expression.Constant(-b) + (s < 0 ? -rootExpr : rootExpr)) / den, Expression.Constant(Rational.Zero));
                }
            }
            yield break;
        }

        // Real approximations may be rational roots that the rational root search skipped (large coefficients): a root p/q of
        // the monic f has q | L (L = lcm of the coefficient denominators), and by Legendre's theorem a rational p/q with
        // |x - p/q| < 1/(2q^2) is a continued-fraction convergent of x. With accuracy 10^-w, w > 2 log10 L + 1, every rational
        // root is therefore recognised exactly among the convergents of its approximation.
        var lcm = BigInteger.One;
        for (int i = 0; i <= f.Degree; i++)
        {
            lcm = lcm / BigInteger.GreatestCommonDivisor(lcm, f[i].Denominator) * f[i].Denominator;
        }

        int work = Math.Max(digits, 2 * lcm.ToString().Length + 6);
        var approximations = DurandKerner(f, work);
        foreach (var z in approximations.Where(z => z.Im.IsZero))
        {
            if (RecognizeRational(f, z.Re, lcm) is not { } r)
            {
                continue;
            }

            Steps.AddFormula("Rational root recognised from its approximation (continued fraction)",
                $@"\lambda = {LatexFormatter.Format(r)}", "continued fraction");
            // divide it out and solve the quotient again (it may now be linear or quadratic)
            yield return new SpectralValue(new ComplexOf<Rational>(r), mult, true);
            var quotient = DivideByLinear(f, r);
            if (quotient.Degree >= 1)
            {
                foreach (var v in RootsOfSquarefree(quotient.MakeMonic(), mult, digits))
                {
                    yield return v;
                }
            }

            yield break;
        }
        if (f.Degree == 3)
        {
            // no rational root: the cubic is irreducible, and its roots have closed forms (Cardano / trigonometric form)
            var closed = CubicFormula.Roots(f.Coefficients, digits + 2);
            foreach (var z in approximations)
            {
                var c = closed.MinBy(r => Distance2(r.Approximation, z))!;
                yield return new SpectralValue(Round(z, digits), mult, false, c.RealPart, c.ImaginaryPart);
            }
            yield break;
        }
        foreach (var z in approximations)
        {
            yield return new SpectralValue(Round(z, digits), mult, false);
        }
    }

    private static Rational Distance2(ComplexOf<Rational> x, ComplexOf<Rational> y)
    {
        var d = x - y;
        return d.Re * d.Re + d.Im * d.Im;
    }

    /// <summary>A rational root of <paramref name="f"/> among the convergents $h/k$ ($k \le$ <paramref name="maxDenominator"/>) of $x$, or <c>null</c>.</summary>
    private static Rational? RecognizeRational(Polynomial<Rational> f, Rational x, BigInteger maxDenominator)
    {
        // continued fraction of x: a_0 = floor(x), x_{k+1} = 1/(x_k - a_k); convergents h_k/k_k
        BigInteger h0 = BigInteger.One, h1 = BigInteger.Zero, k0 = BigInteger.Zero, k1 = BigInteger.One;
        var rest = x;
        for (int step = 0; step < 200; step++)
        {
            var a = Floor(rest);
            (h0, h1) = (a * h0 + h1, h0);
            (k0, k1) = (a * k0 + k1, k0);
            if (k0 > maxDenominator)
            {
                break;
            }

            var candidate = new Rational(h0, k0);
            if (f.Evaluate(candidate).IsZero)
            {
                return candidate;
            }

            var frac = rest - new Rational(a);
            if (frac.IsZero)
            {
                break;
            }

            rest = Rational.One / frac;
        }
        return null;
    }

    private static BigInteger Floor(Rational x)
    {
        var q = BigInteger.DivRem(x.Numerator, x.Denominator, out var r);
        return r.Sign < 0 ? q - 1 : q;
    }

    private static List<ComplexOf<Rational>> DurandKerner(Polynomial<Rational> monic, int digits)
    {
        int n = monic.Degree;
        int work = digits + 10;
        var eps2 = new Rational(1, BigInteger.Pow(10, 2 * digits + 2));
        // start on a circle of radius 1 + max |a_k| (bounds all roots), slightly rotated to avoid symmetric stalls
        var radius = 1 + Enumerable.Range(0, n).Select(k => Rational.Abs(monic[k])).Max();
        var z = new ComplexOf<Rational>[n];
        for (int k = 0; k < n; k++)
        {
            double t = 2 * Math.PI * k / n + 0.4;
            z[k] = new ComplexOf<Rational>(radius * Rational.FromDouble(Math.Round(Math.Cos(t), 6)), radius * Rational.FromDouble(Math.Round(Math.Sin(t), 6)));
        }
        int iteration = 0;
        for (; iteration < 2000; iteration++)
        {
            var maxDelta = Rational.Zero;
            for (int k = 0; k < n; k++)
            {
                var num = Horner(monic, z[k]);
                var den = ComplexOf<Rational>.One;
                for (int j = 0; j < n; j++)
                {
                    if (j != k)
                    {
                        den *= z[k] - z[j];
                    }
                }

                if (den.IsZero)
                {
                    den = new ComplexOf<Rational>(new Rational(1, BigInteger.Pow(10, digits)));
                }

                var delta = num / den;
                z[k] = Round(z[k] - delta, work);
                var d2 = delta.Re * delta.Re + delta.Im * delta.Im;
                if (d2 > maxDelta)
                {
                    maxDelta = d2;
                }
            }
            if (maxDelta < eps2)
            {
                break;
            }
        }
        Steps.Add($"Weierstrass (Durand-Kerner) iteration for a degree-{n} factor converged after {iteration + 1} sweeps", rule: "Durand-Kerner");
        // real coefficients: tiny imaginary parts of real roots are rounding noise
        // and non-real roots come in conjugate pairs: each root of the upper half plane is paired with the nearest one
        // of the lower half plane, which is replaced by its exact conjugate
        var tiny = new Rational(1, BigInteger.Pow(10, digits / 2));
        var roots = new List<ComplexOf<Rational>>();
        var lower = z.Where(c => c.Im <= -tiny).ToList();
        foreach (var c in z)
        {
            if (Rational.Abs(c.Im) < tiny) { roots.Add(new ComplexOf<Rational>(RationalMath.Round(c.Re, digits))); continue; }
            if (c.Im.IsNegative)
            {
                continue;
            }

            var u = Round(c, digits);
            roots.Add(u);
            if (lower.Count == 0)
            {
                continue;
            }

            var partner = lower.MinBy(l => Rational.Abs(l.Re - c.Re) + Rational.Abs(l.Im + c.Im));
            lower.Remove(partner);
            roots.Add(u.Conjugate());
        }
        roots.AddRange(lower.Select(l => Round(l, digits))); // unpaired (cannot happen for real coefficients)
        return roots;
    }

    private static ComplexOf<Rational> Round(ComplexOf<Rational> c, int digits) => new(RationalMath.Round(c.Re, digits), RationalMath.Round(c.Im, digits));

    private static ComplexOf<Rational> Horner(Polynomial<Rational> p, ComplexOf<Rational> z)
    {
        var r = ComplexOf<Rational>.Zero;
        for (int i = p.Degree; i >= 0; i--)
        {
            r = r * z + new ComplexOf<Rational>(p[i]);
        }

        return r;
    }

    private static IEnumerable<Rational> RationalRootCandidates(Polynomial<Rational> p)
    {
        // scale to integer coefficients; a root 0 is handled first
        if (p[0].IsZero)
        {
            yield return Rational.Zero;
        }

        int low = 0;
        while (p[low].IsZero)
        {
            low++;
        }

        BigInteger lcm = BigInteger.One;
        for (int i = 0; i <= p.Degree; i++)
        {
            if (!p[i].IsZero)
            {
                lcm = lcm / BigInteger.GreatestCommonDivisor(lcm, p[i].Denominator) * p[i].Denominator;
            }
        }

        var a0 = BigInteger.Abs((p[low] * lcm).Numerator);
        var an = BigInteger.Abs((p.LeadingCoefficient * lcm).Numerator);
        var limit = BigInteger.Pow(10, 14);
        if (a0 > limit || an > limit)
        {
            yield break; // divisor enumeration too expensive: leave everything to the numerical part
        }

        var seen = new HashSet<Rational>();
        foreach (var num in Divisors(a0))
        {
            foreach (var den in Divisors(an))
            {
                foreach (var s in new[] { 1, -1 })
                {
                    var r = new Rational(s * num, den);
                    if (seen.Add(r))
                    {
                        yield return r;
                    }
                }
            }
        }
    }

    private static List<BigInteger> Divisors(BigInteger n)
    {
        var small = new List<BigInteger>();
        var large = new List<BigInteger>();
        for (BigInteger d = 1; d * d <= n; d++)
        {
            if (n % d != 0)
            {
                continue;
            }

            small.Add(d);
            if (d * d != n)
            {
                large.Add(n / d);
            }
        }
        large.Reverse();
        return [.. small, .. large];
    }

    private static Polynomial<Rational> DivideByLinear(Polynomial<Rational> p, Rational r) => p.DivRem(Polynomial.Of(-r, Rational.One)).Quotient;

    internal static LA.Matrix ToMatrix(ImmutableArray<ImmutableArray<Rational>> m)
    {
        var e = new Expression[m.Length, m[0].Length];
        for (int i = 0; i < m.Length; i++)
        {
            for (int j = 0; j < m[0].Length; j++)
            {
                e[i, j] = Expression.Constant(m[i][j]);
            }
        }

        return new LA.Matrix(e);
    }
}
