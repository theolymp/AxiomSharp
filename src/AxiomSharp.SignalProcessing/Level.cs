using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>
/// A logarithmic level in decibels, $L = L_0 + c\,\log_{10} r$ with a rational offset $L_0$, a factor $c$ (10 for power
/// quantities, 20 for field quantities) and a ratio $r \ge 0$ that is kept exactly. A ratio of 0 is $-\infty$, never a number.
/// </summary>
/// <remarks>
/// <see cref="Value"/> is the exact expression (a rational constant when $r$ is a power of ten),
/// <see cref="Evaluate"/> the value to a number of decimals.
/// </remarks>
public sealed class Level : IMathFormattable
{
    // r = sum of Weight * 10^Exponent; a rational ratio is the single term (r, 0)
    private readonly (Rational Weight, Rational Exponent)[] _terms;
    private readonly Rational _factor;
    private readonly Rational _offset;

    private Level(Rational offset, Rational factor, (Rational, Rational)[] terms)
    {
        _offset = offset;
        _factor = factor;
        _terms = terms;
    }

    /// <summary>The level $-\infty$ of a ratio 0 (silence).</summary>
    public static Level NegativeInfinity { get; } = new(0, 10, []);

    internal static Level Of(Rational offset, Rational factor, Rational ratio) =>
        ratio.IsNegative ? throw new ArgumentOutOfRangeException(nameof(ratio), ratio, "A ratio must not be negative.")
            : ratio.IsZero ? NegativeInfinity : new Level(offset, factor, [(ratio, 0)]);

    internal static Level Sum(Rational offset, Rational factor, IEnumerable<(Rational Weight, Rational Exponent)> terms)
    {
        var kept = terms.Where(t => !t.Weight.IsZero).ToArray();
        return kept.Length == 0 ? NegativeInfinity : new Level(offset, factor, kept);
    }

    /// <summary>Whether the level is $-\infty$.</summary>
    public bool IsNegativeInfinity => _terms.Length == 0;

    /// <summary>The exact value in decibels, or <c>null</c> for $-\infty$.</summary>
    public Expression? Value
    {
        get
        {
            if (IsNegativeInfinity)
            {
                return null;
            }

            if (RationalRatio() is { } r && PowerOfTen(r) is { } k)
            {
                return Expression.Constant(_offset + _factor * k);
            }

            Expression ratio;
            if (RationalRatio() is { } q)
            {
                ratio = Expression.Constant(q);
            }
            else
            {
                ratio = Expression.Constant(Rational.Zero);
                for (int i = 0; i < _terms.Length; i++)
                {
                    var (w, e) = _terms[i];
                    Expression term = e.IsZero ? Expression.Constant(w)
                        : w * Expression.Pow(Expression.Constant(new Rational(10)), Expression.Constant(e));
                    ratio = i == 0 ? term : ratio + term;
                }
            }

            var log = Expression.Constant(_factor) * Expression.Log(ratio) / Expression.Log(Expression.Constant(new Rational(10)));
            return _offset.IsZero ? log : Expression.Constant(_offset) + log;
        }
    }

    /// <summary>The level to <paramref name="digits"/> decimals, or <c>null</c> for $-\infty$. Exact if the ratio is a power of ten.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Digits outside 1 to 500.</exception>
    public Rational? Evaluate(int digits = RationalMath.DefaultDigits)
    {
        Precise.CheckDigits(digits);
        return EvaluateCore(digits);
    }

    // without the limit on the digits, for callers that need guard digits
    internal Rational? EvaluateCore(int digits)
    {
        if (IsNegativeInfinity)
        {
            return null;
        }

        var ratio = RationalRatio();
        if (ratio is { } r0 && PowerOfTen(r0) is { } k)
        {
            return _offset + _factor * k;
        }

        int work = digits + Precise.Magnitude(_factor) + 6;
        if (ratio is not { } r)
        {
            // the sum is at least its largest term with exponent 0 (or the smallest weight)
            int extra = work + _terms.Max(t => Precise.Magnitude(t.Weight)) + 4;
            r = Rational.Zero;
            foreach (var (w, e) in _terms)
            {
                r += w * (e.IsInteger ? Rational.Pow(10, (int)e.Numerator) : Precise.Exp10(e, extra));
            }
        }

        return RationalMath.Round(_offset + _factor * RationalMath.Log(r, 10, work), digits + 1);
    }

    /// <summary>The level as <c>double</c> (<see cref="double.NegativeInfinity"/> for $-\infty$).</summary>
    public double ToDouble() => Evaluate(25)?.ToDouble() ?? double.NegativeInfinity;

    // this - other, for levels with rational ratios and the same factor
    internal Level Minus(Level other) =>
        IsNegativeInfinity || other.IsNegativeInfinity || _factor != other._factor
            || RationalRatio() is not { } a || other.RationalRatio() is not { } b
            ? throw new InvalidOperationException("The difference needs two finite levels of the same kind.")
            : Of(_offset - other._offset, _factor, a / b);

    // target - this
    internal Level? From(Rational target) => IsNegativeInfinity ? null : new Level(target - _offset, -_factor, _terms);

    /// <summary>The level shifted by a rational number of decibels.</summary>
    public static Level operator +(Level level, Rational decibels)
    {
        ArgumentNullException.ThrowIfNull(level);
        return level.IsNegativeInfinity ? level : new Level(level._offset + decibels, level._factor, level._terms);
    }

    /// <summary>The level lowered by a rational number of decibels.</summary>
    public static Level operator -(Level level, Rational decibels) => level + -decibels;

    /// <inheritdoc/>
    public override string ToString() => Value?.ToString() ?? "-∞";

    /// <inheritdoc/>
    public string ToLatex() => Value?.ToLatex() ?? @"-\infty";

    private Rational? RationalRatio()
    {
        var sum = Rational.Zero;
        foreach (var (w, e) in _terms)
        {
            if (!e.IsInteger || Rational.Abs(e) > 1000)
            {
                return null;
            }

            sum += w * Rational.Pow(10, (int)e.Numerator);
        }

        return sum;
    }

    // k with r = 10^k, or null
    private static int? PowerOfTen(Rational r)
    {
        var (n, sign) = r.Numerator == 1 ? (r.Denominator, -1) : r.Denominator == 1 ? (r.Numerator, 1) : (0, 0);
        if (sign == 0)
        {
            return null;
        }

        int k = 0;
        while (n % 10 == 0 && n > 1)
        {
            n /= 10;
            k++;
        }

        return n == 1 ? sign * k : null;
    }
}
