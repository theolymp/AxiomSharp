using System;
using System.Collections.Generic;
using System.Linq;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Core.Extensions;

/// <summary>
/// Extension methods for Rational numbers
/// </summary>
public static class RationalExtensions
{
    /// <summary>
    /// Returns the minimum of two rational numbers
    /// </summary>
    public static Rational Min(Rational a, Rational b)
        => a <= b ? a : b;

    /// <summary>
    /// Returns the maximum of two rational numbers
    /// </summary>
    public static Rational Max(Rational a, Rational b)
        => a >= b ? a : b;

    /// <summary>
    /// Computes the sum of a sequence of rational numbers
    /// </summary>
    public static Rational Sum(this IEnumerable<Rational> source)
    {
        var sum = Rational.Zero;
        foreach (var item in source)
        {
            sum += item;
        }
        return sum;
    }

    /// <summary>
    /// Computes the average of a sequence of rational numbers
    /// </summary>
    public static Rational Average(this IEnumerable<Rational> source)
    {
        var list = source.ToList();
        if (list.Count == 0)
        {
            throw new InvalidOperationException("Sequence contains no elements");
        }

        return list.Sum() / new Rational(list.Count);
    }

    /// <summary>
    /// Returns the minimum value in a sequence of rational numbers
    /// </summary>
    public static Rational Min(this IEnumerable<Rational> source)
    {
        using var enumerator = source.GetEnumerator();
        if (!enumerator.MoveNext())
        {
            throw new InvalidOperationException("Sequence contains no elements");
        }

        var min = enumerator.Current;
        while (enumerator.MoveNext())
        {
            if (enumerator.Current < min)
            {
                min = enumerator.Current;
            }
        }
        return min;
    }

    /// <summary>
    /// Returns the maximum value in a sequence of rational numbers
    /// </summary>
    public static Rational Max(this IEnumerable<Rational> source)
    {
        using var enumerator = source.GetEnumerator();
        if (!enumerator.MoveNext())
        {
            throw new InvalidOperationException("Sequence contains no elements");
        }

        var max = enumerator.Current;
        while (enumerator.MoveNext())
        {
            if (enumerator.Current > max)
            {
                max = enumerator.Current;
            }
        }
        return max;
    }

    /// <summary>
    /// Square root $\sqrt{x}$ for $x \ge 0$: exact if $x$ is the square of a rational, otherwise with absolute error
    /// $\lt 10^{-30}$ (<see cref="RationalMath.DefaultDigits"/>). <see cref="RationalMath.Sqrt"/> takes the accuracy
    /// as an argument.
    /// </summary>
    /// <exception cref="ArgumentException">The argument is negative.</exception>
    public static Rational Sqrt(this Rational value)
    {
        if (value < Rational.Zero)
        {
            throw new ArgumentException("Cannot take square root of negative number");
        }

        return RationalMath.Sqrt(value);
    }
}
