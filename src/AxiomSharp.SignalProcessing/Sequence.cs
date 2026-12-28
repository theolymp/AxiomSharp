using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// A finite causal discrete sequence $x[0], x[1], \dots, x[N-1]$ with exact rational values (zero outside the stored range).
/// </summary>
/// <remarks>
/// The sequence is the coefficient list of the polynomial $X(z) = \sum_k x[k]\,z^{-k}$ in $w = z^{-1}$ (see <see cref="ToPolynomial"/>),
/// so convolution is polynomial multiplication: <c>x * y</c> is the convolution. Filters that keep the length
/// (<see cref="MovingAverage"/>, <see cref="Difference"/>, <see cref="Cumulate"/>) assume zero input before $n = 0$.
/// </remarks>
public sealed partial class Sequence : IEquatable<Sequence>, IMathFormattable
{
    /// <summary>The longest sequence accepted by any operation (<c>1 &lt;&lt; 20</c> values).</summary>
    public const int MaxLength = 1 << 20;

    private const long MaxProduct = 1L << 24;

    private readonly Rational[] _values;

    private Sequence(Rational[] values) => _values = values;

    /// <summary>Creates a sequence from its values: <c>Sequence.Of(1, 2, 3)</c> is $x = (1, 2, 3)$.</summary>
    /// <exception cref="ArgumentException">More than <see cref="MaxLength"/> values.</exception>
    public static Sequence Of(params ReadOnlySpan<Rational> values)
    {
        CheckLength(values.Length, nameof(values));
        return new Sequence(values.ToArray());
    }

    /// <summary>Creates a sequence from a list of values.</summary>
    public static Sequence From(IEnumerable<Rational> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var list = new List<Rational>();
        foreach (var v in values)
        {
            list.Add(v);
            CheckLength(list.Count, nameof(values));
        }
        return new Sequence([.. list]);
    }

    /// <summary>The coefficients of a polynomial in $w = z^{-1}$ (ascending powers) as a sequence.</summary>
    public static Sequence FromPolynomial(Polynomial<Rational> polynomial)
    {
        ArgumentNullException.ThrowIfNull(polynomial);
        CheckLength(polynomial.Coefficients.Length, nameof(polynomial));
        return new Sequence([.. polynomial.Coefficients]);
    }

    /// <summary>The unit impulse $\delta[n]$ over <paramref name="length"/> samples: $1, 0, 0, \dots$</summary>
    public static Sequence Impulse(int length)
    {
        CheckLength(length, nameof(length));
        var v = new Rational[length];
        if (length > 0)
        {
            v[0] = Rational.One;
        }

        return new Sequence(v);
    }

    /// <summary>The unit step $u[n]$ over <paramref name="length"/> samples: $1, 1, 1, \dots$</summary>
    public static Sequence Step(int length)
    {
        CheckLength(length, nameof(length));
        return new Sequence(Enumerable.Repeat(Rational.One, length).ToArray());
    }

    internal static void CheckLength(int length, string name)
    {
        if (length < 0 || length > MaxLength)
        {
            throw new ArgumentOutOfRangeException(name, length, $"The length must be between 0 and {MaxLength}.");
        }
    }

    /// <summary>The number of stored samples.</summary>
    public int Length => _values.Length;

    /// <summary>The value $x[n]$; zero outside $0 \le n &lt; N$.</summary>
    public Rational this[int n] => n >= 0 && n < _values.Length ? _values[n] : Rational.Zero;

    /// <summary>The stored values.</summary>
    public ReadOnlySpan<Rational> Values => _values;

    /// <summary>A copy of the values.</summary>
    public Rational[] ToArray() => (Rational[])_values.Clone();

    /// <summary>The values as <c>double</c>.</summary>
    public double[] ToDoubles() => [.. _values.Select(v => v.ToDouble())];

    /// <summary>The energy $\sum_n x[n]^2$.</summary>
    public Rational Energy
    {
        get
        {
            var sum = Rational.Zero;
            foreach (var v in _values)
            {
                sum += v * v;
            }

            return sum;
        }
    }

    /// <summary>The polynomial $X(w) = \sum_k x[k]\,w^k$ in $w = z^{-1}$ (trailing zeros are dropped).</summary>
    public Polynomial<Rational> ToPolynomial() => Polynomial.Of(_values);

    /// <summary>
    /// The $z$-transform $X(z) = \sum_k x[k]\,z^{-k}$ of the finite sequence as an expression in <paramref name="z"/>.
    /// </summary>
    public Expression ZTransform(VariableExpression z)
    {
        ArgumentNullException.ThrowIfNull(z);
        if (_values.Length > 4096)
        {
            throw new ArgumentException("The z-transform expression is limited to 4096 terms.");
        }

        Expression sum = Expression.Constant(Rational.Zero);
        for (int k = 0; k < _values.Length; k++)
        {
            if (_values[k].IsZero)
            {
                continue;
            }

            sum += k == 0 ? Expression.Constant(_values[k]) : _values[k] * Expression.Pow(z, Expression.Constant(new Rational(-k)));
        }
        Steps.AddFormula("z-transform of a finite sequence", $@"X(z) = \sum_k x[k]\,z^{{-k}} = {sum.ToLatex()}");
        return sum;
    }

    /// <summary>The $z$-transform in the variable named <c>z</c>.</summary>
    public Expression ZTransform() => ZTransform(Expression.Variable("z"));

    /// <summary>The convolution $(x * y)[n] = \sum_k x[k]\,y[n-k]$, of length $N + M - 1$ (the product of the polynomials in $z^{-1}$).</summary>
    public Sequence Convolve(Sequence other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (_values.Length == 0 || other._values.Length == 0)
        {
            return new Sequence([]);
        }

        if ((long)_values.Length * other._values.Length > MaxProduct)
        {
            throw new ArgumentException("The exact convolution is limited to 2^24 products.");
        }

        Steps.AddFormula("Convolution", @"(x * y)[n] = \sum_k x[k]\,y[n-k]");
        var r = new Rational[_values.Length + other._values.Length - 1];
        if (TryConvolveIntegers(_values, other._values, r))
        {
            return new Sequence(r);
        }

        for (int i = 0; i < _values.Length; i++)
        {
            if (_values[i].IsZero)
            {
                continue;
            }

            for (int j = 0; j < other._values.Length; j++)
            {
                r[i + j] += _values[i] * other._values[j];
            }
        }
        return new Sequence(r);
    }

    /// <summary>
    /// Fast path of the exact convolution: when each sequence has a small common denominator the products are summed as
    /// 64-bit integers and divided once. Returns false (nothing written) when the numbers do not fit; the result is the same.
    /// </summary>
    private static bool TryConvolveIntegers(Rational[] x, Rational[] y, Rational[] result)
    {
        if (!TryScale(x, out var xi, out var dx, out var mx) || !TryScale(y, out var yi, out var dy, out var my))
        {
            return false;
        }
        // |sum| <= min(N, M) * max|x| * max|y| must stay below 2^62
        if ((double)mx * my * Math.Min(x.Length, y.Length) >= 4.0e18)
        {
            return false;
        }

        var sums = new long[result.Length];
        for (int i = 0; i < xi.Length; i++)
        {
            long a = xi[i];
            if (a == 0)
            {
                continue;
            }

            var row = sums.AsSpan(i, yi.Length);
            for (int j = 0; j < yi.Length; j++)
            {
                row[j] += a * yi[j];
            }
        }
        var d = (System.Numerics.BigInteger)dx * dy;
        for (int k = 0; k < sums.Length; k++)
        {
            result[k] = sums[k] == 0 ? Rational.Zero : new Rational(sums[k], d);
        }

        return true;
    }

    private static bool TryScale(Rational[] v, out long[] scaled, out long denominator, out long maxAbs)
    {
        scaled = []; denominator = 1; maxAbs = 0;
        var lcm = System.Numerics.BigInteger.One;
        foreach (var q in v)
        {
            var den = q.Denominator;
            if (den.IsOne)
            {
                continue;
            }

            lcm = lcm / System.Numerics.BigInteger.GreatestCommonDivisor(lcm, den) * den;
            if (lcm > (1 << 20))
            {
                return false;
            }
        }
        denominator = (long)lcm;
        scaled = new long[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var n = v[i].Numerator * (lcm / v[i].Denominator);
            if (System.Numerics.BigInteger.Abs(n) > int.MaxValue)
            {
                return false;
            }

            long m = (long)n;
            scaled[i] = m;
            if (Math.Abs(m) > maxAbs)
            {
                maxAbs = Math.Abs(m);
            }
        }
        return true;
    }

    /// <summary>
    /// The cross-correlation $r[m] = \sum_n x[n + \ell]\,y[n]$ of length $N + M - 1$; index $m$ belongs to the lag $\ell = m - (M - 1)$
    /// (it is the convolution of $x$ with the reversed $y$).
    /// </summary>
    public Sequence Correlate(Sequence other)
    {
        ArgumentNullException.ThrowIfNull(other);
        Steps.AddFormula("Cross-correlation", @"r[\ell] = \sum_n x[n + \ell]\,y[n] = (x * \tilde y)[\ell + M - 1]");
        return Convolve(other.Reverse());
    }

    /// <summary>The autocorrelation (length $2N - 1$; the middle value is the energy).</summary>
    public Sequence AutoCorrelate() => Correlate(this);

    /// <summary>The sequence in reverse order.</summary>
    public Sequence Reverse() => new([.. _values.Reverse()]);

    /// <summary>
    /// The causal moving average $y[n] = \frac{1}{W}\sum_{k=0}^{W-1} x[n-k]$ (zero before $n = 0$), the same length as $x$.
    /// </summary>
    /// <param name="window">The window length $W \ge 1$.</param>
    public Sequence MovingAverage(int window)
    {
        if (window < 1 || window > MaxLength)
        {
            throw new ArgumentOutOfRangeException(nameof(window), window, "The window must be between 1 and 2^20.");
        }

        Steps.AddFormula("Moving average", $@"y[n] = \frac{{1}}{{{window}}}\sum_{{k=0}}^{{{window - 1}}} x[n-k]");
        var r = new Rational[_values.Length];
        var running = Rational.Zero;
        for (int n = 0; n < r.Length; n++)
        {
            running += _values[n];
            if (n >= window)
            {
                running -= _values[n - window];
            }

            r[n] = running / window;
        }
        return new Sequence(r);
    }

    /// <summary>The backward difference of the given order, $y[n] = x[n] - x[n-1]$ for order 1, the same length as $x$ (zero before $n = 0$).</summary>
    public Sequence Difference(int order = 1)
    {
        if (order < 0 || order > 64)
        {
            throw new ArgumentOutOfRangeException(nameof(order), order, "The order must be between 0 and 64.");
        }

        Steps.AddFormula("Backward difference", $@"y = (1 - z^{{-1}})^{{{order}}}\,x");
        var cur = _values;
        for (int k = 0; k < order; k++)
        {
            var next = new Rational[cur.Length];
            for (int n = 0; n < cur.Length; n++)
            {
                next[n] = n == 0 ? cur[0] : cur[n] - cur[n - 1];
            }

            cur = next;
        }
        return new Sequence(cur == _values ? (Rational[])cur.Clone() : cur);
    }

    /// <summary>The running sum $y[n] = \sum_{k \le n} x[k]$, the inverse of <see cref="Difference"/>.</summary>
    public Sequence Cumulate()
    {
        Steps.AddFormula("Running sum", @"y[n] = \sum_{k=0}^{n} x[k]");
        var r = new Rational[_values.Length];
        var sum = Rational.Zero;
        for (int n = 0; n < r.Length; n++)
        {
            r[n] = sum += _values[n];
        }

        return new Sequence(r);
    }

    /// <summary>The sum of two sequences (the shorter one is padded with zeros).</summary>
    public static Sequence operator +(Sequence a, Sequence b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var r = new Rational[Math.Max(a.Length, b.Length)];
        for (int n = 0; n < r.Length; n++)
        {
            r[n] = a[n] + b[n];
        }

        return new Sequence(r);
    }

    /// <summary>The difference of two sequences.</summary>
    public static Sequence operator -(Sequence a, Sequence b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var r = new Rational[Math.Max(a.Length, b.Length)];
        for (int n = 0; n < r.Length; n++)
        {
            r[n] = a[n] - b[n];
        }

        return new Sequence(r);
    }

    /// <summary>The convolution <c>x * y</c>.</summary>
    public static Sequence operator *(Sequence a, Sequence b)
    {
        ArgumentNullException.ThrowIfNull(a);
        return a.Convolve(b);
    }

    /// <summary>The sequence scaled by a constant.</summary>
    public static Sequence operator *(Rational k, Sequence x)
    {
        ArgumentNullException.ThrowIfNull(x);
        return new Sequence([.. x._values.Select(v => k * v)]);
    }

    /// <summary>The sequence scaled by a constant.</summary>
    public static Sequence operator *(Sequence x, Rational k) => k * x;

    /// <inheritdoc />
    public bool Equals(Sequence? other) => other is not null && _values.AsSpan().SequenceEqual(other._values);

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as Sequence);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        var h = new HashCode();
        foreach (var v in _values)
        {
            h.Add(v);
        }

        return h.ToHashCode();
    }

    /// <summary>Equality of all values.</summary>
    public static bool operator ==(Sequence? a, Sequence? b) => a is null ? b is null : a.Equals(b);

    /// <summary>Negation of <c>==</c>.</summary>
    public static bool operator !=(Sequence? a, Sequence? b) => !(a == b);

    /// <inheritdoc />
    public override string ToString() => "[" + string.Join(", ", _values) + "]";

    /// <summary>LaTeX of the sample list $(x[0], x[1], \dots)$.</summary>
    public string ToLatex() => @"\left(" + string.Join(", ", _values.Select(LatexFormatter.Format)) + @"\right)";
}
