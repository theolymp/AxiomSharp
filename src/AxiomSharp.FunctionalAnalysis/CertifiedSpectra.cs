using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Formulas.Calculus;

namespace AxiomSharp.FunctionalAnalysis;

/// <summary>A closed interval $[\ell, u]$ with rational end points, used for certified enclosures.</summary>
/// <param name="Lower">Lower end point $\ell$.</param>
/// <param name="Upper">Upper end point $u \ge \ell$.</param>
public readonly record struct RationalInterval(Rational Lower, Rational Upper)
{
    /// <summary>True when $\ell \le x \le u$.</summary>
    public bool Contains(Rational x) => Lower <= x && x <= Upper;

    /// <summary>Width $u - \ell$.</summary>
    public Rational Width => Upper - Lower;

    /// <summary>Midpoint $(\ell + u)/2$.</summary>
    public Rational Midpoint => (Lower + Upper) / 2;

    /// <inheritdoc/>
    public override string ToString() => $"[{Lower.ToDouble():G12}, {Upper.ToDouble():G12}]";
}

/// <summary>
/// Result of <see cref="IntegralOperator.CertifiedSpectrum"/>: certified enclosures of the eigenvalues, singular values and the norm of an
/// integral operator on $L^2(a, b)$, obtained from a polynomial kernel $K_n$ with a rigorous bound
/// $\varepsilon \ge \|K - K_n\|_{HS} \ge \|T - T_n\|$.
/// </summary>
/// <param name="Method">How $K_n$ and $\varepsilon$ were obtained: <c>"exact"</c> (polynomial kernel, $\varepsilon = 0$),
/// <c>"L2 projection"</c> (kernel polynomial on both sides of the diagonal, $\varepsilon$ exact) or <c>"Taylor"</c>
/// (smooth kernel, interval-arithmetic remainder bound).</param>
/// <param name="IsSymmetric">Whether $K(x, y) = K(y, x)$ was proved; only then are eigenvalues certified.</param>
/// <param name="ApproximatingKernel">The polynomial kernel $K_n$ in <c>x</c>, <c>y</c>.</param>
/// <param name="ErrorBound">$\varepsilon$, an upper bound of $\|K - K_n\|_{HS}$ and hence of $\|T - T_n\|$.</param>
/// <param name="Eigenvalues">Symmetric kernels: certified enclosures of the non-zero eigenvalues of $T$, the positive ones decreasing,
/// then the negative ones increasing in absolute value; each interval excludes $0$ and contains exactly the eigenvalue of that rank
/// (counted with multiplicity). Empty for non-symmetric kernels.</param>
/// <param name="RemainingBound">Symmetric kernels: every eigenvalue of $T$ not listed in <paramref name="Eigenvalues"/> lies in
/// $[-R, R]$. For non-symmetric kernels every eigenvalue satisfies $|\lambda| \le$ the upper bound of <paramref name="OperatorNorm"/>, and this is that bound.</param>
/// <param name="SingularValues">Certified enclosures of the largest singular values $s_1 \ge s_2 \ge \dots$ of $T$ (those that are certified to be non-zero).</param>
/// <param name="OperatorNorm">Enclosure of $\|T\| = s_1$ on $L^2(a, b)$.</param>
public sealed partial record SpectralEnclosure(SpectralMethod Method, bool IsSymmetric, Expression ApproximatingKernel, Rational ErrorBound,
    ImmutableArray<RationalInterval> Eigenvalues, Rational RemainingBound,
    ImmutableArray<RationalInterval> SingularValues, RationalInterval OperatorNorm);

/// <summary>Outward-rounded rational interval arithmetic for expressions (sound up to the documented accuracy of <see cref="RationalMath"/>).</summary>
internal sealed class IntervalEvaluator
{
    internal static Rational Lo(Rational a, Rational b) => a <= b ? a : b;
    internal static Rational Hi(Rational a, Rational b) => a >= b ? a : b;

    private readonly int _digits;
    private readonly Rational _pad;
    private readonly RationalInterval _pi;

    public IntervalEvaluator(int digits)
    {
        _digits = digits;
        _pad = new Rational(1, BigInteger.Pow(10, digits));
        var pi = RationalMath.Pi(digits);
        _pi = new(pi - _pad, pi + _pad);
    }

    internal RationalInterval Out(Rational lo, Rational hi)
    {
        var l = RationalMath.Round(lo, _digits);
        if (l != lo)
        {
            l -= _pad;
        }

        var u = RationalMath.Round(hi, _digits);
        if (u != hi)
        {
            u += _pad;
        }

        return new(l, u);
    }

    /// <summary>Encloses a value computed by <see cref="RationalMath"/> with absolute error below $10^{-d}$.</summary>
    private RationalInterval Approx(Rational lo, Rational hi) => Out(lo - _pad, hi + _pad);

    private static RationalInterval Point(Rational v) => new(v, v);

    public RationalInterval Evaluate(Expression e, IReadOnlyDictionary<string, RationalInterval> variables) => e switch
    {
        ConstantExpression c => Point(c.Value),
        VariableExpression v => variables.TryGetValue(v.Name, out var i) ? i
            : throw new NotSupportedException($"The kernel contains the free variable '{v.Name}'."),
        AddExpression a => Add(Evaluate(a.Left, variables), Evaluate(a.Right, variables)),
        SubtractExpression s => Add(Evaluate(s.Left, variables), Neg(Evaluate(s.Right, variables))),
        MultiplyExpression m => Mul(Evaluate(m.Left, variables), Evaluate(m.Right, variables)),
        DivideExpression d => Mul(Evaluate(d.Left, variables), Reciprocal(Evaluate(d.Right, variables))),
        NegateExpression n => Neg(Evaluate(n.Operand, variables)),
        PowerExpression p => Power(p, variables),
        FunctionExpression f => Function(f.FunctionName, f, variables),
        _ => throw new NotSupportedException($"No interval enclosure for {e.GetType().Name}."),
    };

    internal RationalInterval Add(RationalInterval a, RationalInterval b) => Out(a.Lower + b.Lower, a.Upper + b.Upper);

    internal static RationalInterval Neg(RationalInterval a) => new(-a.Upper, -a.Lower);

    internal RationalInterval Mul(RationalInterval a, RationalInterval b)
    {
        var p = new[] { a.Lower * b.Lower, a.Lower * b.Upper, a.Upper * b.Lower, a.Upper * b.Upper };
        return Out(p.Min(), p.Max());
    }

    internal RationalInterval Reciprocal(RationalInterval a)
    {
        if (a.Lower <= 0 && a.Upper >= 0)
        {
            throw new NotSupportedException("Division by an interval that contains 0.");
        }

        return Out(1 / a.Upper, 1 / a.Lower);
    }

    internal RationalInterval IntPower(RationalInterval a, int n)
    {
        if (n < 0)
        {
            return Reciprocal(IntPower(a, -n));
        }

        if (n == 0)
        {
            return Point(1);
        }

        var l = Rational.Pow(a.Lower, n);
        var u = Rational.Pow(a.Upper, n);
        if (n % 2 == 1 || a.Lower >= 0)
        {
            return Out(Lo(l, u), Hi(l, u));
        }

        if (a.Upper <= 0)
        {
            return Out(u, l);
        }

        return Out(Rational.Zero, Hi(l, u));
    }

    private RationalInterval Power(PowerExpression p, IReadOnlyDictionary<string, RationalInterval> variables)
    {
        var b = Evaluate(p.Base, variables);
        if (p.Exponent is ConstantExpression { Value: var q })
        {
            if (q.Denominator.IsOne && BigInteger.Abs(q.Numerator) < 10000)
            {
                return IntPower(b, (int)q.Numerator);
            }

            if (b.Lower < 0 || (b.Lower.IsZero && q.IsNegative))
            {
                throw new NotSupportedException("Non-integer power of an interval that is not positive.");
            }

            var l = RationalMath.Pow(b.Lower, q, _digits);
            var u = RationalMath.Pow(b.Upper, q, _digits);
            return q.IsPositive ? Approx(l, u) : Approx(u, l);
        }
        // b^e = exp(e ln b)
        return Exp(Mul(Evaluate(p.Exponent, variables), Ln(b)));
    }

    private RationalInterval Exp(RationalInterval a) => Approx(RationalMath.Exp(a.Lower, _digits), RationalMath.Exp(a.Upper, _digits));

    private RationalInterval Ln(RationalInterval a)
    {
        if (a.Lower <= 0)
        {
            throw new NotSupportedException("Logarithm of an interval that is not positive.");
        }

        return Approx(RationalMath.Ln(a.Lower, _digits), RationalMath.Ln(a.Upper, _digits));
    }

    private RationalInterval Function(string name, FunctionExpression f, IReadOnlyDictionary<string, RationalInterval> variables)
    {
        switch (name)
        {
            case "pi": return _pi;
            case "e": var e = RationalMath.E(_digits); return Approx(e, e);
        }
        return Apply(name, Evaluate(f.Argument, variables));
    }

    /// <summary>The enclosure of a function of one argument over an interval.</summary>
    internal RationalInterval Apply(string name, RationalInterval a)
    {
        switch (name)
        {
            case "exp": return Exp(a);
            case "ln" or "log": return Ln(a);
            case "sqrt":
                if (a.Lower < 0)
                {
                    throw new NotSupportedException("Square root of an interval with negative part.");
                }

                return Approx(RationalMath.Sqrt(a.Lower, _digits), RationalMath.Sqrt(a.Upper, _digits));
            case "abs":
                if (a.Lower >= 0)
                {
                    return a;
                }

                if (a.Upper <= 0)
                {
                    return Neg(a);
                }

                return new(Rational.Zero, Hi(-a.Lower, a.Upper));
            case "sin": return Trig(a, cosine: false);
            case "cos": return Trig(a, cosine: true);
            case "sinh": return Approx(RationalMath.Sinh(a.Lower, _digits), RationalMath.Sinh(a.Upper, _digits));
            case "tanh": return Approx(RationalMath.Tanh(a.Lower, _digits), RationalMath.Tanh(a.Upper, _digits));
            case "arctan" or "atan": return Approx(RationalMath.Atan(a.Lower, _digits), RationalMath.Atan(a.Upper, _digits));
            case "cosh":
                {
                    var l = RationalMath.Cosh(a.Lower, _digits);
                    var u = RationalMath.Cosh(a.Upper, _digits);
                    if (a.Lower <= 0 && a.Upper >= 0)
                    {
                        return Approx(Rational.One + _pad, Hi(l, u));
                    }

                    return Approx(Lo(l, u), Hi(l, u));
                }
            default: throw new NotSupportedException($"No interval enclosure for the function '{name}'.");
        }
    }

    /// <summary>Sine or cosine of an interval: values at the end points plus $\pm 1$ where an extremum $(k + \frac12)\pi$ (sine) or $k\pi$ (cosine) may lie inside.</summary>
    private RationalInterval Trig(RationalInterval a, bool cosine)
    {
        if (a.Width >= 2 * _pi.Lower)
        {
            return new(-1, 1);
        }

        Func<Rational, int, Rational> f = cosine ? RationalMath.Cos : RationalMath.Sin;
        var fl = f(a.Lower, _digits);
        var fu = f(a.Upper, _digits);
        var r = Approx(Lo(fl, fu), Hi(fl, fu));
        Rational lo = r.Lower, hi = r.Upper;
        Rational offset = cosine ? Rational.Zero : new Rational(1, 2);
        var k0 = (long)Rational.Floor(a.Lower / _pi.Upper - offset).Numerator - 1;
        var k1 = (long)Rational.Floor(a.Upper / _pi.Lower - offset).Numerator + 1;
        for (long k = Math.Min(k0, k1 - 4); k <= Math.Max(k1, k0 + 4); k++)
        {
            var m = k + offset;
            var tLo = m * (m >= 0 ? _pi.Lower : _pi.Upper);
            var tHi = m * (m >= 0 ? _pi.Upper : _pi.Lower);
            if (tHi < a.Lower || tLo > a.Upper)
            {
                continue;
            }

            if (k % 2 == 0)
            {
                hi = 1;
            }
            else
            {
                lo = -1;
            }
        }
        return new(Hi(lo, -1), Lo(hi, 1));
    }
}

/// <summary>Certified spectra of integral operators via a polynomial kernel and Weyl's perturbation inequality.</summary>
internal static class KernelSpectrumCertifier
{
    private static Rational Hi(Rational a, Rational b) => a >= b ? a : b;

    private static Rational Factorial(int n)
    {
        Rational f = Rational.One;
        for (int i = 2; i <= n; i++)
        {
            f *= i;
        }

        return f;
    }

    private static Rational Binomial(int n, int k) => Factorial(n) / (Factorial(k) * Factorial(n - k));

    internal static Rational[,] Moments(Rational a, Rational b, int size)
    {
        var m = new Rational[size, size];
        for (int i = 0; i < size; i++)
        {
            for (int j = 0; j < size; j++)
            {
                int k = i + j + 1;
                m[i, j] = (Rational.Pow(b, k) - Rational.Pow(a, k)) / k;
            }
        }

        return m;
    }

    private static Rational[,] Mul(Rational[,] a, Rational[,] b)
    {
        int n = a.GetLength(0), m = b.GetLength(1), l = a.GetLength(1);
        var c = new Rational[n, m];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < m; j++)
            {
                var s = Rational.Zero;
                for (int k = 0; k < l; k++)
                {
                    if (!a[i, k].IsZero && !b[k, j].IsZero)
                    {
                        s += a[i, k] * b[k, j];
                    }
                }

                c[i, j] = s;
            }
        }

        return c;
    }

    private static Rational[,] Transpose(Rational[,] a)
    {
        int n = a.GetLength(0), m = a.GetLength(1);
        var t = new Rational[m, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < m; j++)
            {
                t[j, i] = a[i, j];
            }
        }

        return t;
    }

    private static Rational Trace(Rational[,] a)
    {
        var s = Rational.Zero;
        for (int i = 0; i < a.GetLength(0); i++)
        {
            s += a[i, i];
        }

        return s;
    }

    private static Rational[,] Inverse(Rational[,] m) => FieldMath.Inverse(m) ?? throw new InvalidOperationException("Singular matrix.");

    /// <summary>Characteristic polynomial $\det(\lambda I - A)$ by the Berkowitz algorithm, coefficients from degree 0 upwards.</summary>
    private static Rational[] CharacteristicPolynomial(Rational[,] a)
        => [.. new AxiomSharp.LinearAlgebra.Matrix<Rational>(a).CharacteristicPolynomial<AxiomSharp.Core.Algebra.FieldOf<Rational>>().Coefficients];

    /// <summary>
    /// Number of roots $&gt; t$ (with multiplicity) of a polynomial whose roots are all real: by Descartes' rule of signs, which is exact
    /// for such polynomials, the number of sign changes of the coefficients of $p(t + \mu)$ after removing the roots $\mu = 0$.
    /// </summary>
    private static int RootsAbove(Rational[] p, Rational t)
    {
        var a = (Rational[])p.Clone();
        int n = a.Length - 1;
        if (!t.IsZero)
        {
            for (int i = 0; i < n; i++)
            {
                for (int j = n - 1; j >= i; j--)
                {
                    a[j] += t * a[j + 1];
                }
            }
        }

        int changes = 0, last = 0;
        foreach (var c in a)
        {
            int s = c.Numerator.Sign;
            if (s == 0)
            {
                continue;
            }

            if (last != 0 && s != last)
            {
                changes++;
            }

            last = s;
        }
        return changes;
    }

    /// <summary>Encloses the $k$-th largest root of an all-real-rooted polynomial, given that it exceeds $0$ and is at most <paramref name="hi"/>.</summary>
    private static RationalInterval KthRoot(Rational[] p, int k, Rational hi, Rational width, Rational giveUp)
    {
        var lo = Rational.Zero;
        while (hi - lo > width)
        {
            if (hi <= giveUp)
            {
                break;
            }

            var mid = RationalMath.Round((lo + hi) / 2, 40);
            if (mid <= lo || mid >= hi)
            {
                mid = (lo + hi) / 2;
            }

            if (RootsAbove(p, mid) >= k)
            {
                lo = mid;
            }
            else
            {
                hi = mid;
            }
        }
        return new(lo, hi);
    }

    private static Rational SqrtLower(Rational q, int digits)
    {
        if (q <= 0)
        {
            return Rational.Zero;
        }

        var s = RationalMath.Sqrt(q, digits);
        var step = new Rational(1, BigInteger.Pow(10, digits));
        while (s * s > q)
        {
            s -= step;
        }

        return s < 0 ? Rational.Zero : s;
    }

    internal static Rational SqrtUpper(Rational q, int digits)
    {
        if (q <= 0)
        {
            return Rational.Zero;
        }

        var s = RationalMath.Sqrt(q, digits);
        var step = new Rational(1, BigInteger.Pow(10, digits));
        while (s * s < q)
        {
            s += step;
        }

        return s;
    }

    /// <summary>Positive roots of an all-real-rooted polynomial, enclosed one by one while each enclosure widened by <paramref name="eps"/> stays positive.</summary>
    private static (List<RationalInterval> Certified, Rational Tail) PositiveRoots(Rational[] p, Rational bound, Rational eps, Rational width, string label)
    {
        var result = new List<RationalInterval>();
        int count = RootsAbove(p, Rational.Zero);
        var hi = bound;
        for (int k = 1; k <= count; k++)
        {
            var r = KthRoot(p, k, hi, width, eps);
            if (r.Lower - eps <= 0)
            {
                return (result, r.Upper + eps);
            }

            var enclosure = new RationalInterval(r.Lower - eps, r.Upper + eps);
            Steps.AddFormula($"Certified {label} {k}", $@"{LatexFormatter.Format(RationalMath.Round(enclosure.Lower, 12))} \le \lambda \le {LatexFormatter.Format(RationalMath.Round(enclosure.Upper, 12))}", approximate: true);
            result.Add(enclosure);
            hi = r.Upper;
        }
        return (result, eps);
    }

    /// <summary>
    /// Certifies the spectrum of $T$ from the polynomial kernel $K_n(x, y) = \sum c_{ij} x^i y^j$ with
    /// $\|T - T_n\| \le \varepsilon$: Weyl's inequality $|\lambda_k^\pm(T) - \lambda_k^\pm(T_n)| \le \varepsilon$ (self-adjoint) and
    /// $|s_k(T) - s_k(T_n)| \le \varepsilon$ (any compact operator).
    /// </summary>
    internal static SpectralEnclosure Certify(SpectralMethod method, Rational[,] c, Rational a, Rational b, Rational eps, bool symmetric, int digits)
    {
        int n = c.GetLength(0);
        var m = Moments(a, b, n);
        var width = eps.IsPositive ? eps / 16 : new Rational(1, BigInteger.Pow(10, digits));
        var kernel = Expression.Constant(0);
        var x = Expression.Variable("x");
        var y = Expression.Variable("y");
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                if (!c[i, j].IsZero)
                {
                    kernel += Expression.Constant(c[i, j]) * Expression.Pow(x, i) * Expression.Pow(y, j);
                }
            }
        }

        kernel = kernel.Simplify();
        Steps.AddValue("Error bound of the polynomial kernel", @"\varepsilon \ge \|K - K_n\|_{HS} \ge \|T - T_n\|", eps, approximate: true);

        var eigen = ImmutableArray<RationalInterval>.Empty;
        Rational remaining;
        // singular values: T_n^* T_n = Phi (C^T M C) Phi^*, its non-zero eigenvalues are those of (C^T M C) M
        var s = Mul(Mul(Transpose(c), m), c);
        var sm = Mul(s, m);
        var ps = CharacteristicPolynomial(sm);
        var bound2 = Hi(Rational.One, Trace(sm));
        var singular = new List<RationalInterval>();
        {
            int count = RootsAbove(ps, Rational.Zero);
            var hi = bound2;
            var width2 = eps.IsPositive ? eps * eps / 16 : width;
            for (int k = 1; k <= count; k++)
            {
                var r = KthRoot(ps, k, hi, width2, eps * eps);
                var lo = SqrtLower(r.Lower, digits) - eps;
                var up = SqrtUpper(r.Upper, digits) + eps;
                if (lo <= 0)
                {
                    if (k == 1)
                    {
                        singular.Add(new(Rational.Zero, up));
                    }

                    break;
                }
                singular.Add(new(lo, up));
                hi = r.Upper;
            }
            if (singular.Count == 0)
            {
                singular.Add(new(Rational.Zero, eps));
            }
        }
        var norm = singular[0];
        Steps.AddFormula("Certified operator norm", $@"{LatexFormatter.Format(RationalMath.Round(norm.Lower, 12))} \le \|T\| \le {LatexFormatter.Format(RationalMath.Round(norm.Upper, 12))}", approximate: true);
        if (singular[0].Lower.IsZero)
        {
            singular.Clear();
        }

        if (symmetric)
        {
            var cm = Mul(c, m);
            var p = CharacteristicPolynomial(cm);
            var bound = Hi(Rational.One, Trace(Mul(cm, cm)));
            var (pos, tailPos) = PositiveRoots(p, bound, eps, width, "positive eigenvalue");
            var reflected = p.Select((v, i) => i % 2 == 0 ? v : -v).ToArray(); // p(-lambda) up to sign
            var (neg, tailNeg) = PositiveRoots(reflected, bound, eps, width, "negative eigenvalue");
            eigen = [.. pos, .. neg.Select(r => new RationalInterval(-r.Upper, -r.Lower))];
            remaining = Hi(tailPos, tailNeg);
            Steps.AddValue("All further eigenvalues lie in [-R, R]", "R", remaining, approximate: true);
        }
        else
        {
            remaining = norm.Upper;
            Steps.Add("Non-symmetric kernel: only singular values and the norm are certified (|lambda| <= ||T||)");
        }
        return new SpectralEnclosure(method, symmetric, kernel, eps, eigen, remaining, [.. singular], norm);
    }

    // ---- kernels that are polynomial on both sides of the diagonal -------------------------------------------------------

    /// <summary>
    /// Replaces each $|c(x - y)|$ by $c(x - y)$ or $-c(x - y)$ on the half <paramref name="below"/> ($y &lt; x$) or above ($y &gt; x$) the diagonal.
    /// </summary>
    private static Expression ResolveDiagonal(Expression e, bool below)
    {
        if (e is FunctionExpression { FunctionName: KnownFunctions.Abs } f)
        {
            var terms = PolynomialExtractor.TryExtract(f.Argument, ["x", "y"], EvaluationContext.Empty);
            if (terms is { Count: 2 })
            {
                terms.TryGetValue([1, 0], out var cx);
                terms.TryGetValue([0, 1], out var cy);
                if (!cx.IsZero && cx == -cy)
                {
                    // |cx (x - y)| = |cx| (x - y) below the diagonal (x > y), |cx| (y - x) above
                    var sign = below ? Rational.Abs(cx) : -Rational.Abs(cx);
                    return Expression.Constant(sign) * (Expression.Variable("x") - Expression.Variable("y"));
                }
            }
        }
        var children = e.GetChildren();
        if (children.Count == 0)
        {
            return e;
        }

        var mapped = children.Select(ch => ResolveDiagonal(ch, below)).ToArray();
        return mapped.Where((ch, i) => !ReferenceEquals(ch, children[i])).Any() ? e.WithChildren(mapped) : e;
    }

    internal static (Rational[,] Below, Rational[,] Above)? DiagonalPieces(Expression kernel)
    {
        var below = PolynomialExtractor.TryExtract(ResolveDiagonal(kernel, true), ["x", "y"], EvaluationContext.Empty);
        var above = PolynomialExtractor.TryExtract(ResolveDiagonal(kernel, false), ["x", "y"], EvaluationContext.Empty);
        if (below is null || above is null)
        {
            return null;
        }

        int d = below.Keys.Concat(above.Keys).Select(k => Math.Max(k[0], k[1])).DefaultIfEmpty(0).Max();
        Rational[,] ToArray(Dictionary<int[], Rational> t)
        {
            var r = new Rational[d + 1, d + 1];
            for (int i = 0; i <= d; i++)
            {
                for (int j = 0; j <= d; j++)
                {
                    r[i, j] = Rational.Zero;
                }
            }

            foreach (var (k, v) in t)
            {
                r[k[0], k[1]] = v;
            }

            return r;
        }
        return (ToArray(below), ToArray(above));
    }

    /// <summary>$\int_a^b\!\int_a^x x^i y^j\,dy\,dx$ (the triangle below the diagonal).</summary>
    private static Rational LowerTriangle(Rational a, Rational b, int i, int j)
    {
        // int_a^b x^i (x^{j+1} - a^{j+1})/(j+1) dx
        var first = (Rational.Pow(b, i + j + 2) - Rational.Pow(a, i + j + 2)) / (i + j + 2);
        var second = Rational.Pow(a, j + 1) * (Rational.Pow(b, i + 1) - Rational.Pow(a, i + 1)) / (i + 1);
        return (first - second) / (j + 1);
    }

    private static Rational Square(Rational a, Rational b, int i, int j) =>
        (Rational.Pow(b, i + 1) - Rational.Pow(a, i + 1)) / (i + 1) * (Rational.Pow(b, j + 1) - Rational.Pow(a, j + 1)) / (j + 1);

    /// <summary>
    /// $L^2$ projection of a kernel that is polynomial below ($P$) and above ($Q$) the diagonal onto the polynomials of degree
    /// $\le n$ in each variable, with the exact error $\|K - K_n\|_{HS}^2 = \|K\|_{HS}^2 - 2\langle K, K_n\rangle + \|K_n\|_{HS}^2$.
    /// </summary>
    internal static (Rational[,] C, Rational ErrorSquared) Project(Rational[,] below, Rational[,] above, Rational a, Rational b, int degree, int digits)
    {
        int d = below.GetLength(0), n = degree + 1;
        Rational L(int i, int j) => LowerTriangle(a, b, i, j);
        Rational U(int i, int j) => Square(a, b, i, j) - LowerTriangle(a, b, i, j);
        var g = new Rational[n, n];
        for (int k = 0; k < n; k++)
        {
            for (int l = 0; l < n; l++)
            {
                var s = Rational.Zero;
                for (int i = 0; i < d; i++)
                {
                    for (int j = 0; j < d; j++)
                    {
                        if (!below[i, j].IsZero)
                        {
                            s += below[i, j] * L(i + k, j + l);
                        }

                        if (!above[i, j].IsZero)
                        {
                            s += above[i, j] * U(i + k, j + l);
                        }
                    }
                }

                g[k, l] = s;
            }
        }

        var norm2 = Rational.Zero;
        for (int i = 0; i < d; i++)
        {
            for (int j = 0; j < d; j++)
            {
                for (int k = 0; k < d; k++)
                {
                    for (int l = 0; l < d; l++)
                    {
                        if (!below[i, j].IsZero && !below[k, l].IsZero)
                        {
                            norm2 += below[i, j] * below[k, l] * L(i + k, j + l);
                        }

                        if (!above[i, j].IsZero && !above[k, l].IsZero)
                        {
                            norm2 += above[i, j] * above[k, l] * U(i + k, j + l);
                        }
                    }
                }
            }
        }

        var m = Moments(a, b, n);
        var mi = Inverse(m);
        var exact = Mul(Mul(mi, g), mi);
        // round to short dyadic numbers (keeps the later characteristic polynomials small); the error formula below stays exact
        var c = new Rational[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                c[i, j] = RationalMath.Round(exact[i, j], digits);
            }
        }

        var cross = Rational.Zero;
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                cross += c[i, j] * g[i, j];
            }
        }

        var err2 = norm2 - 2 * cross + Trace(Mul(Mul(Mul(Transpose(c), m), c), m));
        Steps.AddValue("Squared Hilbert-Schmidt norm of the kernel", @"\|K\|_{HS}^2", norm2);
        Steps.AddValue("Exact squared projection error", @"\|K - K_n\|_{HS}^2", err2, approximate: false);
        return (c, err2);
    }

    // ---- smooth kernels: Taylor polynomial with interval remainder ---------------------------------------------------------

    /// <summary>
    /// Taylor polynomial of total degree $N$ about $(c, c)$, $c = (a + b)/2$, with the rigorous bound
    /// $\sup|K - K_N| \le \sum_{p+q \le N} \rho_{pq} r^{p+q} + \sum_{p+q = N+1} \frac{r^{N+1}}{p!\,q!}\sup|\partial_x^p\partial_y^q K|$
    /// ($r = (b - a)/2$, $\rho_{pq}$ the radius of the enclosure of the rounded Taylor coefficient); the suprema come from interval
    /// arithmetic on a grid of boxes covering $[a, b]^2$.
    /// </summary>
    internal static (Rational[,] C, Rational SupError) Taylor(Expression kernel, Rational a, Rational b, int degree, bool symmetric, int digits, int boxes)
    {
        int nDeg = degree;
        var ev = new IntervalEvaluator(digits);
        var center = (a + b) / 2;
        var r = (b - a) / 2;
        var point = new Dictionary<string, RationalInterval> { ["x"] = new(center, center), ["y"] = new(center, center) };
        var boxList = new List<Dictionary<string, RationalInterval>>();
        var h = (b - a) / boxes;
        for (int i = 0; i < boxes; i++)
        {
            for (int j = 0; j < boxes; j++)
            {
                boxList.Add(new() { ["x"] = new(a + i * h, a + (i + 1) * h), ["y"] = new(a + j * h, a + (j + 1) * h) });
            }
        }

        var coeff = new Rational[nDeg + 1, nDeg + 1];
        for (int i = 0; i <= nDeg; i++)
        {
            for (int j = 0; j <= nDeg; j++)
            {
                coeff[i, j] = Rational.Zero;
            }
        }

        var radius = Rational.Zero;
        var remainder = Rational.Zero;
        // derivatives D[p][q] = d^p/dx^p d^q/dy^q K, for symmetric kernels only q <= p (D[q][p](c, c) = D[p][q](c, c))
        var column = kernel.Simplify();
        for (int p = 0; p <= nDeg + 1; p++)
        {
            if (p > 0)
            {
                column = column.DifferentiateStrict("x").Simplify();
            }

            var d = column;
            for (int q = 0; p + q <= nDeg + 1; q++)
            {
                if (q > 0)
                {
                    d = d.DifferentiateStrict("y").Simplify();
                }

                if (symmetric && q > p)
                {
                    break;
                }

                var scale = Factorial(p) * Factorial(q);
                int mult = symmetric && q != p ? 2 : 1;
                if (p + q <= nDeg)
                {
                    var iv = ev.Evaluate(d, point);
                    var mid = RationalMath.Round(iv.Midpoint / scale, digits);
                    var rad = Hi(iv.Upper / scale - mid, mid - iv.Lower / scale);
                    coeff[p, q] = mid;
                    if (symmetric)
                    {
                        coeff[q, p] = mid;
                    }

                    radius += mult * rad * Rational.Pow(r, p + q);
                }
                else
                {
                    var sup = boxList.Select(box => ev.Evaluate(d, box)).Select(iv => Hi(Rational.Abs(iv.Lower), Rational.Abs(iv.Upper))).Max();
                    remainder += mult * sup / scale * Rational.Pow(r, p + q);
                }
            }
        }
        Steps.AddValue("Taylor remainder bound", @"\sup|K - T_N K|", RationalMath.Round(remainder, 20), approximate: true);
        // expand sum_{p,q} t_pq (x - c)^p (y - c)^q into monomials
        var c = new Rational[nDeg + 1, nDeg + 1];
        for (int i = 0; i <= nDeg; i++)
        {
            for (int j = 0; j <= nDeg; j++)
            {
                c[i, j] = Rational.Zero;
            }
        }

        for (int p = 0; p <= nDeg; p++)
        {
            for (int q = 0; p + q <= nDeg; q++)
            {
                if (coeff[p, q].IsZero)
                {
                    continue;
                }

                for (int i = 0; i <= p; i++)
                {
                    for (int j = 0; j <= q; j++)
                    {
                        c[i, j] += coeff[p, q] * Binomial(p, i) * Rational.Pow(-center, p - i) * Binomial(q, j) * Rational.Pow(-center, q - j);
                    }
                }
            }
        }

        return (c, radius + remainder);
    }

    /// <summary>
    /// Proves $K(x, y) = K(y, x)$: equal canonical forms (commutative sums and products sorted, the argument $u - v$ of an even function
    /// or even power ordered) or a difference that simplifies to $0$. A <c>false</c> result only means that no proof was found.
    /// </summary>
    internal static bool IsSymmetric(Expression kernel)
    {
        var swapped = kernel.Substitute("x", Expression.Variable("__swap")).Substitute("y", Expression.Variable("x")).Substitute("__swap", Expression.Variable("y"));
        if (ExpressionText.Key(Canonical(swapped)) == ExpressionText.Key(Canonical(kernel)))
        {
            return true;
        }

        try { return (kernel - swapped).Simplify() is ConstantExpression { Value.IsZero: true }; }
        catch (Exception) { return false; }
    }

    private static void Flatten(Expression e, bool sum, List<Expression> into, ref bool negative)
    {
        if (sum && e is AddExpression a) { Flatten(a.Left, sum, into, ref negative); Flatten(a.Right, sum, into, ref negative); }
        else if (!sum && e is MultiplyExpression m) { Flatten(m.Left, sum, into, ref negative); Flatten(m.Right, sum, into, ref negative); }
        else if (!sum && e is NegateExpression n) { negative = !negative; Flatten(n.Operand, sum, into, ref negative); }
        else
        {
            into.Add(Canonical(e));
        }
    }

    /// <summary>Orders $u - v$ (and $-w$) inside an even function: $f(u - v) = f(v - u)$.</summary>
    private static Expression EvenArgument(Expression arg)
    {
        if (arg is NegateExpression n)
        {
            return n.Operand;
        }

        if (arg is SubtractExpression s && string.CompareOrdinal(ExpressionText.Key(s.Left), ExpressionText.Key(s.Right)) > 0)
        {
            return new SubtractExpression(s.Right, s.Left);
        }

        return arg;
    }

    private static Expression Canonical(Expression e)
    {
        switch (e)
        {
            case AddExpression or MultiplyExpression:
                {
                    bool sum = e is AddExpression;
                    var parts = new List<Expression>();
                    bool negative = false;
                    Flatten(e, sum, parts, ref negative);
                    if (!sum)
                    {
                        // (u - v) -> (v - u) flips the sign; track it in the overall sign of the product
                        var flipped = parts.Select(EvenArgument).ToList();
                        for (int i = 0; i < parts.Count; i++)
                        {
                            if (parts[i] is SubtractExpression && !ReferenceEquals(parts[i], flipped[i]))
                            {
                                negative = !negative;
                            }
                        }

                        parts = flipped;
                    }
                    parts.Sort((u, v) => string.CompareOrdinal(ExpressionText.Key(u), ExpressionText.Key(v)));
                    var product = parts.Skip(1).Aggregate(parts[0], (acc, t) => sum ? new AddExpression(acc, t) : new MultiplyExpression(acc, t));
                    return negative ? new NegateExpression(product) : product;
                }
            case FunctionExpression { FunctionName: KnownFunctions.Cos or KnownFunctions.Cosh or KnownFunctions.Abs } f:
                return new FunctionExpression(f.FunctionName, EvenArgument(Canonical(f.Argument)));
            case PowerExpression { Exponent: ConstantExpression { Value: var q } } p when q.Denominator.IsOne && q.Numerator.IsEven:
                return new PowerExpression(EvenArgument(Canonical(p.Base)), p.Exponent);
        }
        var children = e.GetChildren();
        return children.Count == 0 ? e : e.WithChildren([.. children.Select(Canonical)]);
    }
}
