using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.FunctionalAnalysis;

/// <summary>
/// An unknown number in $[-1, 1]$ that several affine forms may share: the source of their correlation. Symbols are
/// objects and are told apart by identity; the name is only printed.
/// </summary>
public sealed class NoiseSymbol
{
    private static long _count;

    /// <summary>A new symbol, independent of all others.</summary>
    public NoiseSymbol(string? name = null)
    {
        Number = Interlocked.Increment(ref _count);
        Name = name ?? $"ε{Number}";
    }

    internal long Number { get; }

    /// <summary>The printed name.</summary>
    public string Name { get; }

    /// <inheritdoc/>
    public override string ToString() => Name;
}

/// <summary>One term $x_i\,\varepsilon_i$ of an affine form.</summary>
public readonly record struct NoiseTerm(NoiseSymbol Symbol, Rational Coefficient);

/// <summary>
/// An affine form $\hat x = x_0 + \sum_i x_i \varepsilon_i$ with exact rational $x_0$, $x_i$ and shared noise symbols
/// $\varepsilon_i \in [-1, 1]$. It encloses a quantity in this sense: there is one choice of all symbols for which every
/// form built from them equals the quantity it stands for. Sums, differences and multiples by rationals are exact, so
/// $\hat x - \hat x$ is 0. Every nonlinear operation replaces what is not affine by a new symbol whose coefficient bounds it.
/// </summary>
/// <remarks>
/// A function $f$ on the range $[a, b]$ of the argument is replaced by $\alpha x + d$, where $d = f(x) - \alpha x$ is
/// bounded with a proof: if $f' - \alpha$ has one sign, $d$ is monotone and lies between $d(a)$ and $d(b)$ (exp, ln, sqrt,
/// reciprocal); otherwise the mean value theorem gives $d(x) \in d(m) + (f'([a, b]) - \alpha)\,[-w/2, w/2]$ with the midpoint
/// $m$ and the width $w$ (sin, cos). Values of functions carry the accuracy of <see cref="RationalMath"/>; coefficients are
/// rounded to <c>digits</c> decimals and the rounding goes into the new symbol.
/// </remarks>
public sealed class AffineForm : IEquatable<AffineForm>
{
    /// <summary>The number of decimals of the coefficients after a nonlinear operation, unless another is asked for.</summary>
    public const int DefaultDigits = 30;

    private AffineForm(Rational center, ImmutableArray<NoiseTerm> terms)
        => (Center, Terms) = (center, terms);

    /// <summary>The central value $x_0$.</summary>
    public Rational Center { get; }

    /// <summary>The terms with a coefficient other than 0, in the order in which their symbols were made.</summary>
    public ImmutableArray<NoiseTerm> Terms { get; }

    /// <summary>$r = \sum_i |x_i|$.</summary>
    public Rational Radius => Terms.Aggregate(Rational.Zero, (sum, t) => sum + Rational.Abs(t.Coefficient));

    /// <summary>The range $[x_0 - r, x_0 + r]$. The correlation with other forms is lost.</summary>
    public RationalInterval ToInterval()
    {
        var r = Radius;
        return new(Center - r, Center + r);
    }

    /// <summary>The coefficient of a symbol, 0 if the form does not depend on it.</summary>
    public Rational CoefficientOf(NoiseSymbol symbol) => Terms.FirstOrDefault(t => t.Symbol == symbol).Coefficient;

    /// <summary>An exact number.</summary>
    public static AffineForm Constant(Rational value) => new(value, []);

    /// <summary>
    /// A quantity known to lie in the interval: its midpoint plus half its width times a symbol. Two calls without a symbol
    /// give independent quantities.
    /// </summary>
    /// <exception cref="ArgumentException">The lower end is above the upper one.</exception>
    public static AffineForm From(RationalInterval range, NoiseSymbol? symbol = null)
    {
        if (range.Lower > range.Upper)
        {
            throw new ArgumentException($"The interval [{range.Lower}, {range.Upper}] is empty.", nameof(range));
        }

        var radius = range.Width / 2;
        return new(range.Midpoint, radius.IsZero ? [] : [new(symbol ?? new NoiseSymbol(), radius)]);
    }

    /// <summary>A quantity known to lie between the two numbers.</summary>
    public static AffineForm From(Rational lower, Rational upper, NoiseSymbol? symbol = null) => From(new RationalInterval(lower, upper), symbol);

    /// <summary>An exact number as a form.</summary>
    public static implicit operator AffineForm(Rational value) => Constant(value);

    /// <summary>An integer as a form.</summary>
    public static implicit operator AffineForm(int value) => Constant(value);

    // a x + b y + c over the common symbols, exact
    private static AffineForm Combine(Rational a, AffineForm x, Rational b, AffineForm y, Rational c)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        var terms = new SortedDictionary<long, NoiseTerm>();
        foreach (var t in x.Terms)
        {
            terms[t.Symbol.Number] = new(t.Symbol, a * t.Coefficient);
        }

        foreach (var t in y.Terms)
        {
            var old = terms.TryGetValue(t.Symbol.Number, out var present) ? present.Coefficient : Rational.Zero;
            terms[t.Symbol.Number] = new(t.Symbol, old + (b * t.Coefficient));
        }

        return new((a * x.Center) + (b * y.Center) + c, [.. terms.Values.Where(t => !t.Coefficient.IsZero)]);
    }

    /// <summary>Exact sum.</summary>
    public static AffineForm operator +(AffineForm x, AffineForm y) => Combine(1, x, 1, y, 0);

    /// <summary>Exact difference.</summary>
    public static AffineForm operator -(AffineForm x, AffineForm y) => Combine(1, x, -1, y, 0);

    /// <summary>Exact negation.</summary>
    public static AffineForm operator -(AffineForm x) => Combine(-1, x, 0, Constant(0), 0);

    /// <summary>
    /// The product $x_0 y_0 + x_0 (\hat y - y_0) + y_0 (\hat x - x_0) + q$. The quadratic rest $q$ lies in the sum of
    /// $[0, x_i y_i]$ over the squares $\varepsilon_i^2 \in [0, 1]$ and of $\pm |x_i y_j + x_j y_i|$ over the pairs; its
    /// midpoint is added to the centre and half its width gets a new symbol.
    /// </summary>
    public static AffineForm operator *(AffineForm x, AffineForm y)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        var linear = Combine(y.Center, x, x.Center, y, -(x.Center * y.Center));
        if (x.Terms.IsEmpty || y.Terms.IsEmpty)
        {
            return linear;
        }

        var symbols = x.Terms.Concat(y.Terms).Select(t => t.Symbol).Distinct().ToList();
        var a = symbols.Select(x.CoefficientOf).ToArray();
        var b = symbols.Select(y.CoefficientOf).ToArray();
        Rational low = Rational.Zero, high = Rational.Zero;
        for (int i = 0; i < a.Length; i++)
        {
            var square = a[i] * b[i];
            if (square.IsNegative)
            {
                low += square;
            }
            else
            {
                high += square;
            }

            for (int j = i + 1; j < a.Length; j++)
            {
                var pair = Rational.Abs((a[i] * b[j]) + (a[j] * b[i]));
                low -= pair;
                high += pair;
            }
        }

        return Rounded(linear.Center + ((low + high) / 2), linear.Terms, (high - low) / 2, DefaultDigits);
    }

    /// <summary>The product with the reciprocal of the divisor.</summary>
    /// <exception cref="DivideByZeroException">The range of the divisor contains 0.</exception>
    public static AffineForm operator /(AffineForm x, AffineForm y)
    {
        ArgumentNullException.ThrowIfNull(y);
        return x * y.Reciprocal();
    }

    // center and terms rounded to the digits; what is lost and the given error go into one new symbol
    private static AffineForm Rounded(Rational center, IEnumerable<NoiseTerm> terms, Rational error, int digits)
    {
        var pad = new Rational(1, BigInteger.Pow(10, digits));
        var c = RationalMath.Round(center, digits);
        var lost = Rational.Abs(center - c);
        var kept = ImmutableArray.CreateBuilder<NoiseTerm>();
        foreach (var t in terms)
        {
            var rounded = RationalMath.Round(t.Coefficient, digits);
            lost += Rational.Abs(t.Coefficient - rounded);
            if (!rounded.IsZero)
            {
                kept.Add(new(t.Symbol, rounded));
            }
        }

        error += lost;
        if (!error.IsZero)
        {
            var up = RationalMath.Round(error, digits);
            kept.Add(new(new NoiseSymbol(), up < error ? up + pad : up));
        }

        return new(c, kept.ToImmutable());
    }

    /// <summary>The square, with the quadratic rest bounded as in a product.</summary>
    public AffineForm Square() => this * this;

    /// <summary>The power with an integer exponent, by repeated squaring; a negative exponent takes the reciprocal.</summary>
    /// <exception cref="DivideByZeroException">A negative exponent and a range that contains 0.</exception>
    public AffineForm Pow(int exponent)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(exponent, 1000);
        ArgumentOutOfRangeException.ThrowIfLessThan(exponent, -1000);
        if (exponent < 0)
        {
            return Pow(-exponent).Reciprocal();
        }

        AffineForm result = Constant(1), power = this;
        for (var left = exponent; left > 0; left >>= 1)
        {
            if ((left & 1) != 0)
            {
                result = result.Terms.IsEmpty && result.Center == Rational.One ? power : result * power;
            }

            if (left > 1)
            {
                power = power.Square();
            }
        }

        return result;
    }

    /// <summary>$1/x$ for a range on one side of 0.</summary>
    /// <exception cref="DivideByZeroException">The range contains 0.</exception>
    public AffineForm Reciprocal(int digits = DefaultDigits) => Reciprocal(ToInterval(), Checked(digits));

    internal AffineForm Reciprocal(RationalInterval range, int digits)
    {
        if (range.Lower <= 0 && range.Upper >= 0)
        {
            throw new DivideByZeroException($"The range {range} of the divisor contains 0.");
        }

        if (range.Width.IsZero)
        {
            return Constant(1 / range.Lower);
        }

        // -1/x^2 is largest at the end furthest from 0: a slope above it keeps 1/x - slope x decreasing
        var far = IntervalEvaluator.Hi(Rational.Abs(range.Lower), Rational.Abs(range.Upper));
        var slope = -Down(1 / (far * far), digits);
        var atLower = (1 / range.Lower) - (slope * range.Lower);
        var atUpper = (1 / range.Upper) - (slope * range.Upper);
        return Linear(slope, new(atUpper, atLower), digits);
    }

    /// <summary>$e^x$.</summary>
    public AffineForm Exp(int digits = DefaultDigits) => Apply("exp", ToInterval(), Checked(digits));

    /// <summary>$\ln x$ for a positive range.</summary>
    /// <exception cref="NotSupportedException">The range is not positive.</exception>
    public AffineForm Ln(int digits = DefaultDigits) => Apply("ln", ToInterval(), Checked(digits));

    /// <summary>$\sqrt x$ for a range without negative numbers.</summary>
    /// <exception cref="NotSupportedException">The range has a negative part.</exception>
    public AffineForm Sqrt(int digits = DefaultDigits) => Apply("sqrt", ToInterval(), Checked(digits));

    /// <summary>$\sin x$.</summary>
    public AffineForm Sin(int digits = DefaultDigits) => Apply("sin", ToInterval(), Checked(digits));

    /// <summary>$\cos x$.</summary>
    public AffineForm Cos(int digits = DefaultDigits) => Apply("cos", ToInterval(), Checked(digits));

    private static int Checked(int digits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, 1000);
        return digits;
    }

    private static Rational Down(Rational value, int digits)
    {
        var rounded = RationalMath.Round(value, digits);
        return rounded <= value ? rounded : rounded - new Rational(1, BigInteger.Pow(10, digits));
    }

    // slope x + d with d in the given interval
    private AffineForm Linear(Rational slope, RationalInterval rest, int digits)
        => Rounded((slope * Center) + rest.Midpoint, Terms.Select(t => new NoiseTerm(t.Symbol, slope * t.Coefficient)), rest.Width / 2, digits);

    // f(x) for x in the range, which may be narrower than the range of the form
    internal AffineForm Apply(string name, RationalInterval range, int digits)
    {
        var evaluator = new IntervalEvaluator(digits);
        var value = evaluator.Apply(name, range);
        if (range.Width.IsZero)
        {
            return From(value);
        }

        RationalInterval At(Rational x) => evaluator.Apply(name, new(x, x));

        // f(x) - slope x for a monotone difference: between its values at the two ends
        AffineForm Monotone(Rational slope)
        {
            var a = At(range.Lower);
            var b = At(range.Upper);
            var shiftA = slope * range.Lower;
            var shiftB = slope * range.Upper;
            return Linear(slope, new(IntervalEvaluator.Lo(a.Lower - shiftA, b.Lower - shiftB), IntervalEvaluator.Hi(a.Upper - shiftA, b.Upper - shiftB)), digits);
        }

        switch (name)
        {
            case "exp":
                return Monotone(IntervalEvaluator.Hi(Down(At(range.Lower).Lower, digits), Rational.Zero));
            case "ln" or "log":
                return Monotone(Down(1 / range.Upper, digits));
            case "sqrt":
                var root = At(range.Upper).Upper;
                return Monotone(Down(1 / (2 * root), digits));
            case "sin" or "cos":
                var derivative = evaluator.Apply(name == "sin" ? "cos" : "sin", range);
                if (name == "cos")
                {
                    derivative = IntervalEvaluator.Neg(derivative);
                }

                var slope = RationalMath.Round(derivative.Midpoint, digits);
                var middle = range.Midpoint;
                var spread = IntervalEvaluator.Hi(derivative.Upper - slope, slope - derivative.Lower) * range.Width / 2;
                var atMiddle = At(middle);
                // the linear form is only worth its symbol if it is not wider than the plain range
                if (spread * 2 >= value.Width)
                {
                    return From(value);
                }

                return Linear(slope, new(atMiddle.Lower - (slope * middle) - spread, atMiddle.Upper - (slope * middle) + spread), digits);
            default:
                return From(value);
        }
    }

    /// <summary>The same centre and the same terms. Equal forms need not stand for equal quantities unless they are built from shared symbols.</summary>
    public bool Equals(AffineForm? other) => other is not null && Center == other.Center && Terms.SequenceEqual(other.Terms);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as AffineForm);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Center, Terms.Length);

    /// <inheritdoc/>
    public override string ToString()
        => Terms.Aggregate(Center.ToString(), (text, t) => $"{text} {(t.Coefficient.IsNegative ? "-" : "+")} {Rational.Abs(t.Coefficient)}·{t.Symbol}");
}

/// <summary>The range of one variable of a box.</summary>
/// <param name="Variable">The variable.</param>
/// <param name="Range">Where its values lie.</param>
public readonly record struct VariableRange(VariableExpression Variable, RationalInterval Range);

/// <summary>Bounds of an expression over a box by interval arithmetic, by affine arithmetic and by both together.</summary>
/// <param name="Interval">Plain interval arithmetic; <c>null</c> where it fails, as on a division by a range that contains 0.</param>
/// <param name="Form">The affine form of the expression, in which the symbols of the variables are shared.</param>
/// <param name="Bound">The intersection of both, taken at every step of the expression: the enclosure to use.</param>
public sealed record AffineBounds(RationalInterval? Interval, AffineForm Form, RationalInterval Bound);

/// <summary>Enclosures of expressions over boxes.</summary>
public static class AffineArithmetic
{
    /// <summary>The range $[lower, upper]$ of a variable.</summary>
    /// <exception cref="ArgumentException">The lower end is above the upper one.</exception>
    public static VariableRange Over(this VariableExpression variable, Rational lower, Rational upper)
    {
        ArgumentNullException.ThrowIfNull(variable);
        return lower <= upper ? new(variable, new(lower, upper))
            : throw new ArgumentException($"The range [{lower}, {upper}] of {variable} is empty.", nameof(lower));
    }

    /// <summary>
    /// Bounds the expression for all values of the variables in their ranges. The functions exp, ln, sqrt, sin and cos are
    /// linearised; the other functions of interval arithmetic give a range without correlation.
    /// </summary>
    /// <exception cref="ArgumentException">A variable without a range or with two of them.</exception>
    /// <exception cref="DivideByZeroException">A divisor that neither enclosure separates from 0.</exception>
    /// <exception cref="NotSupportedException">A function without an enclosure, or arguments outside its domain.</exception>
    public static AffineBounds Bound(Expression expression, params ReadOnlySpan<VariableRange> box)
    {
        ArgumentNullException.ThrowIfNull(expression);
        var forms = new Dictionary<string, (AffineForm Form, RationalInterval Range)>(StringComparer.Ordinal);
        var ranges = new Dictionary<string, RationalInterval>(StringComparer.Ordinal);
        foreach (var side in box)
        {
            if (side.Variable is null || side.Range.Lower > side.Range.Upper)
            {
                throw new ArgumentException("A side of the box needs a variable and a range that is not empty.", nameof(box));
            }

            if (!ranges.TryAdd(side.Variable.Name, side.Range))
            {
                throw new ArgumentException($"The variable {side.Variable} has two ranges.", nameof(box));
            }

            forms.Add(side.Variable.Name, (AffineForm.From(side.Range, new NoiseSymbol(side.Variable.Name)), side.Range));
        }

        var free = expression.GetVariables().Where(v => v != "i" && !forms.ContainsKey(v)).ToList();
        if (free.Count > 0)
        {
            throw new ArgumentException($"No range is given for {string.Join(", ", free)}.", nameof(box));
        }

        var evaluator = new IntervalEvaluator(AffineForm.DefaultDigits);
        RationalInterval? plain;
        try
        {
            plain = evaluator.Evaluate(expression, ranges);
        }
        catch (Exception e) when (e is NotSupportedException or DivideByZeroException)
        {
            plain = null;
        }

        var (form, range) = Walk(expression, forms, evaluator);
        return new(plain, form, range);
    }

    private static (AffineForm Form, RationalInterval Range) Walk(Expression e,
        Dictionary<string, (AffineForm Form, RationalInterval Range)> variables, IntervalEvaluator evaluator)
    {
        static (AffineForm, RationalInterval) Meet(AffineForm form, RationalInterval? other)
        {
            var own = form.ToInterval();
            return (form, other is { } o ? new(IntervalEvaluator.Hi(own.Lower, o.Lower), IntervalEvaluator.Lo(own.Upper, o.Upper)) : own);
        }

        (AffineForm Form, RationalInterval Range) Next(Expression child) => Walk(child, variables, evaluator);
        var digits = AffineForm.DefaultDigits;
        switch (e)
        {
            case ConstantExpression c:
                return (AffineForm.Constant(c.Value), new(c.Value, c.Value));
            case VariableExpression v when variables.TryGetValue(v.Name, out var found):
                return found;
            case AddExpression a:
                {
                    var (x, y) = (Next(a.Left), Next(a.Right));
                    return Meet(x.Form + y.Form, evaluator.Add(x.Range, y.Range));
                }

            case SubtractExpression s:
                {
                    var (x, y) = (Next(s.Left), Next(s.Right));
                    return Meet(x.Form - y.Form, evaluator.Add(x.Range, IntervalEvaluator.Neg(y.Range)));
                }

            case NegateExpression n:
                {
                    var x = Next(n.Operand);
                    return Meet(-x.Form, IntervalEvaluator.Neg(x.Range));
                }

            // a factor times itself is a square, which is not negative
            case MultiplyExpression m when m.Left.Equals(m.Right):
                {
                    var x = Next(m.Left);
                    return Meet(x.Form.Square(), evaluator.IntPower(x.Range, 2));
                }

            case MultiplyExpression m:
                {
                    var (x, y) = (Next(m.Left), Next(m.Right));
                    return Meet(x.Form * y.Form, evaluator.Mul(x.Range, y.Range));
                }

            case DivideExpression d:
                {
                    var (x, y) = (Next(d.Left), Next(d.Right));
                    var inverse = Meet(y.Form.Reciprocal(y.Range, digits), evaluator.Reciprocal(y.Range));
                    return Meet(x.Form * inverse.Item1, evaluator.Mul(x.Range, inverse.Item2));
                }

            case PowerExpression { Exponent: ConstantExpression { Value: var q } } p when q.Denominator.IsOne && BigInteger.Abs(q.Numerator) <= 1000:
                {
                    var x = Next(p.Base);
                    var n = (int)q.Numerator;
                    var range = evaluator.IntPower(x.Range, n);
                    var form = n >= 0 ? x.Form.Pow(n) : x.Form.Pow(-n).Reciprocal(evaluator.IntPower(x.Range, -n), digits);
                    return Meet(form, range);
                }

            case PowerExpression { Exponent: ConstantExpression { Value: var half } } p when half == new Rational(1, 2):
                {
                    var x = Next(p.Base);
                    return Meet(x.Form.Apply("sqrt", x.Range, digits), evaluator.Apply("sqrt", x.Range));
                }

            // any other power: the enclosure of the base and of the exponent, without correlation
            case PowerExpression p:
                {
                    var x = Next(p.Base);
                    var y = Next(p.Exponent);
                    var exponent = p.Exponent is ConstantExpression ? p.Exponent : Expression.Variable("#e");
                    var power = evaluator.Evaluate(new PowerExpression(Expression.Variable("#b"), exponent),
                        new Dictionary<string, RationalInterval>(StringComparer.Ordinal) { ["#b"] = x.Range, ["#e"] = y.Range });
                    return (AffineForm.From(power), power);
                }

            case FunctionExpression { FunctionName: not ("pi" or "e") } f:
                {
                    var x = Next(f.Argument);
                    return Meet(x.Form.Apply(f.FunctionName, x.Range, digits), evaluator.Apply(f.FunctionName, x.Range));
                }

            default:
                var value = evaluator.Evaluate(e, variables.ToDictionary(p => p.Key, p => p.Value.Range, StringComparer.Ordinal));
                return (AffineForm.From(value), value);
        }
    }
}
