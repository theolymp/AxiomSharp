using System.Numerics;

namespace AxiomSharp.Statistics;

/// <summary>Whether the labels of a constellation differ in one bit between nearest neighbours.</summary>
public enum LabellingStatus
{
    /// <summary>Not decided.</summary>
    Unknown = 0,

    /// <summary>Every pair of points at the minimum distance differs in exactly one bit of its labels.</summary>
    Gray,

    /// <summary>Some pair at the minimum distance differs in two or more bits.</summary>
    NotGray,

    /// <summary>The number of points is not a power of two, so the points carry no bit patterns.</summary>
    NoBitLabels,
}

/// <summary>A point of a constellation with exact in-phase and quadrature coordinates.</summary>
public readonly record struct SymbolPoint(Expression I, Expression Q)
{
    /// <inheritdoc/>
    public override string ToString() => $"({I}, {Q})";
}

/// <summary>What an error rate is: the exact value of a formula, a bound or an approximation.</summary>
public enum ErrorRateKind
{
    /// <summary>Not computed (the value of a default result).</summary>
    Unknown = 0,

    /// <summary>The formula is the error probability; the value is its decimal expansion.</summary>
    Exact,

    /// <summary>The formula is an upper bound of the error probability.</summary>
    UpperBound,

    /// <summary>The formula is an approximation without a proven direction.</summary>
    Approximation,
}

/// <summary>An error probability over additive white Gaussian noise.</summary>
/// <param name="Value">The value of the formula, rounded to the requested number of significant digits.</param>
/// <param name="Kind">Whether the formula is exact, a bound or an approximation.</param>
/// <param name="Formula">The formula in $\operatorname{erfc}$.</param>
public sealed record ErrorRate(Rational Value, ErrorRateKind Kind, Expression Formula)
{
    /// <inheritdoc/>
    public override string ToString() => $"{Value.ToDouble().ToString("G6", System.Globalization.CultureInfo.InvariantCulture)} ({Kind})";
}

/// <summary>
/// A signal-to-noise ratio $E/N_0$: the energy per bit or per symbol over the one-sided noise density, as a linear ratio
/// or in decibels. Created by <see cref="PerBit"/>, <see cref="PerSymbol"/> and their decibel forms.
/// </summary>
public readonly struct SignalToNoise
{
    private readonly Expression? _linear;

    private SignalToNoise(Expression linear, bool perBit)
    {
        _linear = linear;
        IsPerBit = perBit;
    }

    /// <summary>Whether the ratio is $E_b/N_0$ (per bit) rather than $E_s/N_0$ (per symbol).</summary>
    public bool IsPerBit { get; }

    /// <summary>The linear ratio.</summary>
    public Expression Linear => _linear ?? throw new InvalidOperationException("No signal-to-noise ratio was given (default value).");

    /// <summary>$E_b/N_0$ as a linear ratio.</summary>
    public static SignalToNoise PerBit(Rational ratio) => new(Checked(ratio), true);

    /// <summary>$E_s/N_0$ as a linear ratio.</summary>
    public static SignalToNoise PerSymbol(Rational ratio) => new(Checked(ratio), false);

    /// <summary>$E_b/N_0$ in decibels, the linear ratio being $10^{x/10}$.</summary>
    public static SignalToNoise PerBitDecibels(Rational decibels) => new(PowerRatio.Decibels(decibels).Value, true);

    /// <summary>$E_s/N_0$ in decibels.</summary>
    public static SignalToNoise PerSymbolDecibels(Rational decibels) => new(PowerRatio.Decibels(decibels).Value, false);

    internal static SignalToNoise FromExpression(Expression linear, bool perBit) => new(linear, perBit);

    private static Expression Checked(Rational ratio) => ratio.IsPositive
        ? Expression.Constant(ratio)
        : throw new ArgumentOutOfRangeException(nameof(ratio), ratio, "A signal-to-noise ratio is positive.");

    /// <inheritdoc/>
    public override string ToString() => _linear is null ? "no ratio" : $"{(IsPerBit ? "Eb" : "Es")}/N0 = {_linear}";
}

/// <summary>
/// A constellation: a finite set of points of the complex plane. The index of a point in <see cref="Points"/> is its
/// label, the bit pattern it carries. Error rates assume equally likely symbols, additive white Gaussian noise of
/// one-sided density $N_0$ and the detector that chooses the nearest point.
/// </summary>
public sealed class Constellation
{
    private enum Shape
    {
        Points,
        Phases,
        Square,
    }

    private readonly Shape _shape;
    private readonly (double I, double Q)[] _approximate;
    private readonly (Rational I, Rational Q)[] _values;

    private Constellation(Shape shape, string name, ImmutableArray<SymbolPoint> points, (Rational, Rational)[] values, Expression meanEnergy, Expression distanceSquared)
    {
        _shape = shape;
        Name = name;
        Points = points;
        _values = values;
        _approximate = [.. values.Select(v => (v.Item1.ToDouble(), v.Item2.ToDouble()))];
        MeanEnergy = meanEnergy;
        MinimumDistanceSquared = distanceSquared;
    }

    /// <summary>A display name.</summary>
    public string Name { get; }

    /// <summary>The points; the index of a point is its label.</summary>
    public ImmutableArray<SymbolPoint> Points { get; }

    /// <summary>The number of points.</summary>
    public int Size => Points.Length;

    /// <summary>The number of bits per symbol; null if the size is not a power of two.</summary>
    public int? BitsPerSymbol => BitOperations.IsPow2(Size) ? BitOperations.Log2((uint)Size) : null;

    /// <summary>The mean energy $\frac1M\sum_k\lvert s_k\rvert^2$.</summary>
    public Expression MeanEnergy { get; }

    /// <summary>The smallest squared distance of two points.</summary>
    public Expression MinimumDistanceSquared { get; }

    /// <summary>The smallest distance of two points.</summary>
    public Expression MinimumDistance => Expression.Sqrt(MinimumDistanceSquared).Simplify();

    /// <summary>Two points $\pm1$; label $0$ is $+1$.</summary>
    public static Constellation Bpsk { get; } = PhaseShift(2);

    /// <summary>Four points $(\pm1,\pm1)$, the square constellation of size $4$, Gray labelled.</summary>
    public static Constellation Qpsk { get; } = SquareQam(4);

    /// <summary>
    /// $M$ points $e^{2\pi ik/M}$ of the unit circle. For a power of two, point $k$ carries the Gray label
    /// $k\oplus\lfloor k/2\rfloor$, otherwise the label $k$.
    /// </summary>
    public static Constellation PhaseShift(int order)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(order, 2);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(order, 4096);
        var points = new SymbolPoint[order];
        var values = new (Rational, Rational)[order];
        var pi = RationalMath.Pi(40);
        for (int k = 0; k < order; k++)
        {
            int label = BitOperations.IsPow2(order) ? k ^ (k >> 1) : k;
            var angle = Expression.Constant(new Rational(2 * k, order)) * Expression.Pi;
            points[label] = new SymbolPoint(Fn.Cos(angle).Simplify(), Fn.Sin(angle).Simplify());
            var radians = pi * new Rational(2 * k, order);
            values[label] = (RationalMath.Round(RationalMath.Cos(radians, 35), 30), RationalMath.Round(RationalMath.Sin(radians, 35), 30));
        }

        var half = (Expression.Pi / Expression.Constant(order));
        var distance = (4 * Expression.Pow(Fn.Sin(half), Expression.Constant(2))).Simplify();
        return new Constellation(Shape.Phases, $"{order}-PSK", [.. points], values, Expression.Constant(1), distance);
    }

    /// <summary>
    /// The square constellation with $M=L^2$ points, $L$ a power of two: both coordinates run through
    /// $-(L-1),\dots,-1,1,\dots,L-1$. The upper half of the label is the Gray label of the first coordinate, the lower
    /// half that of the second; label $0$ is the corner $(L-1,L-1)$.
    /// </summary>
    public static Constellation SquareQam(int order)
    {
        int bits = order > 0 && BitOperations.IsPow2(order) ? BitOperations.Log2((uint)order) : 0;
        if (bits < 2 || bits % 2 != 0 || bits > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(order), order, "A square constellation has 4, 16, 64, 256, 1024 or 4096 points.");
        }

        int side = 1 << (bits / 2);
        var points = new SymbolPoint[order];
        var values = new (Rational, Rational)[order];
        for (int i = 0; i < side; i++)
        {
            for (int q = 0; q < side; q++)
            {
                int label = ((i ^ (i >> 1)) << (bits / 2)) | (q ^ (q >> 1));
                Rational x = side - 1 - 2 * i, y = side - 1 - 2 * q;
                values[label] = (x, y);
                points[label] = new SymbolPoint(Expression.Constant(x), Expression.Constant(y));
            }
        }

        return new Constellation(Shape.Square, $"{order}-QAM", [.. points], values, Expression.Constant(new Rational(2 * (order - 1), 3)), Expression.Constant(4));
    }

    /// <summary>Own points with exact coordinates; the position in the list is the label.</summary>
    /// <exception cref="ArgumentException">Fewer than two points, or a point occurs twice.</exception>
    public static Constellation Of(params ReadOnlySpan<(Rational I, Rational Q)> points)
    {
        if (points.Length < 2 || points.Length > 4096)
        {
            throw new ArgumentException("A constellation has 2 to 4096 points.", nameof(points));
        }

        var values = points.ToArray();
        var energy = Rational.Zero;
        Rational? smallest = null;
        for (int a = 0; a < values.Length; a++)
        {
            var (x, y) = values[a];
            energy += x * x + y * y;
            for (int b = a + 1; b < values.Length; b++)
            {
                var d = Squared(values[a], values[b]);
                if (d.IsZero)
                {
                    throw new ArgumentException($"The points with the labels {a} and {b} are equal.", nameof(points));
                }

                if (smallest is not { } s || d < s)
                {
                    smallest = d;
                }
            }
        }

        var exact = values.Select(v => new SymbolPoint(Expression.Constant(v.I), Expression.Constant(v.Q)));
        return new Constellation(Shape.Points, $"{values.Length} points", [.. exact], values, Expression.Constant(energy / values.Length), Expression.Constant(smallest!.Value));
    }

    private static Rational Squared((Rational I, Rational Q) a, (Rational I, Rational Q) b)
    {
        var dx = a.I - b.I;
        var dy = a.Q - b.Q;
        return dx * dx + dy * dy;
    }

    /// <summary>Whether the labels are a Gray labelling: nearest neighbours differ in exactly one bit.</summary>
    public LabellingStatus Labelling
    {
        get
        {
            if (BitsPerSymbol is null)
            {
                return LabellingStatus.NoBitLabels;
            }

            // the points of the named shapes are known to their last digits, own points exactly
            var tolerance = _shape == Shape.Phases ? new Rational(1, BigInteger.Pow(10, 20)) : Rational.Zero;
            Rational? smallest = null;
            for (int a = 0; a < Size; a++)
            {
                for (int b = a + 1; b < Size; b++)
                {
                    var d = Squared(_values[a], _values[b]);
                    if (smallest is not { } s || d < s)
                    {
                        smallest = d;
                    }
                }
            }

            for (int a = 0; a < Size; a++)
            {
                for (int b = a + 1; b < Size; b++)
                {
                    if (Squared(_values[a], _values[b]) - smallest!.Value <= tolerance && BitOperations.PopCount((uint)(a ^ b)) != 1)
                    {
                        return LabellingStatus.NotGray;
                    }
                }
            }

            return LabellingStatus.Gray;
        }
    }

    /// <summary>The label of the point nearest to the received value; ties go to the smaller label.</summary>
    public int Detect(Rational i, Rational q)
    {
        int best = 0;
        var distance = Squared(_values[0], (i, q));
        for (int k = 1; k < _values.Length; k++)
        {
            var d = Squared(_values[k], (i, q));
            if (d < distance)
            {
                (best, distance) = (k, d);
            }
        }

        return best;
    }

    /// <summary>The label of the nearest point in binary floating point (for simulations; allocation free).</summary>
    public int Detect(double i, double q)
    {
        if (!double.IsFinite(i) || !double.IsFinite(q))
        {
            throw new ArgumentException("A received value is finite.", nameof(i));
        }

        int best = 0;
        double distance = double.PositiveInfinity;
        for (int k = 0; k < _approximate.Length; k++)
        {
            double dx = _approximate[k].I - i, dy = _approximate[k].Q - q;
            double d = dx * dx + dy * dy;
            if (d < distance)
            {
                (best, distance) = (k, d);
            }
        }

        return best;
    }

    /// <summary>
    /// The probability that the wrong point is detected, to <paramref name="digits"/> significant digits. It is exact for
    /// two and four phases and for square constellations. For more phases the two half-planes beyond the neighbouring
    /// decision borders give an upper bound; own points give the union bound over all pairs.
    /// </summary>
    public ErrorRate SymbolErrorRate(SignalToNoise ratio, int digits = 20)
    {
        CheckDigits(digits);
        var gamma = PerSymbol(ratio);
        var terms = new ErfcSum(digits);
        if (_shape == Shape.Square || _shape == Shape.Phases && Size <= 4)
        {
            // one axis: p = w erfc(sqrt(a)), both axes: p (2 - p)
            var side = _shape == Shape.Square ? (int)Math.Round(Math.Sqrt(Size)) : 2;
            var argument = _shape == Shape.Square
                ? Expression.Constant(new Rational(3, 2 * (Size - 1))) * gamma
                : gamma / Expression.Constant((Rational)Size / 2);
            var weight = _shape == Shape.Square ? new Rational(side - 1, side) : Rational.Half;
            terms.Add(weight, argument);
            if (_shape == Shape.Square || Size == 4)
            {
                var value = terms.Value;
                var formula = terms.Formula;
                return new ErrorRate(
                    RationalMath.RoundRelative(value * (2 - value), digits),
                    ErrorRateKind.Exact,
                    formula * (2 - formula));
            }

            return terms.Result(ErrorRateKind.Exact);
        }

        if (_shape == Shape.Phases)
        {
            var sine = Fn.Sin(Expression.Pi / Expression.Constant(Size));
            terms.Add(Rational.One, gamma * Expression.Pow(sine, Expression.Constant(2)));
            return terms.Result(ErrorRateKind.UpperBound);
        }

        Pairs(terms, gamma, bits: false);
        return terms.Result(ErrorRateKind.UpperBound);
    }

    /// <summary>
    /// The probability that a bit is wrong, to <paramref name="digits"/> significant digits. It is exact for two and four
    /// phases and square constellations with their labels. For more phases it is the approximation
    /// $P_s/\log_2M$ built on the bound of the symbol errors; own points give the union bound weighted by the
    /// differing bits.
    /// </summary>
    /// <exception cref="InvalidOperationException">The points carry no bit patterns.</exception>
    public ErrorRate BitErrorRate(SignalToNoise ratio, int digits = 20)
    {
        CheckDigits(digits);
        if (BitsPerSymbol is not { } bits)
        {
            throw new InvalidOperationException($"{Size} points carry no bit patterns, so there is no bit error rate.");
        }

        var gamma = PerSymbol(ratio);
        var terms = new ErfcSum(digits);
        if (_shape == Shape.Phases && Size <= 4)
        {
            terms.Add(Rational.Half, gamma / Expression.Constant(bits));
            return terms.Result(ErrorRateKind.Exact);
        }

        if (_shape == Shape.Square)
        {
            // each coordinate is a row of L levels with half spacing 1; the decision regions are intervals
            int side = 1 << (bits / 2);
            var argument = Expression.Constant(new Rational(3, 2 * (Size - 1))) * gamma;
            var weights = new Rational[2 * side];
            var share = new Rational(1, 2 * side * (bits / 2));
            for (int sent = 0; sent < side; sent++)
            {
                for (int decided = 0; decided < side; decided++)
                {
                    if (decided == sent)
                    {
                        continue;
                    }

                    int errors = BitOperations.PopCount((uint)((sent ^ (sent >> 1)) ^ (decided ^ (decided >> 1))));
                    int steps = Math.Abs(decided - sent);
                    weights[2 * steps - 1] += share * errors;
                    if (decided != 0 && decided != side - 1)
                    {
                        weights[2 * steps + 1] -= share * errors;
                    }
                }
            }

            for (int k = 1; k < weights.Length; k += 2)
            {
                if (!weights[k].IsZero)
                {
                    terms.Add(weights[k], argument * Expression.Constant(k * k));
                }
            }

            return terms.Result(ErrorRateKind.Exact);
        }

        if (_shape == Shape.Phases)
        {
            var sine = Fn.Sin(Expression.Pi / Expression.Constant(Size));
            terms.Add(new Rational(1, bits), gamma * Expression.Pow(sine, Expression.Constant(2)));
            return terms.Result(ErrorRateKind.Approximation);
        }

        Pairs(terms, gamma, bits: true);
        return terms.Result(ErrorRateKind.UpperBound);
    }

    // union bound: P(j nearer than i) = erfc(d_ij / (2 sqrt(N0))) / 2 with N0 = mean energy / gamma
    private void Pairs(ErfcSum terms, Expression gamma, bool bits)
    {
        var energy = Rational.Zero;
        foreach (var (x, y) in _values)
        {
            energy += x * x + y * y;
        }

        energy /= Size;
        var weights = new SortedDictionary<Rational, Rational>();
        var share = new Rational(1, Size * (bits ? BitsPerSymbol!.Value : 1));
        for (int a = 0; a < Size; a++)
        {
            for (int b = 0; b < Size; b++)
            {
                if (a != b)
                {
                    var d = Squared(_values[a], _values[b]);
                    weights[d] = weights.GetValueOrDefault(d) + share * (bits ? BitOperations.PopCount((uint)(a ^ b)) : 1) / 2;
                }
            }
        }

        foreach (var (d, weight) in weights)
        {
            terms.Add(weight, gamma * Expression.Constant(d / (4 * energy)));
        }
    }

    private Expression PerSymbol(SignalToNoise ratio)
    {
        if (!ratio.IsPerBit)
        {
            return ratio.Linear;
        }

        var bits = BitsPerSymbol ?? throw new InvalidOperationException($"{Size} points carry no bit patterns: give the ratio per symbol.");
        return (ratio.Linear * Expression.Constant(bits)).Simplify();
    }

    private static void CheckDigits(int digits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, 100);
    }

    // a sum of w erfc(sqrt(a)) with its value
    private sealed class ErfcSum(int digits)
    {
        private readonly int _work = digits + 10;
        private Expression? _formula;
        private Rational _value;

        public Rational Value => _value;

        public Expression Formula => _formula ?? Expression.Constant(0);

        public void Add(Rational weight, Expression squared)
        {
            var a = squared.Evaluate(EvaluationContext.Empty.WithDigits(_work + 10));
            var root = RationalMath.RoundRelative(RationalMath.Sqrt(a, _work + 10), _work + 5);
            _value += weight * SpecialFunctions.Erfc(root, _work);
            var term = Expression.Constant(weight) * Fn.Erfc(Expression.Sqrt(squared).Simplify());
            _formula = _formula is null ? term : _formula + term;
        }

        public ErrorRate Result(ErrorRateKind kind) => new(RationalMath.RoundRelative(_value, digits), kind, Formula);
    }

    /// <summary>The name and the number of points.</summary>
    public override string ToString() => Name;
}
