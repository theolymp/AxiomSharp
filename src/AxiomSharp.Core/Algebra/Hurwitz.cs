using System.Numerics;

namespace AxiomSharp.Core.Algebra;

// The Hurwitz matrix of a_0 s^n + a_1 s^(n-1) + ... + a_n has the entries a_{2j - i + 1} (0 outside 0..n).
internal static class Hurwitz
{
    /// <summary>
    /// The leading principal minors of orders 1 to n of the Hurwitz matrix; <paramref name="a"/> lists the coefficients from the
    /// leading one down.
    /// </summary>
    // Laplace expansion along the last row over all column subsets: division-free, and every leading minor appears on the way
    // the arithmetic comes as functions: not every ring of the library implements the operator interfaces
    public static T[] LeadingMinors<T>(IReadOnlyList<T> a, T zero, T one, Func<T, bool> isZero,
        Func<T, T, T> add, Func<T, T, T> subtract, Func<T, T, T> multiply)
    {
        int n = a.Count - 1;
        var det = new T[1 << n];
        det[0] = one;
        for (int mask = 1; mask < 1 << n; mask++)
        {
            int row = BitOperations.PopCount((uint)mask) - 1;
            var sum = zero;
            for (int j = 0; j < n; j++)
            {
                int k = 2 * j - row + 1;
                if ((mask & (1 << j)) == 0 || k < 0 || k > n || isZero(a[k]))
                {
                    continue;
                }

                var rest = det[mask & ~(1 << j)];
                if (isZero(rest))
                {
                    continue;
                }

                var term = multiply(a[k], rest);
                sum = BitOperations.PopCount((uint)(mask >> (j + 1))) % 2 == 0 ? add(sum, term) : subtract(sum, term);
            }

            det[mask] = sum;
        }

        return [.. Enumerable.Range(1, n).Select(k => det[(1 << k) - 1])];
    }
}
