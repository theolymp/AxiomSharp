using System.Numerics;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Circuits;

// a time as constant + sum of coefficient * letter; letters stand for positive numbers
internal sealed class LinearTime : IEquatable<LinearTime>
{
    private readonly ImmutableSortedDictionary<string, Rational> _letters;

    // the variable behind each letter, so that a time gives back what went in
    private readonly ImmutableDictionary<string, Symbol> _symbols;

    private LinearTime(Rational constant, ImmutableSortedDictionary<string, Rational> letters, ImmutableDictionary<string, Symbol> symbols) =>
        (Constant, _letters, _symbols) = (constant, letters, symbols);

    public static LinearTime Zero { get; } = new(Rational.Zero, ImmutableSortedDictionary<string, Rational>.Empty.WithComparers(StringComparer.Ordinal),
        ImmutableDictionary<string, Symbol>.Empty);

    public Rational Constant { get; }

    public bool IsNumber => _letters.Count == 0;

    public bool IsZero => IsNumber && Constant.IsZero;

    public bool IsNonNegative => !Constant.IsNegative && _letters.Values.All(c => !c.IsNegative);

    public static LinearTime Of(Rational constant) => new(constant, Zero._letters, Zero._symbols);

    public static LinearTime Parse(Expression value, string what)
    {
        ArgumentNullException.ThrowIfNull(value);
        SymbolIsolation.RequireDistinctNames([value]);
        var letters = value.GetVariables().Order(StringComparer.Ordinal).ToArray();
        var ring = new MultivariatePolynomialRing(MonomialOrder.Lex, letters.Length == 0 ? ["_"] : letters);
        var (n, d) = MultivariatePolynomials.ToQuotient(ring, value, []);
        if (!d.IsConstant || n.Terms.Any(t => Enumerable.Range(0, ring.Variables.Count).Sum(i => t.Monomial[i]) > 1))
        {
            throw new NotSupportedException($"{what} must be a number or a sum of multiples of letters, not {value}.");
        }

        var scale = d.LeadingCoefficient;
        var constant = Rational.Zero;
        var result = Zero._letters.ToBuilder();
        foreach (var (monomial, coefficient) in n.Terms)
        {
            int i = Enumerable.Range(0, ring.Variables.Count).FirstOrDefault(k => monomial[k] > 0, -1);
            if (i < 0)
            {
                constant += coefficient / scale;
            }
            else
            {
                result[ring.Variables[i]] = coefficient / scale;
            }
        }

        return new(constant, result.ToImmutable(),
            value.GetSymbols().Where(s => result.ContainsKey(s.ToString())).ToImmutableDictionary(s => s.ToString()));
    }

    public static LinearTime operator +(LinearTime a, LinearTime b) => Combine(a, b, 1);

    public static LinearTime operator -(LinearTime a, LinearTime b) => Combine(a, b, -1);

    private static LinearTime Combine(LinearTime a, LinearTime b, int sign)
    {
        var letters = a._letters.ToBuilder();
        foreach (var (name, c) in b._letters)
        {
            var sum = letters.GetValueOrDefault(name) + (sign * c);
            if (sum.IsZero)
            {
                letters.Remove(name);
            }
            else
            {
                letters[name] = sum;
            }
        }

        var symbols = a._symbols.ToBuilder();
        foreach (var (name, symbol) in b._symbols)
        {
            if (symbols.TryGetValue(name, out var own) && own != symbol)
            {
                throw new ArgumentException($"Two different variables are named '{name}' among the delays; rename one of them.");
            }

            symbols[name] = symbol;
        }

        return new(a.Constant + (sign * b.Constant), letters.ToImmutable(), symbols.ToImmutable());
    }

    // true when a <= b for all positive letters
    public static bool AtMost(LinearTime a, LinearTime b) => (b - a).IsNonNegative;

    public static int Compare(LinearTime a, LinearTime b) =>
        a.Equals(b) ? 0
        : AtMost(a, b) ? -1
        : AtMost(b, a) ? 1
        : throw new InvalidOperationException(
            $"Which of the times {a} and {b} comes first depends on the values of the letters: insert numbers.");

    public Expression ToExpression()
    {
        Expression? sum = null;
        foreach (var (name, c) in _letters)
        {
            var letter = new VariableExpression(_symbols[name]);
            Expression term = c == Rational.One ? letter : Expression.Constant(c) * letter;
            sum = sum is null ? term : sum + term;
        }

        return sum is null ? Expression.Constant(Constant) : Constant.IsZero ? sum : sum + Expression.Constant(Constant);
    }

    public bool Equals(LinearTime? other) => other is not null && Constant == other.Constant && _letters.SequenceEqual(other._letters);

    public override bool Equals(object? obj) => Equals(obj as LinearTime);

    public override int GetHashCode() => _letters.Aggregate(Constant.GetHashCode(), (h, p) => HashCode.Combine(h, p.Key, p.Value));

    public override string ToString()
    {
        var parts = _letters.Select(p => p.Value == Rational.One ? p.Key : $"{p.Value}*{p.Key}").ToList();
        if (parts.Count == 0 || !Constant.IsZero)
        {
            parts.Add(Constant.ToString()!);
        }

        return string.Join(" + ", parts).Replace("+ -", "- ", StringComparison.Ordinal);
    }

    public string ToLatex() => ToExpression().ToLatex();
}

/// <summary>A delay between a smallest and a largest value: <c>new DelayRange(2, 3)</c>; one number stands for both.</summary>
public sealed record DelayRange
{
    /// <summary>The range from <paramref name="min"/> to <paramref name="max"/>.</summary>
    /// <param name="min">Smallest delay, a number or a sum of multiples of letters; not negative.</param>
    /// <param name="max">Largest delay, not certainly smaller than <paramref name="min"/>.</param>
    public DelayRange(Expression min, Expression max)
    {
        var low = Check(min);
        var high = Check(max);
        if (!low.Equals(high) && LinearTime.AtMost(high, low))
        {
            throw new ArgumentException($"The smallest delay {min} exceeds the largest delay {max}.");
        }

        (Min, Max) = (min, max);
        Source = TimeValue.SourceOfPlain(min) | TimeValue.SourceOfPlain(max);
    }

    /// <summary>A range of two durations, or of two plain numbers of seconds.</summary>
    public DelayRange(TimeValue min, TimeValue max)
        : this(min.Seconds, max.Seconds) => Source = min.Source | max.Source;

    /// <summary>A fixed delay: a duration, or plain seconds.</summary>
    public DelayRange(TimeValue delay)
        : this(delay, delay)
    {
    }

    internal TimeSource Source { get; }

    /// <summary>A fixed delay.</summary>
    public static implicit operator DelayRange(Duration<double> delay) => new((TimeValue)delay);

    /// <summary>A fixed delay.</summary>
    public static implicit operator DelayRange(Duration<Rational> delay) => new((TimeValue)delay);

    /// <summary>A fixed delay.</summary>
    public static implicit operator DelayRange(Duration<decimal> delay) => new((TimeValue)delay);

    /// <summary>Equal ends.</summary>
    public bool Equals(DelayRange? other) => other is not null && Min.Equals(other.Min) && Max.Equals(other.Max);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Min, Max);

    internal DelayRange Scale(Rational factor) =>
        new((Min * Expression.Constant(factor)).Simplify(), (Max * Expression.Constant(factor)).Simplify());

    /// <summary>A fixed delay.</summary>
    public DelayRange(Expression delay)
        : this(delay, delay)
    {
    }

    /// <summary>The smallest delay.</summary>
    public Expression Min { get; }

    /// <summary>The largest delay.</summary>
    public Expression Max { get; }

    internal LinearTime Value(DelayCorner corner) => Check(corner == DelayCorner.Min ? Min : Max);

    private static LinearTime Check(Expression value)
    {
        var time = LinearTime.Parse(value, "A delay");
        return time.IsNonNegative ? time : throw new ArgumentException($"A delay must not be negative: {value}.");
    }

    /// <inheritdoc/>
    public override string ToString() => Min.Equals(Max) ? Min.ToString()! : $"{Min}..{Max}";

    /// <summary>A fixed delay.</summary>
    public static implicit operator DelayRange(Expression delay) => new(delay);

    /// <summary>A fixed delay.</summary>
    public static implicit operator DelayRange(int delay) => new(Expression.Constant(new Rational(delay)));

    /// <summary>A fixed delay.</summary>
    public static implicit operator DelayRange(Rational delay) => new(Expression.Constant(delay));
}

/// <summary>The delays of a gate for a rising and for a falling output: <c>new GateDelay(2, 3)</c>.</summary>
/// <param name="Rise">Delay until the output rises.</param>
/// <param name="Fall">Delay until the output falls.</param>
public sealed record GateDelay(DelayRange Rise, DelayRange Fall)
{
    /// <summary>The same delay for both directions.</summary>
    public GateDelay(DelayRange delay)
        : this(delay, delay)
    {
    }

    internal LinearTime Value(bool rising, DelayCorner corner) => (rising ? Rise : Fall).Value(corner);

    internal TimeSource Source => Rise.Source | Fall.Source;

    internal GateDelay Scale(Rational factor) => new(Rise.Scale(factor), Fall.Scale(factor));

    /// <summary>The same delay for both directions.</summary>
    public static implicit operator GateDelay(Duration<double> delay) => new((DelayRange)delay);

    /// <summary>The same delay for both directions.</summary>
    public static implicit operator GateDelay(Duration<Rational> delay) => new((DelayRange)delay);

    /// <summary>The same delay for both directions.</summary>
    public static implicit operator GateDelay(Duration<decimal> delay) => new((DelayRange)delay);

    /// <inheritdoc/>
    public override string ToString() => Rise.Equals(Fall) ? Rise.ToString() : $"rise {Rise}, fall {Fall}";

    /// <summary>The same delay for both directions.</summary>
    public static implicit operator GateDelay(DelayRange delay) => new(delay);

    /// <summary>The same delay for both directions.</summary>
    public static implicit operator GateDelay(Expression delay) => new(new DelayRange(delay));

    /// <summary>The same delay for both directions.</summary>
    public static implicit operator GateDelay(int delay) => new((DelayRange)delay);

    /// <summary>The same delay for both directions.</summary>
    public static implicit operator GateDelay(Rational delay) => new((DelayRange)delay);
}

/// <summary>Which end of a <see cref="DelayRange"/> a computation uses.</summary>
public enum DelayCorner
{
    /// <summary>The largest delays.</summary>
    Max,

    /// <summary>The smallest delays.</summary>
    Min,
}

/// <summary>Whether a <see cref="DelayBound"/> is the largest or the smallest of its candidates.</summary>
public enum BoundKind
{
    /// <summary>The largest candidate.</summary>
    Maximum,

    /// <summary>The smallest candidate.</summary>
    Minimum,
}

/// <summary>
/// The largest or smallest of several times. With numbers only one candidate remains; with letters all candidates that can be the
/// extremum for some positive values of the letters are kept.
/// </summary>
public sealed class DelayBound : IEquatable<DelayBound>
{
    private readonly ImmutableArray<LinearTime> _times;

    internal DelayBound(BoundKind kind, IEnumerable<LinearTime> times)
    {
        Kind = kind;
        var kept = new List<LinearTime>();
        foreach (var time in times)
        {
            if (kept.Any(k => Covers(k, time)))
            {
                continue;
            }

            kept.RemoveAll(k => Covers(time, k));
            kept.Add(time);
        }

        _times = kept.Count > 0 ? [.. kept] : throw new InvalidOperationException("There is no time to take the extremum of.");
    }

    private bool Covers(LinearTime a, LinearTime b) => Kind == BoundKind.Maximum ? LinearTime.AtMost(b, a) : LinearTime.AtMost(a, b);

    /// <summary>Maximum or minimum.</summary>
    public BoundKind Kind { get; }

    /// <summary>The candidates.</summary>
    public ImmutableArray<Expression> Candidates => [.. _times.Select(t => t.ToExpression())];

    /// <summary>Whether one candidate decides for all values of the letters.</summary>
    public bool IsSingle => _times.Length == 1;

    /// <summary>The value when it does not depend on which candidate wins.</summary>
    /// <exception cref="InvalidOperationException">Several candidates remain.</exception>
    public Expression Value => IsSingle ? _times[0].ToExpression()
        : throw new InvalidOperationException($"{this} depends on the values of the letters.");

    internal ImmutableArray<LinearTime> Times => _times;

    /// <summary>The value as a duration: the times of the network are seconds.</summary>
    /// <exception cref="InvalidOperationException">Letters remain, or several candidates.</exception>
    public Duration<Rational> ToDuration() => IsSingle && _times[0].IsNumber
        ? Duration<Rational>.FromSeconds(_times[0].Constant)
        : throw new InvalidOperationException($"{this} has letters: insert values with For.");

    /// <summary>The value for given values of all letters: <c>bound.For(a.Is(2), b.Is(5))</c>.</summary>
    /// <exception cref="ArgumentException">A letter has no value.</exception>
    public Rational For(params Binding[] values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var results = _times.Select(time =>
        {
            var e = values.Aggregate(time.ToExpression(), (f, b) => f.Substitute(b.Name, Expression.Constant(b.Value)));
            var number = LinearTime.Parse(e, "A time");
            return number.IsNumber ? number.Constant : throw new ArgumentException($"Give a value to every letter of {this}.", nameof(values));
        }).ToList();
        return Kind == BoundKind.Maximum ? results.Max() : results.Min();
    }

    /// <summary>A number or letter expression as it stands, or <c>max(...)</c> and <c>min(...)</c>.</summary>
    public override string ToString() => IsSingle ? _times[0].ToString()
        : $"{(Kind == BoundKind.Maximum ? "max" : "min")}({string.Join(", ", _times)})";

    /// <summary>The LaTeX form.</summary>
    public string ToLatex() => IsSingle ? _times[0].ToLatex()
        : $"\\{(Kind == BoundKind.Maximum ? "max" : "min")}\\left({string.Join(", ", _times.Select(t => t.ToLatex()))}\\right)";

    /// <inheritdoc/>
    public bool Equals(DelayBound? other) => other is not null && Kind == other.Kind && _times.ToHashSet().SetEquals(other._times);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as DelayBound);

    /// <inheritdoc/>
    public override int GetHashCode() => _times.Aggregate((int)Kind, (h, t) => h ^ t.GetHashCode());
}
