using System.Numerics;
using AxiomSharp.Core.Compilation;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.SignalProcessing;

/// <summary>Real-time recursions of digital filters.</summary>
public static class FilterRecursions
{
    /// <summary>
    /// The filter as a compiled recursion in transposed direct form II, zero initial state:
    /// $y = b_0 x + s_1$, $s_i' = s_{i+1} + b_i x - a_i y$. The exact coefficients are rounded once to <typeparamref name="T"/>.
    /// High orders with poles close together are sensitive to this rounding; use the cascaded sections of a
    /// <see cref="FilterSections"/> design then.
    /// </summary>
    public static CompiledRecursion<T> ToRecursion<T>(this DigitalFilter filter, NumericCompileOptions? options = null)
        where T : INumber<T>
    {
        ArgumentNullException.ThrowIfNull(filter);
        Expression x = Expression.Variable("x");
        var states = new List<(Expression State, Expression Next)>();
        var y = Section(x, Values(filter.Numerator), Values(filter.Denominator), states);
        return CompiledRecursion.Create<T>([x], states, [y], options: options);

        Expression[] Values(Core.Algebra.Polynomial<Rational> p) => [.. Enumerable.Range(0, filter.Order + 1).Select(i => (Expression)p[i])];
    }

    /// <summary>
    /// The sections as a compiled cascade, each in transposed direct form II, zero initial state; the gain goes into the
    /// first section. Each exact coefficient $b_i/a_0$, $a_i/a_0$ (radicals included) is rounded once to <typeparamref name="T"/>.
    /// </summary>
    public static CompiledRecursion<T> ToRecursion<T>(this FilterSections sections, NumericCompileOptions? options = null)
        where T : INumber<T>
    {
        ArgumentNullException.ThrowIfNull(sections);
        Expression x = Expression.Variable("x");
        var states = new List<(Expression State, Expression Next)>();
        var y = x;
        var gain = sections.Gain;
        foreach (var section in sections.Sections)
        {
            int length = Math.Max(section.Numerator.Count, section.Denominator.Count);
            var a0 = section.Denominator[0];
            y = Section(y,
                [.. Enumerable.Range(0, length).Select(i => i < section.Numerator.Count ? gain * section.Numerator[i] / a0 : 0)],
                [.. Enumerable.Range(0, length).Select(i => i < section.Denominator.Count ? section.Denominator[i] / a0 : 0)],
                states);
            gain = 1;
        }

        return CompiledRecursion.Create<T>([x], states, [sections.Sections.Count == 0 ? gain * x : y], options: options);
    }

    // one section with a0 = 1: appends its states and returns its output
    private static Expression Section(Expression x, Expression[] b, Expression[] a, List<(Expression State, Expression Next)> states)
    {
        int order = b.Length - 1;
        int first = states.Count;
        var s = new Expression[order];
        for (int i = 0; i < order; i++)
        {
            s[i] = Expression.Variable($"s{first + i + 1}");
        }

        var y = order > 0 ? b[0] * x + s[0] : b[0] * x;
        for (int i = 0; i < order; i++)
        {
            var next = b[i + 1] * x - a[i + 1] * y;
            states.Add((s[i], i + 1 < order ? s[i + 1] + next : next));
        }

        return y;
    }
}
