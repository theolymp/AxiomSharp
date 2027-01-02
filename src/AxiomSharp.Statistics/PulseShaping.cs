using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Statistics;

/// <summary>
/// The raised cosine pulse with symbol period $T$ and roll-off $\beta\in[0,1]$:
/// $$p(t)=\operatorname{sinc}(t/T)\,\frac{\cos(\pi\beta t/T)}{1-(2\beta t/T)^2},\qquad \operatorname{sinc}x=\frac{\sin\pi x}{\pi x}.$$
/// It is $1$ at $t=0$ and $0$ at all other multiples of $T$, so symbols do not disturb each other at the sampling
/// instants. Its spectrum ends at $(1+\beta)/(2T)$.
/// </summary>
public sealed class RaisedCosine
{
    /// <summary>A pulse: <c>new RaisedCosine(1.Milliseconds(), new Rational(1, 2))</c>. A plain number is in seconds.</summary>
    public RaisedCosine(Si<Duration> symbolPeriod, Rational rollOff)
    {
        SymbolPeriod = Quantities.Positive(symbolPeriod, nameof(symbolPeriod));
        if (rollOff.IsNegative || rollOff > Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(rollOff), rollOff, "The roll-off lies in [0, 1].");
        }

        RollOff = rollOff;
    }

    /// <summary>The symbol period in seconds.</summary>
    public Rational SymbolPeriod { get; }

    /// <summary>The roll-off $\beta$.</summary>
    public Rational RollOff { get; }

    /// <summary>The highest frequency of the spectrum, $(1+\beta)/(2T)$, in hertz.</summary>
    public Rational Bandwidth => (1 + RollOff) / (2 * SymbolPeriod);

    /// <summary>The value at a time as an exact expression; at the removable points $t=\pm T/(2\beta)$ the limit.</summary>
    public Expression At(Si<Duration> time) => AtSymbol(Quantities.Number(time, nameof(time)) / SymbolPeriod);

    // x = t / T
    internal Expression AtSymbol(Rational x)
    {
        if (x.IsZero)
        {
            return Expression.Constant(1);
        }

        if (x.IsInteger)
        {
            return Expression.Constant(0);
        }

        var px = Expression.Pi * Expression.Constant(x);
        var sinc = Fn.Sin(px) / px;
        var q = 2 * RollOff * x;
        if (q * q == Rational.One)
        {
            // cos(pi q / 2) / (1 - q^2) tends to pi / 4
            return (Expression.Pi / 4 * sinc).Simplify();
        }

        return (sinc * Fn.Cos(Expression.Pi * Expression.Constant(RollOff * x)) / Expression.Constant(1 - q * q)).Simplify();
    }

    // binary floating point, for plots
    internal double Sample(double x)
    {
        if (Math.Abs(x) < 1e-12)
        {
            return 1;
        }

        double beta = RollOff.ToDouble();
        double sinc = Math.Sin(Math.PI * x) / (Math.PI * x);
        double q = 2 * beta * x;
        return Math.Abs(1 - q * q) < 1e-9 ? Math.PI / 4 * sinc : sinc * Math.Cos(Math.PI * beta * x) / (1 - q * q);
    }

    /// <inheritdoc/>
    public override string ToString() => $"raised cosine, T = {SymbolPeriod} s, roll-off {RollOff}";
}

/// <summary>
/// An eye diagram: the signal $\sum_ka_kp(t-kT)$ of a symbol sequence, cut into pieces of two symbol periods and laid
/// on top of each other. Each trace is centred on the sampling instant of its symbol. The pulses are summed over the
/// whole sequence; the samples are binary floating point, for drawing.
/// </summary>
/// <param name="SamplesPerSymbol">The number of samples per symbol period.</param>
/// <param name="Traces">One trace per inner symbol, $2\cdot$<paramref name="SamplesPerSymbol"/>$+1$ values each.</param>
/// <param name="Symbols">The symbol at the centre of each trace.</param>
public sealed partial record EyeDiagram(int SamplesPerSymbol, ImmutableArray<ImmutableArray<double>> Traces, ImmutableArray<Rational> Symbols)
{
    /// <summary>The eye of a symbol sequence; the first and last <paramref name="margin"/> symbols only disturb their neighbours.</summary>
    public static EyeDiagram Of(RaisedCosine pulse, ReadOnlySpan<Rational> symbols, int samplesPerSymbol = 32, int margin = 4)
    {
        ArgumentNullException.ThrowIfNull(pulse);
        ArgumentOutOfRangeException.ThrowIfLessThan(samplesPerSymbol, 2);
        ArgumentOutOfRangeException.ThrowIfNegative(margin);
        if (symbols.Length <= 2 * margin)
        {
            throw new ArgumentException($"More than {2 * margin} symbols are needed.", nameof(symbols));
        }

        var values = new double[symbols.Length];
        for (int k = 0; k < symbols.Length; k++)
        {
            values[k] = symbols[k].ToDouble();
        }

        var traces = ImmutableArray.CreateBuilder<ImmutableArray<double>>();
        var centres = ImmutableArray.CreateBuilder<Rational>();
        for (int centre = margin; centre < symbols.Length - margin; centre++)
        {
            var trace = new double[2 * samplesPerSymbol + 1];
            for (int s = 0; s < trace.Length; s++)
            {
                double x = centre + (s - samplesPerSymbol) / (double)samplesPerSymbol;
                double sum = 0;
                for (int k = 0; k < values.Length; k++)
                {
                    sum += values[k] * pulse.Sample(x - k);
                }

                trace[s] = sum;
            }

            traces.Add(System.Runtime.InteropServices.ImmutableCollectionsMarshal.AsImmutableArray(trace));
            centres.Add(symbols[centre]);
        }

        return new EyeDiagram(samplesPerSymbol, traces.ToImmutable(), centres.ToImmutable());
    }

    /// <summary>
    /// The vertical opening between the positive and the negative symbols at a sample (the middle one by default):
    /// the lowest trace of a positive symbol minus the highest trace of the others. A value of $0$ or less means the
    /// eye is closed there.
    /// </summary>
    public double Opening(int? sample = null)
    {
        int s = sample ?? SamplesPerSymbol;
        ArgumentOutOfRangeException.ThrowIfNegative(s);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(s, 2 * SamplesPerSymbol);
        double low = double.PositiveInfinity, high = double.NegativeInfinity;
        for (int i = 0; i < Traces.Length; i++)
        {
            if (Symbols[i].IsPositive)
            {
                low = Math.Min(low, Traces[i][s]);
            }
            else
            {
                high = Math.Max(high, Traces[i][s]);
            }
        }

        return double.IsInfinity(low) || double.IsInfinity(high)
            ? throw new InvalidOperationException("The eye needs positive and non-positive symbols.")
            : low - high;
    }
}
