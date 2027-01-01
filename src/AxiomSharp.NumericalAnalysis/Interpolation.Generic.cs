using System.Runtime.InteropServices;
using System.Collections.Immutable;
using System.Numerics;

namespace AxiomSharp.NumericalAnalysis;

// Approximate overloads over every number type with roots (double, float, Half, Real). The Rational overloads stay the
// exact default; integer data (no IRootFunctions) binds to them.
public static partial class Interpolation
{
    /// <summary>
    /// The barycentric interpolation polynomial in <typeparamref name="T"/>:
    /// $P(x)=\dfrac{\sum_j \frac{w_j}{x-x_j}y_j}{\sum_j\frac{w_j}{x-x_j}}$ with $w_j=\prod_{k\ne j}(x_j-x_k)^{-1}$.
    /// </summary>
    public sealed partial record BarycentricInterpolant<T>(ImmutableArray<T> Nodes, ImmutableArray<T> Values, ImmutableArray<T> Weights) where T : INumber<T>
    {
        /// <summary>Evaluates in $O(n)$ operations (returns the data value at a node).</summary>
        public T Evaluate(T x)
        {
            T num = T.Zero, den = T.Zero;
            for (int j = 0; j < Nodes.Length; j++)
            {
                var d = x - Nodes[j];
                if (T.IsZero(d))
                {
                    return Values[j];
                }

                var t = Weights[j] / d;
                num += t * Values[j];
                den += t;
            }
            return num / den;
        }
    }

    /// <summary>Barycentric interpolation in <typeparamref name="T"/>: $O(n^2)$ set-up, $O(n)$ evaluation.</summary>
    /// <exception cref="ArgumentException">The arrays differ in length or two nodes coincide.</exception>
    public static BarycentricInterpolant<T> BarycentricInterpolation<T>(T[] xValues, T[] yValues) where T : INumber<T>, IRootFunctions<T>
    {
        CheckNodesOf(xValues, yValues);
        var w = new T[xValues.Length];
        for (int j = 0; j < w.Length; j++)
        {
            var p = T.One;
            for (int k = 0; k < w.Length; k++)
            {
                if (k != j)
                {
                    p *= xValues[j] - xValues[k];
                }
            }

            w[j] = T.One / p;
        }
        return new([.. xValues], [.. yValues], ImmutableCollectionsMarshal.AsImmutableArray(w));
    }

    private static void CheckNodesOf<T>(T[] x, T[] y) where T : INumber<T>
    {
        if (x.Length != y.Length)
        {
            throw new ArgumentException("X and Y arrays must have same length");
        }

        for (int i = 0; i < x.Length; i++)
        {
            for (int j = i + 1; j < x.Length; j++)
            {
                if (x[i] == x[j])
                {
                    throw new ArgumentException("The nodes must be distinct", nameof(x));
                }
            }
        }
    }

    public static partial class CubicSpline
    {
        /// <summary>
        /// A cubic spline in <typeparamref name="T"/>: on $[x_i,x_{i+1}]$ it is $A_i+B_it+C_it^2+D_it^3$ with $t=x-x_i$.
        /// </summary>
        public sealed partial record SplineResult<T>(ImmutableArray<T> Knots, ImmutableArray<T> A, ImmutableArray<T> B, ImmutableArray<T> C, ImmutableArray<T> D) where T : INumber<T>
        {
            /// <summary>The spline at <paramref name="x"/> (outside the knots the end pieces are extended).</summary>
            public T Evaluate(T x)
            {
                int lo = 0, hi = Knots.Length - 2;
                while (lo < hi)
                {
                    int mid = (lo + hi + 1) / 2;
                    if (Knots[mid] <= x)
                    {
                        lo = mid;
                    }
                    else
                    {
                        hi = mid - 1;
                    }
                }
                var t = x - Knots[lo];
                return A[lo] + t * (B[lo] + t * (C[lo] + t * D[lo]));
            }
        }

        /// <summary>
        /// The natural cubic spline ($S''=0$ at both ends) through the points in <typeparamref name="T"/>: the second
        /// derivatives solve the tridiagonal system $h_{i-1}M_{i-1}+2(h_{i-1}+h_i)M_i+h_iM_{i+1}=
        /// 6\left(\frac{y_{i+1}-y_i}{h_i}-\frac{y_i-y_{i-1}}{h_{i-1}}\right)$ (Thomas algorithm).
        /// </summary>
        /// <exception cref="ArgumentException">Fewer than two points, unequal lengths or knots not strictly increasing.</exception>
        public static SplineResult<T> NaturalSpline<T>(T[] xValues, T[] yValues) where T : INumber<T>, IRootFunctions<T>
        {
            int n = xValues.Length - 1;
            if (n < 1 || yValues.Length != xValues.Length)
            {
                throw new ArgumentException("Need at least two points of equal-length arrays");
            }

            var h = new T[n];
            for (int i = 0; i < n; i++)
            {
                h[i] = xValues[i + 1] - xValues[i];
                if (h[i] <= T.Zero)
                {
                    throw new ArgumentException("The knots must be strictly increasing", nameof(xValues));
                }
            }
            T two = T.CreateChecked(2), six = T.CreateChecked(6);
            var m = new T[n + 1];
            if (n > 1)
            {
                // forward elimination on the interior equations i = 1..n-1, then back substitution
                var diag = new T[n];
                var rhs = new T[n];
                for (int i = 1; i < n; i++)
                {
                    diag[i] = two * (h[i - 1] + h[i]);
                    rhs[i] = six * ((yValues[i + 1] - yValues[i]) / h[i] - (yValues[i] - yValues[i - 1]) / h[i - 1]);
                    if (i > 1)
                    {
                        var f = h[i - 1] / diag[i - 1];
                        diag[i] -= f * h[i - 1];
                        rhs[i] -= f * rhs[i - 1];
                    }
                }
                for (int i = n - 1; i >= 1; i--)
                {
                    m[i] = (rhs[i] - (i < n - 1 ? h[i] * m[i + 1] : T.Zero)) / diag[i];
                }
            }
            T[] a = new T[n], b = new T[n], c = new T[n], d = new T[n];
            for (int i = 0; i < n; i++)
            {
                a[i] = yValues[i];
                b[i] = (yValues[i + 1] - yValues[i]) / h[i] - h[i] * (two * m[i] + m[i + 1]) / six;
                c[i] = m[i] / two;
                d[i] = (m[i + 1] - m[i]) / (six * h[i]);
            }
            return new([.. xValues], ImmutableCollectionsMarshal.AsImmutableArray(a), ImmutableCollectionsMarshal.AsImmutableArray(b), ImmutableCollectionsMarshal.AsImmutableArray(c), ImmutableCollectionsMarshal.AsImmutableArray(d));
        }
    }
}
