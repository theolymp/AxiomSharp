using AxiomSharp.Core.Algebra;

namespace AxiomSharp.Calculus;

/// <summary>
/// A lazy Laurent series $e^{E}\sum_{n \ge L} c_n w^n$ with $E$ and $c_n$ in the field $\mathbb{Q}(\pi)$ ($\pi$ is
/// transcendental, so equality in this field is decided exactly).
/// </summary>
internal sealed class MeromorphicSeries
{
    public const int MaxPower = 40;
    private const int MaxLeadingZeros = 24;

    private readonly Dictionary<int, PiFraction> _cache = [];
    private readonly Func<int, PiFraction> _term;

    private MeromorphicSeries(int low, Func<int, PiFraction> term, PiFraction exponent = default)
    {
        Low = low;
        _term = term;
        Exponent = exponent;
    }

    /// <summary>Lower bound $L$ of the powers.</summary>
    private int Low { get; }

    /// <summary>$E$.</summary>
    private PiFraction Exponent { get; }

    private PiFraction this[int n]
    {
        get
        {
            if (n < Low)
            {
                return PiFraction.Zero;
            }

            if (!_cache.TryGetValue(n, out var value))
            {
                _cache[n] = value = _term(n);
            }

            return value;
        }
    }

    /// <summary>The coefficient of $w^n$ including the factor $e^E$.</summary>
    public Expression Value(int n)
    {
        var c = this[n];
        return c.IsZero ? Expression.Constant(Rational.Zero)
            : Exponent.IsZero ? c.ToExpression()
            : (c.ToExpression() * Expression.Exp(Exponent.ToExpression())).Tidy();
    }

    private static MeromorphicSeries Of(PiFraction c) => new(0, n => n == 0 ? c : PiFraction.Zero);

    /// <summary>The value of a constant built from rationals and $\pi$, or <c>null</c>.</summary>
    public static PiFraction? Constant(Expression e)
    {
        // a variable is never used: the empty name matches nothing
        var series = Expand(e, "", PiFraction.Zero);
        return series is { Low: 0 } && series.Exponent.IsZero && e.GetVariables().Count == 0 ? series[0] : null;
    }

    /// <summary>The series of $f(z_0 + w)$, or <c>null</c> if it is not supported.</summary>
    public static MeromorphicSeries? Expand(Expression f, string z, PiFraction z0)
    {
        switch (f)
        {
            case ConstantExpression c:
                return Of(new PiFraction(c.Value));
            case VariableExpression v:
                return v.Name == z ? new(0, n => n == 0 ? z0 : n == 1 ? PiFraction.One : PiFraction.Zero) : null;
            case AddExpression a:
                return Both(a.Left, a.Right, Add);
            case SubtractExpression d:
                return Both(d.Left, d.Right, static (x, y) => Add(x, y.Scale(new PiFraction(Rational.NegativeOne))));
            case NegateExpression n:
                return Expand(n.Operand, z, z0)?.Scale(new PiFraction(Rational.NegativeOne));
            case MultiplyExpression m:
                return Both(m.Left, m.Right, Multiply);
            case DivideExpression q when q.GetType() == typeof(DivideExpression):
                return Both(q.Left, q.Right, static (x, y) => y.Reciprocal() is { } r ? Multiply(x, r) : null);
            case PowerExpression { Right: ConstantExpression { Value: var k } } p when k.IsInteger && Rational.Abs(k) <= 16:
                {
                    if (Expand(p.Left, z, z0) is not { } b)
                    {
                        return null;
                    }

                    if (k.IsNegative)
                    {
                        if (b.Reciprocal() is not { } inverse)
                        {
                            return null;
                        }

                        b = inverse;
                    }

                    var result = Of(PiFraction.One);
                    for (int i = 0; i < Math.Abs((int)k.Numerator); i++)
                    {
                        result = Multiply(result, b);
                    }

                    return result;
                }
            case FunctionExpression fn when fn.GetType() == typeof(FunctionExpression):
                return Function(fn.FunctionName.ToLowerInvariant(), fn.Argument, z, z0);
            default:
                return null;
        }

        MeromorphicSeries? Both(Expression a, Expression b, Func<MeromorphicSeries, MeromorphicSeries, MeromorphicSeries?> combine)
            => Expand(a, z, z0) is { } x && Expand(b, z, z0) is { } y ? combine(x, y) : null;
    }

    private static MeromorphicSeries? Function(string name, Expression argument, string z, PiFraction z0)
    {
        if (name == "pi")
        {
            return Of(PiFraction.Pi);
        }

        if (Expand(argument, z, z0) is not { } u || !u.Exponent.IsZero)
        {
            return null;
        }

        // a pole of the argument gives an essential singularity
        for (int n = u.Low; n < 0; n++)
        {
            if (!u[n].IsZero)
            {
                return null;
            }
        }

        var u0 = u[0];
        var v = new MeromorphicSeries(1, n => u[n]);
        if (name == "exp")
        {
            MeromorphicSeries? g = null;
            g = new(0, n =>
            {
                if (n == 0)
                {
                    return PiFraction.One;
                }

                var sum = PiFraction.Zero;
                for (int k = 1; k <= n; k++)
                {
                    sum += new PiFraction(k) * v[k] * g![n - k];
                }

                return sum * new PiFraction(new Rational(1, n));
            }, u0);
            return g;
        }

        var hyperbolic = name is "sinh" or "cosh" or "tanh" or "coth" or "sech" or "csch";
        var quarter = 0;
        if (hyperbolic ? !u0.IsZero : !u0.IsMultipleOfHalfPi(out quarter))
        {
            return null;
        }

        // s' = c v', c' = ∓ s v'
        var sign = new PiFraction(hyperbolic ? Rational.One : Rational.NegativeOne);
        MeromorphicSeries? s = null, c = null;
        s = new(1, n => Convolve(v, c!, n));
        c = new(0, n => n == 0 ? PiFraction.One : sign * Convolve(v, s, n));
        // the recursion above refers to s and c, so the shifted pair gets its own names
        var (sine, cosine) = (s, c);
        if (!hyperbolic)
        {
            (sine, cosine) = (((quarter % 4) + 4) % 4) switch
            {
                0 => (s, c),
                1 => (c, s.Scale(new PiFraction(Rational.NegativeOne))),
                2 => (s.Scale(new PiFraction(Rational.NegativeOne)), c.Scale(new PiFraction(Rational.NegativeOne))),
                _ => (c.Scale(new PiFraction(Rational.NegativeOne)), s),
            };
        }

        return name switch
        {
            "sin" or "sinh" => sine,
            "cos" or "cosh" => cosine,
            "tan" or "tanh" => cosine.Reciprocal() is { } r ? Multiply(sine, r) : null,
            "cot" or "coth" => sine.Reciprocal() is { } r ? Multiply(cosine, r) : null,
            "sec" or "sech" => cosine.Reciprocal(),
            "csc" or "csch" => sine.Reciprocal(),
            _ => null,
        };

        static PiFraction Convolve(MeromorphicSeries v, MeromorphicSeries other, int n)
        {
            var sum = PiFraction.Zero;
            for (int k = 1; k <= n; k++)
            {
                sum += new PiFraction(k) * v[k] * other[n - k];
            }

            return sum * new PiFraction(new Rational(1, n));
        }
    }

    private MeromorphicSeries Scale(PiFraction k) => new(Low, n => k * this[n], Exponent);

    private static MeromorphicSeries? Add(MeromorphicSeries a, MeromorphicSeries b)
        // different constants e^E cannot be collected in the field
        => (a.Exponent - b.Exponent).IsZero ? new(Math.Min(a.Low, b.Low), n => a[n] + b[n], a.Exponent) : null;

    private static MeromorphicSeries Multiply(MeromorphicSeries a, MeromorphicSeries b)
    {
        var low = a.Low + b.Low;
        return new(low, n =>
        {
            var sum = PiFraction.Zero;
            for (int i = a.Low; i <= n - b.Low; i++)
            {
                if (!a[i].IsZero)
                {
                    sum += a[i] * b[n - i];
                }
            }

            return sum;
        }, a.Exponent + b.Exponent);
    }

    private MeromorphicSeries? Reciprocal()
    {
        var m = Low;
        while (this[m].IsZero)
        {
            if (++m > Low + MaxLeadingZeros)
            {
                return null;
            }
        }

        var lead = this[m].Inverse();
        MeromorphicSeries? inverse = null;
        inverse = new(-m, n =>
        {
            if (n == -m)
            {
                return lead;
            }

            var sum = PiFraction.Zero;
            for (int k = 1; k <= n + m; k++)
            {
                sum += this[m + k] * inverse![n - k];
            }

            return PiFraction.Zero - lead * sum;
        }, PiFraction.Zero - Exponent);
        return inverse;
    }
}

/// <summary>An element $p(\pi)/q(\pi)$ of $\mathbb{Q}(\pi)$ in lowest terms; <c>default</c> is zero.</summary>
internal readonly struct PiFraction
{
    private readonly Polynomial<Rational>? _num;
    private readonly Polynomial<Rational>? _den;

    public PiFraction(Rational value)
    {
        _num = Polynomial.Of(value);
        _den = Polynomial.Of(1);
    }

    private PiFraction(Polynomial<Rational> num, Polynomial<Rational> den)
    {
        if (num.IsZero)
        {
            (_num, _den) = (num, Polynomial.Of(1));
            return;
        }

        (num, den) = RationalFunctions.Reduce(num, den);
        var lead = den[den.Degree];
        (_num, _den) = ((1 / lead) * num, (1 / lead) * den);
    }

    private Polynomial<Rational> Num => _num ?? Polynomial.Of();
    private Polynomial<Rational> Den => _den ?? Polynomial.Of(1);

    public static PiFraction Zero => default;
    public static PiFraction One => new(Rational.One);
    public static PiFraction Pi => new(Polynomial.X, Polynomial.Of(1));
    public bool IsZero => Num.IsZero;

    public static PiFraction operator +(PiFraction a, PiFraction b)
        => a.IsZero ? b : b.IsZero ? a : new(a.Num * b.Den + b.Num * a.Den, a.Den * b.Den);

    public static PiFraction operator -(PiFraction a, PiFraction b) => a + new PiFraction(Rational.NegativeOne) * b;

    public static PiFraction operator *(PiFraction a, PiFraction b)
        => a.IsZero || b.IsZero ? Zero : new(a.Num * b.Num, a.Den * b.Den);

    public PiFraction Inverse() => IsZero ? throw new DivideByZeroException() : new(Den, Num);

    /// <summary>True if the value is $p + q\pi$ with rational $p$, $q$.</summary>
    public bool IsLinear(out Rational p, out Rational q)
    {
        (p, q) = (Rational.Zero, Rational.Zero);
        if (Den.Degree != 0 || Num.Degree > 1)
        {
            return false;
        }

        (p, q) = (Num.Degree >= 0 ? Num[0] / Den[0] : 0, Num.Degree == 1 ? Num[1] / Den[0] : 0);
        return true;
    }

    /// <summary>True if the value is $k\pi/2$ with an integer $k$.</summary>
    public bool IsMultipleOfHalfPi(out int k)
    {
        k = 0;
        if (IsZero)
        {
            return true;
        }

        if (Den.Degree != 0 || Num.Degree != 1 || !Num[0].IsZero)
        {
            return false;
        }

        var twice = 2 * Num[1] / Den[0];
        if (!twice.IsInteger || Rational.Abs(twice) > 1_000_000)
        {
            return false;
        }

        k = (int)twice.Numerator;
        return true;
    }

    public Expression ToExpression()
    {
        var pi = Expression.Pi;
        var num = Num.ToExpression(pi);
        return (Den.Degree == 0 && Den[0].IsOne ? num : num / Den.ToExpression(pi)).Tidy();
    }
}
