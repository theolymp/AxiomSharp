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
    /// Computes the square root of a rational number
    /// </summary>
    public static Rational Sqrt(this Rational value)
    {
        if (value < Rational.Zero)
        {
            throw new ArgumentException("Cannot take square root of negative number");
        }

        if (value == Rational.Zero)
        {
            return Rational.Zero;
        }

        if (value == Rational.One)
        {
            return Rational.One;
        }

        // Use double approximation and convert back to rational
        var sqrt = Math.Sqrt(value.ToDouble());
        return (Rational)sqrt;
    }
}
