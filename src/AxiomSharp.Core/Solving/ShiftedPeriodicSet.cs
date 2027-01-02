using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Notation;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Solving;

/// <summary>
/// A periodic set moved by a number that contains letters, $s + A = \{s + a : a \in A\}$, such as the solutions
/// $(k, k + \pi) + 2\pi n$ of $\sin(x - k) \gt 0$: the substitution $t = x - s$ leaves an inequality in $t$ without letters,
/// whose solutions are $A$ (<see cref="Unshifted"/>).
/// </summary>
public sealed record ShiftedPeriodicSet : IMathFormattable
{
    internal ShiftedPeriodicSet(PeriodicIntervalSet unshifted, Expression shift) => (Unshifted, Shift) = (unshifted, shift);

    /// <summary>The set $A$ before the shift, without letters.</summary>
    public PeriodicIntervalSet Unshifted { get; }

    /// <summary>The shift $s$, an expression in the letters.</summary>
    public Expression Shift { get; }

    /// <summary>The integer that numbers the repetitions.</summary>
    public VariableExpression Index => Unshifted.Index;

    /// <summary>The set for the given values of the letters, <c>set.At(k.Is(2))</c>.</summary>
    /// <exception cref="ArgumentException">A letter of the shift has no value, or a value is for a letter that the shift does not contain.</exception>
    public PeriodicIntervalSet At(params ReadOnlySpan<Binding> values)
    {
        var shift = Shift;
        foreach (var value in values)
        {
            if (!Shift.GetVariables().Contains(value.Name))
            {
                throw new ArgumentException($"The shift {Shift} does not contain the letter {value.Name}.", nameof(values));
            }

            shift = shift.Substitute(value.Name, Expression.Constant(value.Value));
        }

        var missing = shift.GetVariables();
        if (!missing.IsEmpty)
        {
            throw new ArgumentException($"The shift {Shift} needs a value for {string.Join(", ", missing.Order(StringComparer.Ordinal))}.", nameof(values));
        }

        shift = shift.Simplify();
        return PeriodicIntervalSet.Of(Unshifted.Period, Unshifted.Cells.Intervals.Select(i =>
            new RealInterval((i.Lower! + shift).Simplify(), i.LowerClosed, (i.Upper! + shift).Simplify(), i.UpperClosed)));
    }

    /// <summary>Text such as <c>(k + 2πn, k + π + 2πn), n ∈ ℤ</c>.</summary>
    public override string ToString() => Unshifted.Write(Shift, latex: false);

    /// <summary>LaTeX of the intervals with the integer that numbers the repetitions.</summary>
    public string ToLatex() => Unshifted.Write(Shift, latex: true);
}
