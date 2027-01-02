using System.Collections.Concurrent;
using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>A closed interval with <c>double</c> endpoints that are always rounded outwards, so it contains the exact result.</summary>
internal readonly record struct Bounds(double Lo, double Hi)
{
    public static readonly Bounds All = new(double.NegativeInfinity, double.PositiveInfinity), Zero = new(0, 0), One = new(1, 1);

    public bool HasZero => Lo <= 0 && Hi >= 0;
    private bool IsZero => Lo == 0 && Hi == 0;
    public int Sign => Lo > 0 ? 1 : Hi < 0 ? -1 : 0;
    public double Width => Hi - Lo;
    public bool IsFinite => double.IsFinite(Lo) && double.IsFinite(Hi);
    public double Middle => Lo + (Hi - Lo) / 2;
    public bool Contains(Bounds b) => Lo <= b.Lo && b.Hi <= Hi;

    private static double Down(double v) => double.IsNaN(v) ? double.NegativeInfinity : Math.BitDecrement(v);
    private static double Up(double v) => double.IsNaN(v) ? double.PositiveInfinity : Math.BitIncrement(v);

    /// <summary>Encloses a number known up to <paramref name="error"/>.</summary>
    public static Bounds Around(Rational v, double error = 0)
    {
        double d = v.ToDouble();    // quotient of two rounded numbers: less than 2 units in the last place away
        if (error == 0 && Exact(d) is { } e && e == v)
        {
            return new(d, d);
        }

        return new(Down(Down(Down(d)) - error), Up(Up(Up(d)) + error));
    }

    /// <summary>The double as a fraction without any rounding.</summary>
    public static Rational? Exact(double d)
    {
        if (!double.IsFinite(d))
        {
            return null;
        }

        if (d == Math.Truncate(d) && Math.Abs(d) < 1e15)
        {
            return new Rational((long)d);
        }

        long bits = BitConverter.DoubleToInt64Bits(d);
        int e = (int)(bits >> 52 & 0x7FF);
        long m = bits & 0xFFFFFFFFFFFFFL;
        if (e == 0)
        {
            e = 1;
        }
        else
        {
            m |= 1L << 52;
        }

        if (bits < 0)
        {
            m = -m;
        }

        e -= 1075;
        return e >= 0 ? new Rational((BigInteger)m << e) : new Rational(m, BigInteger.One << -e);
    }

    public static Bounds operator -(Bounds a) => new(-a.Hi, -a.Lo);

    public static Bounds operator +(Bounds a, Bounds b)
        => a.IsZero ? b : b.IsZero ? a : new(Down(a.Lo + b.Lo), Up(a.Hi + b.Hi));

    public static Bounds operator -(Bounds a, Bounds b) => a + -b;

    // 0 times an infinite endpoint is 0: the endpoint stands for arbitrarily large finite values
    private static double P(double a, double b) => a == 0 || b == 0 ? 0 : a * b;

    public static Bounds operator *(Bounds a, Bounds b)
    {
        // the fields are compared directly: record equality dominates the integrators without inlining
        if (a.IsZero || b.IsZero)
        {
            return Zero;
        }

        if (a.Lo == 1 && a.Hi == 1)
        {
            return b;
        }

        if (b.Lo == 1 && b.Hi == 1)
        {
            return a;
        }

        double p = P(a.Lo, b.Lo), q = P(a.Lo, b.Hi), r = P(a.Hi, b.Lo), s = P(a.Hi, b.Hi);
        double lo = Math.Min(Math.Min(p, q), Math.Min(r, s)), hi = Math.Max(Math.Max(p, q), Math.Max(r, s));
        // a zero endpoint that comes from a zero factor is exact
        bool zero = a.Lo == 0 || a.Hi == 0 || b.Lo == 0 || b.Hi == 0;
        return new(lo == 0 && zero && (a.Lo >= 0 && b.Lo >= 0 || a.Hi <= 0 && b.Hi <= 0) ? 0 : Down(lo),
                   hi == 0 && zero && (a.Lo >= 0 && b.Hi <= 0 || a.Hi <= 0 && b.Lo >= 0) ? 0 : Up(hi));
    }

    /// <summary>The reciprocals of the non-zero members; <c>null</c> for the interval $[0,0]$.</summary>
    public Bounds? Reciprocal()
    {
        if (Lo == 0 && Hi == 0)
        {
            return null;
        }

        if (Lo < 0 && Hi > 0)
        {
            return All;
        }

        double lo = Hi == 0 ? double.NegativeInfinity : double.IsInfinity(Hi) ? 0 : Down(1 / Hi);
        double hi = Lo == 0 ? double.PositiveInfinity : double.IsInfinity(Lo) ? 0 : Up(1 / Lo);
        return new(Lo >= 0 ? Math.Max(lo, 0) : lo, Hi <= 0 ? Math.Min(hi, 0) : hi);
    }

    public Bounds? Meet(Bounds b)
    {
        double lo = Math.Max(Lo, b.Lo), hi = Math.Min(Hi, b.Hi);
        return lo <= hi ? new(lo, hi) : null;
    }

    public Bounds Hull(Bounds b) => new(Math.Min(Lo, b.Lo), Math.Max(Hi, b.Hi));

    public Bounds Abs() => Lo >= 0 ? this : Hi <= 0 ? -this : new(0, Math.Max(-Lo, Hi));

    public Bounds Pow(int n)
    {
        if (n == 0)
        {
            return One;
        }

        var b = n % 2 == 0 ? Abs() : this;
        return new(Power(b.Lo, n).Lo, Power(b.Hi, n).Hi);
    }

    private static Bounds Power(double v, int n)
    {
        if (v == 0 || double.IsInfinity(v)) { double p = Math.Pow(v, n); return new(p, p); }
        Bounds r = One, s = new(v, v);
        for (; n > 0; n >>= 1, s *= s)
        {
            if ((n & 1) == 1)
            {
                r *= s;
            }
        }

        return r;
    }

    // ---- elementary functions: point values by RationalMath (absolute error below 10^-Digits), monotone pieces between them ----

    internal const int Digits = 25;
    internal const double Error = 1e-25;
    public static readonly Bounds Pi = Around(RationalMath.Pi(Digits), Error);

    public Bounds Monotone(Func<double, Bounds> f) => new(f(Lo).Lo, f(Hi).Hi);
    public Bounds Falling(Func<double, Bounds> f) => new(f(Hi).Lo, f(Lo).Hi);

    public static Bounds ExpAt(double x)
    {
        if (x == 0)
        {
            return One;
        }

        if (x > 709)
        {
            return new(double.MaxValue / 8, double.PositiveInfinity);
        }

        if (x < -700)
        {
            return new(0, 1e-300);
        }

        var v = Around(RationalMath.Exp(Exact(Math.Abs(x))!.Value, Digits), Error);
        return x > 0 ? v : v.Reciprocal()!.Value;      // the reciprocal keeps the relative accuracy of small values
    }

    public static Bounds LnAt(double x) => x <= 0 ? new(double.NegativeInfinity, double.NegativeInfinity)
        : double.IsPositiveInfinity(x) ? new(double.PositiveInfinity, double.PositiveInfinity)
        : x == 1 ? Zero : Around(RationalMath.Ln(Exact(x)!.Value, Digits), Error);

    /// <summary>Encloses $\operatorname{erf} x = \frac{2}{\sqrt\pi}\, e^{-x^2} \sum_{n \ge 0} \frac{2^n x^{2n+1}}{1 \cdot 3 \cdots (2n+1)}$.
    /// All terms have the sign of $x$, so nothing cancels; once each term is less than half the previous one, the omitted
    /// ones add up to less than the last one.</summary>
    public static Bounds ErfAt(double x)
    {
        if (x == 0)
        {
            return Zero;
        }

        if (x < 0)
        {
            return -ErfAt(-x);
        }

        // 1 - erf 6 < 1e-16, less than the gap below 1
        if (x >= 6)
        {
            return new(Math.BitDecrement(1.0), 1);
        }

        var at = new Bounds(x, x);
        var twice = new Bounds(2, 2) * at * at;
        Bounds term = at, sum = at;
        for (int n = 1; n < 500; n++)
        {
            term = term * twice * Around(new Rational(1, 2 * n + 1));
            sum += term;
            if (twice.Hi < n && term.Hi <= 1e-18 * sum.Lo)
            {
                break;
            }
        }

        sum += new Bounds(0, term.Hi);
        var square = at * at;
        var bell = new Bounds(ExpAt(-square.Hi).Lo, ExpAt(-square.Lo).Hi);
        var result = new Bounds(2, 2) * Pi.Monotone(v => RootAt(v, 2)).Reciprocal()!.Value * bell * sum;
        return result.Meet(new(0, 1)) ?? new(1, 1);
    }

    public static Bounds AtanAt(double x) => x == 0 ? Zero
        : double.IsInfinity(x) || Math.Abs(x) > 1e15 ? x > 0 ? new(1.57, Pi.Hi / 2) : new(-Pi.Hi / 2, -1.57)
        : Around(RationalMath.Atan(Exact(x)!.Value, Digits), Error);

    // ln(|x| + sqrt(x^2 + 1)), odd; both terms are positive, so nothing cancels
    public static Bounds ArsinhAt(double x)
    {
        if (x == 0 || double.IsInfinity(x))
        {
            return new(x, x);
        }

        var a = Around(Exact(Math.Abs(x))!.Value);
        var square = a * a + One;
        var sum = a + new Bounds(RootAt(square.Lo, 2).Lo, RootAt(square.Hi, 2).Hi);
        var value = new Bounds(LnAt(sum.Lo).Lo, LnAt(sum.Hi).Hi);
        return x > 0 ? value : -value;
    }

    // ln(x + sqrt((x - 1)(x + 1))) for x >= 1
    public static Bounds ArcoshAt(double x)
    {
        if (x <= 1)
        {
            return Zero;
        }

        if (double.IsPositiveInfinity(x))
        {
            return new(x, x);
        }

        var a = Around(Exact(x)!.Value);
        var product = (a - One) * (a + One);
        var sum = a + new Bounds(RootAt(Math.Max(0, product.Lo), 2).Lo, RootAt(product.Hi, 2).Hi);
        return new(Math.Max(0, LnAt(sum.Lo).Lo), LnAt(sum.Hi).Hi);
    }

    public static Bounds ArtanhAt(double x)
    {
        if (x == 0)
        {
            return Zero;
        }

        if (Math.Abs(x) >= 1)
        {
            return x > 0 ? new(double.PositiveInfinity, double.PositiveInfinity) : new(double.NegativeInfinity, double.NegativeInfinity);
        }

        var r = Exact(x)!.Value;
        return Around(RationalMath.Ln((1 + r) / (1 - r), Digits), Error) * new Bounds(0.5, 0.5);
    }

    public static Bounds AsinAt(double x) => x == 0 ? Zero : Around(RationalMath.Asin(Exact(x)!.Value, Digits), Error);

    public static Bounds RootAt(double x, int k)
    {
        if (x == 0 || x == 1 || double.IsInfinity(x))
        {
            return new(x, x);
        }
        // scaled by a power of 2^k, so that the absolute error is a relative one
        int shift = (int)Math.Floor(Math.Log2(x) / k);
        var r = Around(RationalMath.Root(Exact(x)!.Value / Rational.Pow(2, shift * k), k, Digits), Error);
        return new(Math.Max(0, Down(Math.ScaleB(r.Lo, shift))), Up(Math.ScaleB(r.Hi, shift)));
    }

    /// <summary>The range of $\cos$ on the interval.</summary>
    public Bounds Cos()
    {
        if (!IsFinite || Width >= 6.2831 || Math.Max(Math.Abs(Lo), Math.Abs(Hi)) > 1e9)
        {
            return new(-1, 1);
        }

        if (Lo == 0 && Hi == 0)
        {
            return One;
        }

        Bounds turns = this * (Pi + Pi).Reciprocal()!.Value, half = turns - new Bounds(0.5, 0.5);
        var ends = Point(Lo).Hull(Point(Hi));
        return new(Math.Ceiling(half.Lo) <= Math.Floor(half.Hi) ? -1 : Math.Max(-1, ends.Lo), Math.Ceiling(turns.Lo) <= Math.Floor(turns.Hi) ? 1 : Math.Min(1, ends.Hi));
        static Bounds Point(double x) => Around(RationalMath.Cos(Exact(x)!.Value, Digits), Error);
    }

    /// <summary>The range of $\sin$ on the interval.</summary>
    public Bounds Sin()
    {
        if (!IsFinite || Width >= 6.2831 || Math.Max(Math.Abs(Lo), Math.Abs(Hi)) > 1e9)
        {
            return new(-1, 1);
        }

        if (Lo == 0 && Hi == 0)
        {
            return Zero;
        }

        Bounds t = this * (Pi + Pi).Reciprocal()!.Value, up = t - new Bounds(0.25, 0.25), down = t + new Bounds(0.25, 0.25);
        var ends = Point(Lo).Hull(Point(Hi));
        return new(Math.Ceiling(down.Lo) <= Math.Floor(down.Hi) ? -1 : Math.Max(-1, ends.Lo), Math.Ceiling(up.Lo) <= Math.Floor(up.Hi) ? 1 : Math.Min(1, ends.Hi));
        static Bounds Point(double x) => x == 0 ? Zero : Around(RationalMath.Sin(Exact(x)!.Value, Digits), Error);
    }
}

/// <summary>
/// Taylor coefficients $c_k = f^{(k)}/k!$ of an expression, each enclosed for all points of an interval at once (automatic differentiation in
/// interval arithmetic).
/// </summary>
/// <param name="C">The enclosures $c_0, c_1, \dots$; they hold at every point of the interval where $f$ is defined.</param>
/// <param name="Smooth">$f$ is proved to be defined and continuous on the whole interval, and differentiable except where an enclosure is infinite.</param>
internal sealed record IntervalJet(Bounds[] C, bool Smooth)
{
    public Bounds this[int k] => C[k];

    /// <summary>The expression uses a function or symbol that the interval arithmetic does not know.</summary>
    internal sealed class UnknownFunctionException(string name) : NotSupportedException($"No interval arithmetic for '{name}'.");

    // ranges of the other variables while a box is enclosed (several unknowns)
    [ThreadStatic] private static IReadOnlyDictionary<string, Bounds>? box;

    /// <summary>Encloses $f$ and its derivatives in $x$ while the other variables range over <paramref name="others"/>.</summary>
    public static IntervalJet? Of(Expression e, string x, Bounds X, int order, IReadOnlyDictionary<string, Bounds> others)
    {
        var old = box;
        box = others;
        try { return Of(e, x, X, order); }
        finally { box = old; }
    }

    private static IntervalJet Constant(Bounds v, int order)
    {
        var c = new Bounds[order + 1];
        c[0] = v;
        return new(c, true);
    }

    // all higher coefficients unknown
    private static IntervalJet Rough(Bounds v, int order, bool smooth)
    {
        var c = new Bounds[order + 1];
        Array.Fill(c, Bounds.All);
        c[0] = v;
        return new(c, smooth);
    }

    /// <summary>Encloses $f$ and its derivatives on $X$; <c>null</c> if $f$ is defined nowhere on $X$.</summary>
    /// <exception cref="UnknownFunctionException">No enclosure is known for a part of the expression.</exception>
    public static IntervalJet? Of(Expression e, string x, Bounds X, int order)
    {
        switch (e)
        {
            case ConstantExpression c: return Constant(Bounds.Around(c.Value), order);
            case VariableExpression v when v.Name == x:
                {
                    var j = Constant(X, order);
                    if (order > 0)
                    {
                        j.C[1] = Bounds.One;
                    }

                    return j;
                }
            case VariableExpression v when box is not null && box.TryGetValue(v.Name, out var held): return Constant(held, order);
            case NegateExpression n: return Of(n.Operand, x, X, order) is { } a ? a with { C = Array.ConvertAll(a.C, v => -v) } : null;
            case AddExpression s: return Of(s.Left, x, X, order) is { } l && Of(s.Right, x, X, order) is { } r ? Sum(l, r) : null;
            case SubtractExpression s:
                return Of(s.Left, x, X, order) is { } minuend && Of(s.Right, x, X, order) is { } q ? Sum(minuend, q with { C = Array.ConvertAll(q.C, v => -v) }) : null;
            case MultiplyExpression m:
                {
                    if (m.Left.Equals(m.Right))
                    {
                        return Of(m.Left, x, X, order) is { } b ? Power(b, 2) : null;
                    }

                    if (Of(m.Left, x, X, order) is not { } u || Of(m.Right, x, X, order) is not { } w)
                    {
                        return null;
                    }

                    var product = Product(u, w);
                    if (!X.IsFinite)
                    {
                        product.C[0] = Monotone(m, x, X, product);
                    }

                    return product;
                }
            case DivideExpression d:
                {
                    if (Of(d.Left, x, X, order) is not { } u || Of(d.Right, x, X, order) is not { } w || Inverse(w) is not { } inverse)
                    {
                        return null;
                    }

                    var quotient = Product(u, inverse);
                    if (!X.IsFinite)
                    {
                        quotient.C[0] = Monotone(d, x, X, quotient);
                    }

                    return quotient;
                }
            case PowerExpression p: return Power(p, x, X, order);
            case FunctionExpression f: return Function(f, x, X, order);
            default: throw new UnknownFunctionException(e.ToString()!);
        }
    }

    private static IntervalJet Sum(IntervalJet a, IntervalJet b)
    {
        var c = new Bounds[a.C.Length];
        for (int k = 0; k < c.Length; k++)
        {
            c[k] = a.C[k] + b.C[k];
        }

        return new(c, a.Smooth && b.Smooth);
    }

    private static IntervalJet Product(IntervalJet a, IntervalJet b)
    {
        var c = new Bounds[a.C.Length];
        for (int k = 0; k < c.Length; k++)
        {
            for (int i = 0; i <= k; i++)
            {
                c[k] += a.C[i] * b.C[k - i];
            }
        }

        return new(c, a.Smooth && b.Smooth);
    }

    private static IntervalJet? Inverse(IntervalJet a)
    {
        if (a.C[0].Reciprocal() is not { } r)
        {
            return null;
        }

        if (a.C[0].HasZero)
        {
            return Rough(r, a.C.Length - 1, false);
        }

        var c = new Bounds[a.C.Length];
        c[0] = r;
        for (int k = 1; k < c.Length; k++)
        {
            for (int i = 1; i <= k; i++)
            {
                c[k] += a.C[i] * c[k - i];
            }

            c[k] = -(c[k] * r);
        }
        return new(c, a.Smooth);
    }

    private static IntervalJet Power(IntervalJet a, int n)
    {
        var r = a;
        if (n == 0)
        {
            return Constant(Bounds.One, a.C.Length - 1) with { Smooth = a.Smooth };
        }

        for (int i = 1; i < n; i++)
        {
            r = Product(r, a);
            r.C[0] = a.C[0].Pow(i + 1);
            if (r.C.Length > 1)
            {
                r.C[1] = a.C[0].Pow(i) * new Bounds(i + 1, i + 1) * a.C[1];
            }
        }
        return r;
    }

    private static IntervalJet? Power(PowerExpression p, string x, Bounds X, int order)
    {
        if (p.Exponent is not ConstantExpression { Value: var k })
        {
            // a^b = exp(b ln a) for a > 0
            if (Of(p.Base, x, X, order) is not { } a || Of(p.Exponent, x, X, order) is not { } b || Ln(a) is not { } ln)
            {
                return null;
            }

            if (a.C[0].Lo <= 0)
            {
                return Rough(new(0, double.PositiveInfinity), order, false).Anything();
            }

            return Exp(Product(ln, b));
        }
        if (Of(p.Base, x, X, order) is not { } u)
        {
            return null;
        }

        if (k.IsInteger)
        {
            if (BigInteger.Abs(k.Numerator) > 64)
            {
                throw new UnknownFunctionException(p.ToString()!);
            }

            int n = (int)k.Numerator;
            var positive = Power(u, Math.Abs(n));
            return n >= 0 ? positive : Inverse(positive);
        }
        // u^(m/q) for u >= 0 (u > 0 for a negative exponent)
        if (k.Denominator > 64 || BigInteger.Abs(k.Numerator) > 256)
        {
            throw new UnknownFunctionException(p.ToString()!);
        }

        int m = (int)k.Numerator, q = (int)k.Denominator;
        if (u.C[0].Lo < 0 && !k.Denominator.IsEven)
        {
            return Rough(Bounds.All, order, false);     // the sign convention for odd roots is left open
        }

        return Root(u, Math.Abs(m), q) is not { } root ? null : m > 0 ? root : Inverse(root);
    }

    private IntervalJet Anything() { C[0] = Bounds.All; return this; }

    // u^(m/q) with m, q > 0
    private static IntervalJet? Root(IntervalJet u, int m, int q)
    {
        if (u.C[0].Hi < 0)
        {
            return null;
        }

        bool inside = u.C[0].Lo >= 0;
        var b = new Bounds(Math.Max(0, u.C[0].Lo), u.C[0].Hi);
        var c = new Bounds[u.C.Length];
        c[0] = b.Monotone(v => Bounds.RootAt(v, q)).Pow(m);
        var a = new Rational(m, q);
        if (b.Lo == 0)
        {
            Array.Fill(c, Bounds.All, 1, c.Length - 1);
            // first derivative a u^(a-1) u' with a factor in (0, infinity]
            if (c.Length > 1 && u.C[1].Sign != 0)
            {
                c[1] = (a < Rational.One ? new Bounds(b.Hi == 0 ? double.PositiveInfinity : (b.Monotone(v => Bounds.RootAt(v, q)).Pow(q - m).Reciprocal() ?? Bounds.All).Lo, double.PositiveInfinity)
                                         : new Bounds(0, double.PositiveInfinity)) * Bounds.Around(a) * u.C[1];
            }

            return new(c, inside && u.Smooth);
        }
        // u c' = a u' c
        var inverse = b.Reciprocal()!.Value;
        for (int k = 1; k < c.Length; k++)
        {
            for (int i = 1; i <= k; i++)
            {
                c[k] += Bounds.Around(a * i - (k - i)) * u.C[i] * c[k - i];
            }

            c[k] = c[k] * inverse * Bounds.Around(new Rational(1, k));
        }
        return new(c, u.Smooth);
    }

    private static IntervalJet Exp(IntervalJet u)
    {
        var c = new Bounds[u.C.Length];
        c[0] = u.C[0].Monotone(v => double.IsNegativeInfinity(v) ? Bounds.Zero : Bounds.ExpAt(v));
        for (int k = 1; k < c.Length; k++)
        {
            for (int i = 1; i <= k; i++)
            {
                c[k] += new Bounds(i, i) * u.C[i] * c[k - i];
            }

            c[k] *= Bounds.Around(new Rational(1, k));
        }
        return new(c, u.Smooth);
    }

    // log_b u = ln u / ln b
    private static IntervalJet? LnBase(IntervalJet u, int b, int order)
        => Ln(u) is { } numerator && Ln(Constant(new Bounds(b, b), order)) is { } ofBase && Inverse(ofBase) is { } inverse
            ? Product(numerator, inverse) : null;

    private static IntervalJet? Ln(IntervalJet u)
    {
        if (u.C[0].Hi <= 0)
        {
            return null;
        }

        var b = new Bounds(Math.Max(0, u.C[0].Lo), u.C[0].Hi);
        return Integrated(b.Monotone(Bounds.LnAt), u, Inverse(u with { C = [b, .. u.C.AsSpan(1)] })!, u.C[0].Lo > 0);
    }

    // f(u) from its value and f'(u)
    private static IntervalJet Integrated(Bounds value, IntervalJet u, IntervalJet outer, bool smooth)
    {
        var c = new Bounds[u.C.Length];
        c[0] = value;
        for (int k = 1; k < c.Length; k++)
        {
            for (int i = 1; i <= k; i++)
            {
                c[k] += new Bounds(i, i) * u.C[i] * outer.C[k - i];
            }

            c[k] *= Bounds.Around(new Rational(1, k));
        }
        return new(c, smooth && u.Smooth);
    }

    // W' = e^(-W)/(1+W): the coefficient k of W needs those of W' below k only
    private static IntervalJet? Lambert(IntervalJet u, bool lower)
    {
        double branch = -Bounds.ExpAt(-1).Hi;
        double lo = Math.Max(u.C[0].Lo, branch), hi = lower ? Math.Min(u.C[0].Hi, 0) : u.C[0].Hi;
        if (lo > hi || lower && lo >= 0)
        {
            return null;
        }

        Bounds At(double v) => double.IsPositiveInfinity(v) ? new(v, v)
            : lower && v >= 0 ? new(double.NegativeInfinity, double.NegativeInfinity)
            : Bounds.Around(RationalMath.Lambert(Bounds.Exact(v)!.Value, Bounds.Digits, lower, clamp: true), Bounds.Error);
        var domain = new Bounds(lo, hi);
        int order = u.C.Length - 1;
        var w = Rough(lower ? domain.Falling(At) : domain.Monotone(At), order, u.Smooth && u.C[0] == domain);
        Array.Fill(w.C, Bounds.Zero, 1, order);
        for (int k = 1; k <= order; k++)
        {
            var negated = w with { C = Array.ConvertAll(w.C, v => -v) };
            if (Inverse(Sum(Constant(Bounds.One, order), w)) is not { } inverse || Sum(Constant(Bounds.One, order), w).C[0].HasZero)
            {
                // infinite slope at the branch point; W_0 increases and W_-1 decreases
                var rough = Rough(w.C[0], order, w.Smooth);
                if (u.C[1].Sign != 0)
                {
                    var factor = lower ? new Bounds(double.NegativeInfinity, 0) : new Bounds(0, double.PositiveInfinity);
                    rough.C[1] = factor * u.C[1];
                }

                return rough;
            }

            var slope = Product(Exp(negated), inverse);
            for (int i = 1; i <= k; i++)
            {
                w.C[k] += new Bounds(i, i) * u.C[i] * slope.C[k - i];
            }

            w.C[k] *= Bounds.Around(new Rational(1, k));
        }

        return w;
    }

    private static (IntervalJet Sin, IntervalJet Cos) SinCos(IntervalJet u)
    {
        Bounds[] s = new Bounds[u.C.Length], c = new Bounds[u.C.Length];
        (s[0], c[0]) = (u.C[0].Sin(), u.C[0].Cos());
        for (int k = 1; k < s.Length; k++)
        {
            for (int i = 1; i <= k; i++)
            {
                var w = new Bounds(i, i) * u.C[i];
                s[k] += w * c[k - i];
                c[k] -= w * s[k - i];
            }
            var inverse = Bounds.Around(new Rational(1, k));
            (s[k], c[k]) = (s[k] * inverse, c[k] * inverse);
        }
        return (new(s, u.Smooth), new(c, u.Smooth));
    }

    private static IntervalJet? Function(FunctionExpression f, string x, Bounds X, int order)
    {
        var name = f.FunctionName.ToLowerInvariant();
        if (name == "pi" && f.Argument.IsOne)
        {
            return Constant(Bounds.Pi, order);
        }

        if (name == "e" && f.Argument.IsOne)
        {
            return Constant(Bounds.ExpAt(1), order);
        }

        return Of(f.Argument, x, X, order) is { } u ? Apply(name, f.FunctionName, u, order) : null;
    }

    // name(u) for a function of one argument
    private static IntervalJet? Apply(string name, string written, IntervalJet u, int order)
    {
        var one = Constant(Bounds.One, order);
        IntervalJet Scale(IntervalJet a, double s) => a with { C = Array.ConvertAll(a.C, v => v * new Bounds(s, s)) };
        switch (name)
        {
            case "exp": return Exp(u);
            case "ln" or "log": return Ln(u);
            case "log10": return LnBase(u, 10, order);
            case "log2": return LnBase(u, 2, order);
            case "sin": return SinCos(u).Sin;
            case "cos": return SinCos(u).Cos;
            case "sqrt": return Root(u, 1, 2);
            case "tan" or "sec":
                {
                    var (s, c) = SinCos(u);
                    if (Inverse(c) is not { } i)
                    {
                        return null;
                    }

                    return name == "sec" ? i : i.Smooth && u.C[0].IsFinite ? Integrated(u.C[0].Monotone(v => new Bounds(v, v).Sin() * (new Bounds(v, v).Cos().Reciprocal() ?? Bounds.All)), u, Power(i, 2), true) : Product(s, i);
                }
            case "cot" or "csc":
                {
                    var (s, c) = SinCos(u);
                    return Inverse(s) is not { } i ? null : name == "csc" ? i : Product(c, i);
                }
            case "sinh" or "cosh" or "tanh":
                {
                    var (p, m) = (Exp(u), Exp(Scale(u, -1)));
                    var (sinh, cosh) = (Scale(Sum(p, Scale(m, -1)), 0.5), Scale(Sum(p, m), 0.5));
                    static Bounds SinhAt(double v) => (Edge(v) - Edge(-v)) * new Bounds(0.5, 0.5);
                    static Bounds Edge(double v) => double.IsNegativeInfinity(v) ? Bounds.Zero : double.IsPositiveInfinity(v) ? new(double.PositiveInfinity, double.PositiveInfinity) : Bounds.ExpAt(v);
                    sinh.C[0] = u.C[0].Monotone(SinhAt);
                    var abs = u.C[0].Abs();
                    cosh.C[0] = new(Math.Max(1, abs.Lo == 0 ? 1 : ((Edge(abs.Lo) + Edge(-abs.Lo)) * new Bounds(0.5, 0.5)).Lo), ((Edge(abs.Hi) + Edge(-abs.Hi)) * new Bounds(0.5, 0.5)).Hi);
                    if (name == "sinh")
                    {
                        return sinh;
                    }

                    if (name == "cosh")
                    {
                        return cosh;
                    }
                    // tanh v = 1 - 2/(e^(2v) + 1)
                    return Integrated(u.C[0].Monotone(v => double.IsInfinity(v) ? new(Math.Sign(v), Math.Sign(v)) : Bounds.One - new Bounds(2, 2) * (Edge(Math.Clamp(2 * v, -700, 709)) + Bounds.One).Reciprocal()!.Value).Meet(new(-1, 1))!.Value,
                        u, Inverse(Power(cosh, 2))!, true);
                }
            case "lambertw" or "lambertwm": return Lambert(u, name == "lambertwm");
            case "arctan" or "atan": return Integrated(u.C[0].Monotone(Bounds.AtanAt), u, Inverse(Sum(one, Power(u, 2)))!, true);
            case "arcsin" or "asin" or "arccos" or "acos":
                {
                    if (u.C[0].Meet(new(-1, 1)) is not { } b)
                    {
                        return null;
                    }

                    var value = b.Monotone(Bounds.AsinAt);
                    var slope = Root(Sum(one, Scale(Power(u with { C = [b, .. u.C.AsSpan(1)] }, 2), -1)), 1, 2) is { } r ? Inverse(r) : null;
                    bool falls = name[^2] == 'o';
                    if (falls)
                    {
                        value = Bounds.Pi * new Bounds(0.5, 0.5) - value;
                    }
                    // the slope is at least 1 everywhere, also where it is infinite
                    slope ??= Rough(Bounds.All, order, true);
                    slope.C[0] = slope.C[0].Meet(new(1, double.PositiveInfinity)) ?? new(1, double.PositiveInfinity);
                    return Integrated(value, u, falls ? Scale(slope, -1) : slope, u.C[0] == b);
                }
            case "coth": return Apply("tanh", written, u, order) is { } tanh ? Inverse(tanh) : null;
            case "sech": return Apply("cosh", written, u, order) is { } coshine ? Inverse(coshine) : null;
            case "csch": return Apply("sinh", written, u, order) is { } sine ? Inverse(sine) : null;
            case "arsinh" or "asinh" or "arcsinh":
                return Inverse(Root(Sum(Power(u, 2), one), 1, 2)!) is { } rise ? Integrated(u.C[0].Monotone(Bounds.ArsinhAt), u, rise, true) : null;
            case "arcosh" or "acosh" or "arccosh": return Arcosh(u);
            case "artanh" or "atanh" or "arctanh": return Artanh(u);
            case "arcoth" or "acoth" or "arccoth":
                if (u.C[0].Lo >= -1 && u.C[0].Hi <= 1)
                {
                    return null;
                }

                return Branch(u) is { } side ? Artanh(Inverse(side.Jet)!) is { } area ? area with { Smooth = area.Smooth && !side.Cut } : null
                    : Rough(Bounds.All, order, false);
            case "arsech" or "asech" or "arcsech":
                {
                    if (u.C[0].Hi <= 0 || u.C[0].Lo > 1)
                    {
                        return null;
                    }

                    if (u.C[0].Lo <= 0)
                    {
                        // from arsech of the upper end up to the pole at 0
                        double least = u.C[0].Hi >= 1 ? 0 : Bounds.ArcoshAt((Bounds.One * new Bounds(u.C[0].Hi, u.C[0].Hi).Reciprocal()!.Value).Lo).Lo;
                        return Rough(new(Math.Max(0, least), double.PositiveInfinity), order, false);
                    }

                    return Arcosh(Inverse(u)!);
                }
            case "arcsch" or "acsch" or "arccsch":
                if (u.C[0].Lo <= 0 && u.C[0].Hi >= 0)
                {
                    return u.C[0].Lo == u.C[0].Hi ? null : Rough(Bounds.All, order, false);
                }

                return Apply("arsinh", written, Inverse(u)!, order);
            case "asec" or "arcsec" or "acsc" or "arccsc":
                {
                    if (u.C[0].Lo > -1 && u.C[0].Hi < 1)
                    {
                        return null;
                    }

                    string of = name is "asec" or "arcsec" ? "arccos" : "arcsin";
                    if (Branch(u) is { } half)
                    {
                        return Apply(of, written, Inverse(half.Jet)!, order) is { } angle ? angle with { Smooth = angle.Smooth && !half.Cut } : null;
                    }

                    return Rough(of == "arccos" ? new(0, Bounds.Pi.Hi) : new Bounds(-Bounds.Pi.Hi / 2, Bounds.Pi.Hi / 2), order, false);
                }
            case "acot" or "arccot":
                // arctan(1/u) for u > 0 keeps the limit 0 at infinity exact, which pi/2 - arctan u cannot
                if (u.C[0].Lo > 0 && Inverse(u) is { } reciprocal)
                {
                    return Apply("arctan", written, reciprocal, order);
                }

                return Sum(Constant(Bounds.Pi * new Bounds(0.5, 0.5), order), Scale(Apply("arctan", written, u, order)!, -1));
            case "cbrt":
                {
                    if (u.C[0].Lo >= 0)
                    {
                        return Root(u, 1, 3);
                    }

                    if (u.C[0].Hi <= 0)
                    {
                        return Root(Scale(u, -1), 1, 3) is { } mirrored ? Scale(mirrored, -1) : null;
                    }

                    // odd and increasing, with an infinite slope at 0
                    return Rough(u.C[0].Monotone(v => v < 0 ? -Bounds.RootAt(-v, 3) : Bounds.RootAt(v, 3)), order, u.Smooth);
                }
            case "abs":
                {
                    int sign = u.C[0].Lo >= 0 ? 1 : u.C[0].Hi <= 0 ? -1 : 0;
                    if (sign != 0)
                    {
                        return Scale(u, sign);
                    }

                    var j = Rough(u.C[0].Abs(), order, u.Smooth);
                    if (order > 0)
                    {
                        j.C[1] = new Bounds(-1, 1) * u.C[1];
                    }

                    return j;
                }
            case "sign" or "sgn" or "signum":
                {
                    var v = u.C[0];
                    return v.Lo > 0 ? Step(1, 1, u) : v.Hi < 0 ? Step(-1, -1, u) : v.Lo == 0 && v.Hi == 0 ? Step(0, 0, u) : Step(v.Lo < 0 ? -1 : 0, v.Hi > 0 ? 1 : 0, u);
                }
            // 1 from 0 on, 0 before
            case "heaviside" or "step": return Step(u.C[0].Lo >= 0 ? 1 : 0, u.C[0].Hi >= 0 ? 1 : 0, u);
            case "floor": return Step(Math.Floor(u.C[0].Lo), Math.Floor(u.C[0].Hi), u);
            case "ceil" or "ceiling": return Step(Math.Ceiling(u.C[0].Lo), Math.Ceiling(u.C[0].Hi), u);
            case "round": return Step(Math.Round(u.C[0].Lo), Math.Round(u.C[0].Hi), u);
            case "frac":
                {
                    // u - k between two jumps
                    double k = Math.Floor(u.C[0].Lo);
                    return double.IsFinite(k) && k == Math.Floor(u.C[0].Hi) ? Sum(u, Constant(new(-k, -k), order)) : Rough(new(0, 1), order, false);
                }
            case "erf":
                {
                    // increasing with the derivative 2 e^(-u^2) / sqrt(pi)
                    var square = Power(u, 2);
                    var bell = Exp(square with { C = Array.ConvertAll(square.C, v => -v) });
                    var factor = new Bounds(2, 2) * Bounds.Pi.Monotone(v => Bounds.RootAt(v, 2)).Reciprocal()!.Value;
                    return Integrated(u.C[0].Monotone(Bounds.ErfAt), u, Product(Constant(factor, order), bell), true);
                }
            case "gamma":
                {
                    // Gamma' = Gamma psi u'; higher derivatives are not enclosed
                    if (IntervalGamma.Of(u.C[0]) is not { } g)
                    {
                        return Rough(Bounds.All, order, false);
                    }

                    var jet = Rough(g.Gamma, order, u.Smooth);
                    if (order > 0)
                    {
                        jet.C[1] = g.Gamma * g.Digamma * u.C[1];
                    }

                    return jet;
                }
            default: throw new UnknownFunctionException(written);
        }
    }

    // a nondecreasing step function with the values low and high at the ends of the range of u: continuous, with all
    // derivatives 0, where the two agree; otherwise a jump lies inside and only the hull is known
    private static IntervalJet Step(double low, double high, IntervalJet u)
        => low == high ? Constant(new(low, high), u.C.Length - 1) with { Smooth = u.Smooth } : Rough(new(low, high), u.C.Length - 1, false);

    // the one side of |u| >= 1 that u meets, cut to it; null where it meets both
    private static (IntervalJet Jet, bool Cut)? Branch(IntervalJet u)
    {
        var v = u.C[0];
        if (v.Lo > -1 && v.Hi >= 1)
        {
            return (u with { C = [new(Math.Max(1, v.Lo), v.Hi), .. u.C.AsSpan(1)] }, v.Lo < 1);
        }

        return v.Hi < 1 && v.Lo <= -1 ? (u with { C = [new(v.Lo, Math.Min(-1, v.Hi)), .. u.C.AsSpan(1)] }, v.Hi > -1) : null;
    }

    // arcosh u on u >= 1; the slope 1/sqrt(u^2 - 1) is infinite at 1
    private static IntervalJet? Arcosh(IntervalJet u)
    {
        if (u.C[0].Hi < 1)
        {
            return null;
        }

        var b = new Bounds(Math.Max(1, u.C[0].Lo), u.C[0].Hi);
        var inside = u with { C = [b, .. u.C.AsSpan(1)] };
        int order = u.C.Length - 1;
        var square = Sum(Power(inside, 2), Constant(new(-1, -1), order));
        var slope = (Root(square, 1, 2) is { } r ? Inverse(r) : null) ?? Rough(Bounds.All, order, true);
        slope.C[0] = slope.C[0].Meet(new(0, double.PositiveInfinity)) ?? new(0, double.PositiveInfinity);
        return Integrated(b.Monotone(Bounds.ArcoshAt), u, slope, u.C[0].Lo >= 1);
    }

    // artanh u on -1 < u < 1
    private static IntervalJet? Artanh(IntervalJet u)
    {
        if (u.C[0].Hi <= -1 || u.C[0].Lo >= 1)
        {
            return null;
        }

        var b = new Bounds(Math.Max(-1, u.C[0].Lo), Math.Min(1, u.C[0].Hi));
        var inside = u with { C = [b, .. u.C.AsSpan(1)] };
        int order = u.C.Length - 1;
        var rest = Sum(Constant(Bounds.One, order), Power(inside, 2) with { C = Array.ConvertAll(Power(inside, 2).C, v => -v) });
        var slope = Inverse(rest) ?? Rough(Bounds.All, order, true);
        slope.C[0] = slope.C[0].Meet(new(1, double.PositiveInfinity)) ?? new(1, double.PositiveInfinity);
        return Integrated(b.Monotone(Bounds.ArtanhAt), u, slope, u.C[0].Lo > -1 && u.C[0].Hi < 1);
    }

    // On an unbounded interval a product such as x e^(-x) is 0 times infinity. If the logarithmic derivative has one sign, |f| is monotone
    // and lies on one side of its value at the finite end.
    private static Bounds Monotone(Expression e, string x, Bounds X, IntervalJet j)
    {
        if (j.C.Length < 2 || !j.Smooth || double.IsInfinity(X.Lo) == double.IsInfinity(X.Hi) || j.C[0].IsFinite)
        {
            return j.C[0];
        }

        if (Logarithmic(e, x, X) is not { } slope || slope.Sign == 0)
        {
            return j.C[0];
        }

        bool right = double.IsFinite(X.Lo);
        double end = right ? X.Lo : X.Hi;
        if (Of(e, x, new(end, end), 0) is not { } at || at.C[0].Sign == 0)
        {
            return j.C[0];
        }

        var size = at.C[0].Abs();
        var range = slope.Sign > 0 == right ? new Bounds(size.Lo, double.PositiveInfinity) : new Bounds(0, size.Hi);
        return (at.C[0].Sign > 0 ? range : -range).Meet(j.C[0]) ?? j.C[0];
    }

    // f'/f, by the structure of products, quotients, powers and exponentials
    private static Bounds? Logarithmic(Expression e, string x, Bounds X)
    {
        switch (e)
        {
            case ConstantExpression { IsZero: false }: return Bounds.Zero;
            case NegateExpression n: return Logarithmic(n.Operand, x, X);
            case MultiplyExpression m: return Logarithmic(m.Left, x, X) is { } a && Logarithmic(m.Right, x, X) is { } b ? a + b : null;
            case DivideExpression d: return Logarithmic(d.Left, x, X) is { } n1 && Logarithmic(d.Right, x, X) is { } q ? n1 - q : null;
            case PowerExpression { Exponent: ConstantExpression { Value: var k } } p: return Logarithmic(p.Base, x, X) is { } l ? Bounds.Around(k) * l : null;
            case FunctionExpression { FunctionName: KnownFunctions.Exp } f: return Of(f.Argument, x, X, 1) is { Smooth: true } u ? u.C[1] : null;
            default: return Of(e, x, X, 1) is { Smooth: true } j && j.C[0].Sign != 0 && j.C[0].Reciprocal() is { } r ? j.C[1] * r : null;
        }
    }
}
