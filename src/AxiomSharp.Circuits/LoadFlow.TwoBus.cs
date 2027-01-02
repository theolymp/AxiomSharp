namespace AxiomSharp.Circuits;

/// <summary>How many voltages solve a two-bus case.</summary>
public enum TwoBusStatus
{
    /// <summary>Not determined (the default value).</summary>
    Undetermined,

    /// <summary>A high and a low voltage; a stable grid runs at the high one.</summary>
    TwoSolutions,

    /// <summary>Exactly at the largest transferable power: both voltages coincide.</summary>
    CollapseLimit,

    /// <summary>More power than the line can carry.</summary>
    NoSolution,
}

/// <summary>A voltage at the load bus of a two-bus case.</summary>
/// <param name="Magnitude">The magnitude of the load voltage.</param>
/// <param name="Phasor">Real and imaginary part; the source voltage has angle zero.</param>
/// <param name="Losses">The active power lost in the line.</param>
public sealed record TwoBusVoltage(SiResult<ElectricPotential> Magnitude, ComplexExpression Phasor, SiResult<Power> Losses);

/// <summary>The exact solutions of a source feeding one load over one line.</summary>
/// <param name="Status">Two solutions, the limit, or none.</param>
/// <param name="Solutions">High voltage first; one entry at the limit, none beyond it.</param>
/// <param name="Discriminant">$(E^2 - 2(RP + XQ))^2 - 4 |Z|^2 |S|^2$.</param>
public sealed record TwoBusResult(TwoBusStatus Status, ImmutableArray<TwoBusVoltage> Solutions, Expression Discriminant)
{
    /// <inheritdoc/>
    public override string ToString() =>
        $"{Status}: {(Solutions.IsDefaultOrEmpty ? "no voltage" : string.Join(", ", Solutions.Select(v => $"{v.Magnitude.Value} V")))}";
}

public static partial class LoadFlow
{
    /// <summary>
    /// A stiff source of voltage $E$, a line $R + jX$ and a load drawing $P + jQ$: $u = |V|^2$ solves
    /// $u^2 + (2(RP + XQ) - E^2) u + |Z|^2 |S|^2 = 0$, exactly.
    /// </summary>
    public static TwoBusResult TwoBus(Si<ElectricPotential> source, ComplexImpedance line, Si<Power> active, Si<Power> reactive = default)
    {
        var e = PowerNumbers.Positive(source, "source voltage");
        var (r, x) = Parts(line);
        var p = PowerNumbers.Number(active, "load power");
        var q = reactive.ValueOrNull is null ? Rational.Zero : PowerNumbers.Number(reactive, "reactive load");
        var middle = e * e - 2 * (r * p + x * q);
        var discriminant = middle * middle - 4 * (r * r + x * x) * (p * p + q * q);

        // u is not negative for both roots exactly when the middle term is not negative
        var status = discriminant.IsNegative || middle.IsNegative ? TwoBusStatus.NoSolution
            : discriminant.IsZero ? TwoBusStatus.CollapseLimit : TwoBusStatus.TwoSolutions;
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Square of the load voltage",
                $"u^2 - {PowerNumbers.E(middle).ToLatex()}\\,u + |Z|^2|S|^2 = 0,\\ \\Delta = {PowerNumbers.E(discriminant).ToLatex()}");
        }

        var solutions = ImmutableArray.CreateBuilder<TwoBusVoltage>();
        if (status != TwoBusStatus.NoSolution)
        {
            var root = PowerNumbers.Sqrt(discriminant);
            foreach (int sign in status == TwoBusStatus.CollapseLimit ? (ReadOnlySpan<int>)[1] : [1, -1])
            {
                var u = ((PowerNumbers.E(middle) + PowerNumbers.E(sign) * root) / PowerNumbers.E(2)).Simplify();

                // E conj(V) = |V|^2 + Z conj(S)
                var real = ((u + PowerNumbers.E(r * p + x * q)) / PowerNumbers.E(e)).Simplify();
                var imaginary = PowerNumbers.E(-(x * p - r * q) / e);
                var magnitude = u is ConstantExpression c ? PowerNumbers.Sqrt(c.Value) : Expression.Sqrt(u);

                // losses R |S|^2 / u, zero for an open-ended load
                var losses = p.IsZero && q.IsZero ? PowerNumbers.E(0) : (PowerNumbers.E(r * (p * p + q * q)) / u).Simplify();
                solutions.Add(new(new(magnitude), new(real, imaginary), new(losses)));
            }
        }

        return new(status, solutions.ToImmutable(), PowerNumbers.E(discriminant));
    }

    /// <summary>
    /// The largest active power a load with the given power factor can draw over the line, where the two solutions meet:
    /// $S_{max} = \frac{E^2}{2 (|Z| + R \cos\varphi + X \sin\varphi)}$, $P_{max} = S_{max} \cos\varphi$.
    /// </summary>
    /// <param name="source">The source voltage.</param>
    /// <param name="line">The line impedance.</param>
    /// <param name="powerFactor">$\cos\varphi$ of the load, above 0 and at most 1.</param>
    /// <param name="leading">Whether the load is capacitive.</param>
    public static SiResult<Power> MaximumLoad(Si<ElectricPotential> source, ComplexImpedance line, Rational powerFactor, bool leading = false)
    {
        var e = PowerNumbers.Positive(source, "source voltage");
        var (r, x) = Parts(line);
        if (!powerFactor.IsPositive || powerFactor > Rational.One)
        {
            throw new ArgumentOutOfRangeException(nameof(powerFactor), $"The power factor lies above 0 and at most 1, not {powerFactor}.");
        }

        var sine = (PowerNumbers.Sqrt(1 - powerFactor * powerFactor) * PowerNumbers.E(leading ? -1 : 1)).Simplify();
        var below = PowerNumbers.Sqrt(r * r + x * x) + PowerNumbers.E(r * powerFactor) + PowerNumbers.E(x) * sine;
        if (!below.Evaluate(40).IsPositive)
        {
            throw new InvalidOperationException("The power is not limited for this line and load.");
        }

        return new((PowerNumbers.E(e * e * powerFactor / 2) / below).Simplify());
    }
}
