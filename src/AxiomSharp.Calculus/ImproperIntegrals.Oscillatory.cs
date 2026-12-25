using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Calculus;

public static partial class ImproperIntegrals
{
    private const int MaxHeadPieces = 64;

    // a factor with features far out: more pieces up to the radius, but no more than this and than the work limit (pieces × digits)
    private const int MaxFarHeadPieces = 2048;
    private const int MaxFarHeadWork = 50_000;

    // h(s) sin(a s + φ) on [from, ∞) with a > 0; Full is the integrand in s, G = ±h
    private sealed record FourierTail(Expression Full, Expression G, string Variable, Rational Frequency, Rational Shift, bool IsCos,
        Rational From, double Radius)
    {
        // [HeadFrom, HeadTo] in the variable of the original phase, before the substitution u = s^n
        public (Expression Integrand, Rational From, Rational To)? Head { get; init; }
    }

    /// <summary>
    /// The piece $\int_c^{\pm\infty}$ as a Fourier-type integral $\int_{c'}^{\infty} h(s)\sin(as+b)\,ds$ (or $\cos$), provided
    /// the Dirichlet test proves it convergent: $h$ is eventually monotone and tends to 0.
    /// </summary>
    private static FourierTail? AsFourierTail(Expression f, string x, Rational end, int critical)
    {
        const string s = "s⁣";
        var g = f.Substitute(x, critical * Expression.Variable(s)).Tidy();
        if (!TrySplitOscillation(g, s, out var g0, out var phase, out var isSin))
        {
            return null;
        }

        int n = phase.Degree;
        var from = critical * end;
        if (n == 2 && !phase[1].IsZero)
        {
            // complete the square: a s^2 + b s + c = a t^2 + c - b^2/(4a) with t = s + d, d = b/(2a)
            var d = phase[1] / (2 * phase[2]);
            phase = Polynomial.Of(phase[0] - phase[1] * d / 2, Rational.Zero, phase[2]);
            g0 = g0.Substitute(s, Expression.Variable(s) - Expression.Constant(d)).Tidy();
            var square = phase.ToExpression(Expression.Variable(s));
            g = g0 * (isSin ? Expression.Sin(square) : Expression.Cos(square));
            from += d;
        }

        if (Enumerable.Range(1, n - 1).Any(i => !phase[i].IsZero)
            || n > 1 && from.IsNegative && Math.Abs(phase[n].ToDouble()) * Math.Pow(from.ToDouble(), n) is var reach
                && Math.Abs(reach) > MaxHeadPieces * Math.PI)
        {
            return null;                        // other phase, or too many oscillations before the substitution can start
        }

        var h = n == 1 ? (g0 / Expression.Constant(phase.Derivative()[0])).Tidy()
            : (g0 / phase.Derivative().ToExpression(Expression.Variable(s))).Tidy();
        if (!IsEventuallyMonotone(h, s) || !Antiderivatives.Quiet(() => LimitAlgebra.Compute(h, s, Approach.Infinity(1))).IsZero)
        {
            return null;
        }

        Rational a = phase[n], b = phase[0];
        if (a.IsNegative)
        {
            // sin(-u) = -sin u, cos(-u) = cos u
            (a, b) = (-a, -b);
            g0 = isSin ? (-g0).Tidy() : g0;
        }

        if (n == 1)
        {
            return new(g, g0, s, a, b, !isSin, from, RootRadius(g0, s));
        }

        // u = s^n beyond s = max(from, 1): ∫ g0(s) trig(a s^n + b) ds = ∫ g0(u^(1/n)) u^(1/n - 1)/n trig(a u + b) du
        var start = Rational.Max(from, Rational.One);
        var u = Expression.Variable(s);
        Expression Power(Rational exponent) => Expression.Pow(u, Expression.Constant(exponent));
        var inU = (g0.Substitute(s, Power(new Rational(1, n))) * Power(new Rational(1 - n, n)) / n).Tidy();
        var argument = Expression.Constant(a) * u + Expression.Constant(b);
        var full = inU * (isSin ? Expression.Sin(argument) : Expression.Cos(argument));
        var lower = Rational.One;
        for (int i = 0; i < n; i++)
        {
            lower *= start;
        }

        return new(full, inU, s, a, b, !isSin, lower, Math.Pow(RootRadius(g0, s), n))
        {
            Head = from < start ? (g, from, start) : null,
        };
    }

    // Fujiwara's bound for the roots of every polynomial that occurs in e: beyond it h has no zeros, poles or branch points
    private static double RootRadius(Expression e, string s)
    {
        if (!e.DependsOn(s))
        {
            return 0;
        }

        if (Polynomial.TryFrom(e, s, out var p))
        {
            double bound = 0;
            for (int i = 1; i <= p.Degree; i++)
            {
                double ratio = Math.Abs((p[p.Degree - i] / p.LeadingCoefficient).ToDouble());
                bound = Math.Max(bound, 2 * Math.Pow(ratio, 1.0 / i));
            }

            return bound;
        }

        return e switch
        {
            PowerExpression pw => Math.Max(RootRadius(pw.Base, s), RootRadius(pw.Exponent, s)),
            BinaryExpression b => Math.Max(RootRadius(b.Left, s), RootRadius(b.Right, s)),
            FunctionExpression fe => RootRadius(fe.Argument, s),
            NegateExpression n => RootRadius(n.Operand, s),
            _ => 0,
        };
    }

    /// <summary>
    /// $\int_{c}^{\infty} h(s)\sin(as+\varphi)\,ds$: tanh-sinh quadrature over half periods up to a zero $Z = (k\pi - \varphi)/a$
    /// at least half a period beyond $c$ and beyond all roots of the polynomials in $h$ (one rule per half period, so features far out
    /// are resolved; their number is limited), then the double-exponential formula of
    /// Ooura and Mori for $\int_0^{\infty} h(Z+y)\sin(ay)\,dy$. With $M = \pi/\tau$ and the step $\tau$ in $t$,
    /// $ay = M\phi(t)$, $\phi(t) = \dfrac{t}{1-e^{-u}}$, $u = 2t + \alpha(1-e^{-t}) + \beta(e^{t}-1)$, so that for large $t$ the points
    /// $ay$ approach the zeros $n\pi$ double exponentially. The step is halved until two sums agree.
    /// </summary>
    private static (Rational Value, Rational Scale) OscillatorySum(FourierTail tail, int digits)
    {
        var (value, scale) = OscillatorySum(tail, digits, 0);
        int needed = scale.IsZero ? 0 : Math.Max(0, -Magnitude(scale));
        if (needed > 2)
        {
            (value, scale) = OscillatorySum(tail, digits, Math.Min(needed, 4 * MaxQuadratureDigits));
        }

        if (tail.Head is { } head)
        {
            var (before, size) = DoubleExponentialSum(head.Integrand, tail.Variable, head.From, head.To, digits + 2);
            return (before + value, size + scale);
        }

        return (value, scale);
    }

    private static (Rational Value, Rational Scale) OscillatorySum(FourierTail tail, int digits, int boost)
    {
        int p = digits + 14 + boost;
        var pi = RationalMath.Pi(p);
        var a = tail.Frequency;
        var phi = tail.IsCos ? RationalMath.Round(tail.Shift + pi / 2, p) : tail.Shift;
        var half = pi / a;                                                        // distance of two zeros
        var h = tail.G.Compile(EvaluationContext.Empty.WithDigits(p), tail.Variable);

        Rational Zero(BigInteger k) => RationalMath.Round((k * pi - phi) / a, p);

        // the first zero at least half a period beyond the lower end
        var first = (a * (tail.From + half) + phi) / pi;
        BigInteger k = BigInteger.Divide(first.Numerator, first.Denominator);
        while (k * pi < a * (tail.From + half) + phi)
        {
            k++;
        }

        double periods = (tail.Radius - tail.From.ToDouble()) / half.ToDouble();
        double farLimit = Math.Min(MaxFarHeadPieces, MaxFarHeadWork / Math.Max(25, digits));
        if (!(periods < Math.Max(MaxHeadPieces, farLimit)))
        {
            throw new ArithmeticException("Quadrature: the factor of the oscillation has features too far out to be summed over half periods.");
        }

        var (head, scale) = DoubleExponentialSum(tail.Full, tail.Variable, tail.From, Zero(k), digits + 2);
        int pieces = 1;
        int limit = MaxHeadPieces + (periods > 1 ? (int)Math.Ceiling(periods) : 0);
        void Extend(int count)
        {
            if (pieces + count > limit)
            {
                throw new ArithmeticException("Quadrature: the factor of the oscillation does not decrease monotonically in modulus.");
            }

            for (int i = 0; i < count; i++, pieces++, k++)
            {
                var (value, size) = DoubleExponentialSum(tail.Full, tail.Variable, Zero(k), Zero(k + 1), digits + 2);
                head += value;
                scale += size;
            }
        }

        if (periods > 1)
        {
            Extend((int)Math.Ceiling(periods) - 1);
        }

        while (true)
        {
            if (OouraMori(h, Zero(k), a, digits, p, scale) is { } result)
            {
                var sign = k.IsEven ? Rational.One : Rational.NegativeOne;
                return (head + sign * result.Value, scale + result.Scale);
            }

            Extend(pieces);                                 // h is not yet monotone: move the start of the tail further out
        }
    }

    // ∫_0^∞ h(z + y) sin(a y) dy, or null if the sampled values of h are not monotone in modulus
    private static (Rational Value, Rational Scale)? OouraMori(CompiledExpression h, Rational z, Rational a, int digits, int p,
        Rational headScale)
    {
        var tiny = Tenth(p - 4);
        var tolerance = Tenth(digits + 2);
        var beta = new Rational(1, 4);
        Rational? previous = null;
        // the error falls like exp(-c 2^level), so a few levels beyond log2(digits) suffice
        int finest = Math.Clamp(int.Log2(digits) + 2, 5, MaxLevel);
        for (int level = 2; level <= finest; level++)
        {
            var step = new Rational(1, 1 << level);
            var m = RationalMath.Round(RationalMath.Pi(p) * (1 << level), p);
            double md = m.ToDouble();
            var alpha = Rational.FromDouble(0.25 / Math.Sqrt(1 + md * Math.Log(1 + md) / (4 * Math.PI)), 1e-15);
            var samples = new SortedList<int, Rational>();
            var sum = Rational.Zero;
            var moduli = Rational.Zero;
            for (int side = 1; side >= -1; side -= 2)
            {
                for (int n = side > 0 ? 0 : -1; ; n += side)
                {
                    var t = n * step;
                    Rational point, derivative, sine;
                    if (n == 0)
                    {
                        var c = 2 + alpha + beta;                                  // φ(0) = 1/u'(0)
                        point = RationalMath.Round(m / c, p);
                        derivative = RationalMath.Round((c * c + alpha - beta) / (2 * c * c), p);
                        sine = RationalMath.Sin(point, p);
                    }
                    else
                    {
                        var et = RationalMath.Exp(t, p);
                        var back = RationalMath.Round(et.Reciprocal(), p);
                        var u = RationalMath.Round(2 * t + alpha * (1 - back) + beta * (et - 1), p);
                        var du = 2 + alpha * back + beta * et;
                        var q = RationalMath.RoundRelative(RationalMath.Exp(-u, p), p);      // e^(-u)
                        var d = 1 - q;
                        derivative = RationalMath.Round((d - t * q * du) / (d * d), p);
                        point = RationalMath.Round(m * t / d, p);
                        if (n > 0)
                        {
                            // M φ(t) = nπ + M t q/(1 - q): the sine keeps its precision
                            var delta = RationalMath.Round(m * t * q / d, p);
                            sine = RationalMath.Sin(delta, p);
                            sine = int.IsEvenInteger(n) ? sine : -sine;
                            if (t >= Rational.One && delta <= tiny)
                            {
                                break;
                            }
                        }
                        else
                        {
                            if (Rational.Abs(derivative) <= tiny)
                            {
                                break;
                            }

                            sine = RationalMath.Sin(point, p);
                        }
                    }

                    if (Math.Abs(n) > 40 << level)
                    {
                        throw new ArithmeticException("Quadrature: the double-exponential formula for the oscillating tail does not terminate.");
                    }

                    Rational value;
                    try
                    {
                        value = h.Invoke(RationalMath.Round(z + point / a, p));
                    }
                    catch (Exception e) when (e is ArithmeticException or ArgumentException or NotSupportedException)
                    {
                        throw new ArithmeticException($"Quadrature: the integrand cannot be evaluated inside the interval ({e.Message})", e);
                    }

                    samples[n] = value;
                    var term = RationalMath.Round(value * sine * derivative, p);
                    sum += term;
                    moduli += Rational.Abs(term);
                }
            }

            var values = samples.Values;
            for (int i = 1; i < values.Count; i++)
            {
                if (Rational.Abs(values[i]) > Rational.Abs(values[i - 1]) + tiny
                    || values[i].Numerator.Sign * values[i - 1].Numerator.Sign < 0 && Rational.Abs(values[i]) > tiny)
                {
                    return null;
                }
            }

            var weight = m * step / a;
            var current = RationalMath.Round(sum * weight, p);
            var size = moduli * weight;
            if (previous is { } last && Rational.Abs(current - last) <= (headScale + size) * tolerance)
            {
                return (current, size);
            }

            previous = current;
        }

        throw new ArithmeticException("Quadrature: the step sizes do not agree to the requested digits for the oscillating tail.");
    }
}
