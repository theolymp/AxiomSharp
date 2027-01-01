using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Control;

/// <summary>The result of a balanced truncation.</summary>
/// <typeparam name="TSystem">The type of the model.</typeparam>
/// <param name="Model">The reduced model in (approximately) balanced coordinates.</param>
/// <param name="HankelSingularValues">All Hankel singular values of the full model, largest first; a value 0 is a state that a minimal realization does not have.</param>
/// <param name="ErrorBound">
/// $2\sum\sigma_i$ over the distinct discarded singular values, rounded up: no frequency has $\sigma_{\max}(G(j\omega) - G_r(j\omega))$ above it
/// (discrete time: on the unit circle), up to the rounding of the entries of <paramref name="Model"/>. It is 0 if only unreachable or unobservable states are left out.
/// </param>
public sealed partial record BalancedTruncationResult<TSystem>(TSystem Model, ImmutableArray<Rational> HankelSingularValues, Rational ErrorBound);

public sealed partial class StateSpace
{
    /// <summary>
    /// The balanced realization: state coordinates in which both Gramians are the same diagonal matrix $\operatorname{diag}(\sigma_1,\dots,\sigma_r)$ of the
    /// Hankel singular values, largest first. States that cannot be reached or observed are removed first, so the result can have fewer states.
    /// </summary>
    /// <remarks>
    /// The Gramians are exact. The square roots and eigenvectors are computed with rational arithmetic well beyond <paramref name="digits"/> decimal places,
    /// and the entries of the matrices are then rounded to <c>digits + 10</c> places. $D$ is unchanged.
    /// </remarks>
    /// <param name="digits">The accuracy in decimal places, at least 1.</param>
    /// <exception cref="InvalidOperationException">The model is not stable.</exception>
    /// <exception cref="ArgumentException">The minimal realization has more than 16 states.</exception>
    /// <exception cref="NotSupportedException">The transfer matrix is constant.</exception>
    public StateSpace Balance(int digits = 30) => Balancing.Reduce(this, int.MaxValue, digits, discrete: false).Model;

    /// <summary>
    /// Balanced truncation: the <paramref name="order"/> states of the <see cref="Balance"/>d model with the largest Hankel singular values. The result is stable and
    /// its $H_\infty$ distance from this model is at most <see cref="BalancedTruncationResult{TSystem}.ErrorBound"/>. It does not keep the DC gain.
    /// </summary>
    /// <param name="order">The number of states $r \ge 1$; from the order of a minimal realization on, the whole balanced model is returned.</param>
    /// <param name="digits">The accuracy in decimal places, at least 1; see <see cref="Balance"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="order"/> or <paramref name="digits"/> is less than 1.</exception>
    /// <exception cref="ArgumentException">$\sigma_r = \sigma_{r+1}$, so the states to keep are not determined, or the minimal realization has more than 16 states.</exception>
    /// <exception cref="InvalidOperationException">The model is not stable.</exception>
    /// <exception cref="NotSupportedException">The transfer matrix is constant.</exception>
    public BalancedTruncationResult<StateSpace> BalancedTruncation(int order, int digits = 30) => Balancing.Reduce(this, order, digits, discrete: false);

    internal BalancedTruncationResult<StateSpace> Balanced(int order, int digits) => Balancing.Reduce(this, order, digits, discrete: true);

    private static class Balancing
    {
        private const int MaxBits = 1 << 15;

        private static bool IsStable(StateSpace g, bool discrete) =>
            discrete ? new DiscreteStateSpace(g.A, g.B, g.C, g.D, Rational.One).IsStable : g.IsStable;

        // truncate the stable part and keep the rest exactly; a hidden mode that is not stable is rejected, not dropped
        private static BalancedTruncationResult<StateSpace> Split(StateSpace full, int order, int digits, bool discrete)
        {
            var (stable, rest) = full.Decompose(discrete);
            if (stable is null || rest!.KalmanDecomposition().ControllableObservable != rest.States)
            {
                throw new InvalidOperationException("Balancing needs a stable model, or a stable part beside a minimal part that is kept.");
            }

            if (order <= rest.States)
            {
                throw new InvalidOperationException(
                    $"The part that is not stable has {rest.States} states and is kept, so the order must be larger.");
            }

            var result = Reduce(stable, order - rest.States, digits, discrete);
            return new BalancedTruncationResult<StateSpace>(result.Model + rest, result.HankelSingularValues, result.ErrorBound);
        }

        public static BalancedTruncationResult<StateSpace> Reduce(StateSpace full, int order, int digits, bool discrete)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(order, 1);
            ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
            if (!IsStable(full, discrete))
            {
                return order == int.MaxValue ? throw new InvalidOperationException("Balancing needs a stable model.") : Split(full, order, digits, discrete);
            }

            // without uncontrollable and unobservable states both Gramians are positive definite
            var model = full.MinimalRealization();
            var wc = model.Gramian(ofOutput: false, discrete);
            var wo = model.Gramian(ofOutput: true, discrete);
            int n = model.States;
            int r = Math.Min(order, n);

            // Wc = L diag(d) L^T exactly; the squared singular values are the eigenvalues of H = S L^T Wo L S with S = diag(sqrt d)
            var (l, d) = Factor(wc);
            var m = RMat.Mul(RMat.Mul(RMat.Transpose(l), wo), l);
            var trace = Rational.Zero;
            for (int i = 0; i < n; i++)
            {
                trace += d[i] * m[i, i];
            }

            int exponent = (int)(trace.Numerator.GetBitLength() - trace.Denominator.GetBitLength()) + 1;
            exponent += exponent & 1;
            var scale = Power(exponent);
            // only needed when two values agree to the working precision; the characteristic polynomial is expensive for large models
            var distinct = new Lazy<int>(() => RMat.CharPoly(RMat.Mul(wc, wo)).SquarefreePart().Degree);

            for (int bits = (7 * digits) + Math.Max(exponent, 0) + 64; bits <= MaxBits; bits *= 2)
            {
                if (Decompose(m, d, scale, bits) is not var (values, vectors) || Cluster(values, distinct, bits) is not { } cluster)
                {
                    continue;
                }

                if (r < n && cluster[r - 1] == cluster[r])
                {
                    throw new ArgumentException($"The singular values number {r} and {r + 1} are equal, so a model of order {r} is not determined.", nameof(order));
                }

                var lambda = values.Select(v => new Rational(v, BigInteger.One << bits) * scale).ToArray();
                var reduced = Project(model, l, d, lambda, vectors, r, bits, digits, discrete);
                if (reduced is null)
                {
                    continue;
                }

                var sigma = lambda.Select(x => Root(x, digits)).Concat(Enumerable.Repeat(Rational.Zero, full.States - n)).ToImmutableArray();
                var tail = Rational.Zero;
                for (int i = r; i < n; i++)
                {
                    if (cluster[i] != cluster[i - 1])
                    {
                        tail += Root(lambda[i], digits + 3);
                    }
                }

                // one unit in the last place covers the errors of the roots
                var unit = new Rational(BigInteger.Pow(10, digits));
                var bound = tail.IsZero ? Rational.Zero : (Rational.Ceiling(2 * tail * unit) + 1) / unit;
                Steps.Add($"balanced truncation to order {r}: error bound {bound}");
                return new BalancedTruncationResult<StateSpace>(reduced, sigma, bound);
            }

            throw new InvalidOperationException("The singular values are too close or too small to be separated; try fewer digits or another model.");
        }

        private static Rational Power(int exponent) => exponent >= 0 ? new Rational(BigInteger.One << exponent) : new Rational(1, BigInteger.One << -exponent);

        private static (Rational[,] L, Rational[] D) Factor(Rational[,] w)
        {
            int n = w.GetLength(0);
            var l = RMat.Identity(n);
            var d = new Rational[n];
            for (int j = 0; j < n; j++)
            {
                d[j] = w[j, j];
                for (int k = 0; k < j; k++)
                {
                    d[j] -= l[j, k] * l[j, k] * d[k];
                }

                for (int i = j + 1; i < n; i++)
                {
                    var sum = w[i, j];
                    for (int k = 0; k < j; k++)
                    {
                        sum -= l[i, k] * l[j, k] * d[k];
                    }

                    l[i, j] = sum / d[j];
                }
            }

            return (l, d);
        }

        /// <summary>
        /// Cyclic Jacobi rotations of $H/\text{scale}$ in fixed point with <paramref name="bits"/> binary places: eigenvalues largest first and the
        /// eigenvectors as columns, or <c>null</c> when an eigenvalue is too small for this precision.
        /// </summary>
        private static (BigInteger[] Values, BigInteger[,] Vectors)? Decompose(Rational[,] m, Rational[] d, Rational scale, int bits)
        {
            int n = d.Length;
            var one = BigInteger.One << bits;
            int places = (bits * 30103 / 100000) + 2;
            var a = new BigInteger[n, n];
            var v = new BigInteger[n, n];
            for (int i = 0; i < n; i++)
            {
                v[i, i] = one;
                for (int j = 0; j <= i; j++)
                {
                    var square = d[i] * d[j] * m[i, j] * m[i, j] / (scale * scale);
                    var root = square.IsZero ? BigInteger.Zero : ((RationalMath.Sqrt(square, places).Numerator << bits) / RationalMath.Sqrt(square, places).Denominator);
                    a[i, j] = a[j, i] = m[i, j].IsNegative ? -root : root;
                }
            }

            var tolerance = new BigInteger(64);
            bool rotated = true;
            for (int sweep = 0; rotated && sweep < 100; sweep++)
            {
                rotated = false;
                for (int p = 0; p < n - 1; p++)
                {
                    for (int q = p + 1; q < n; q++)
                    {
                        if (BigInteger.Abs(a[p, q]) <= tolerance)
                        {
                            continue;
                        }

                        rotated = true;

                        // the smaller root of t^2 + 2 theta t - 1 = 0 with theta = (a_qq - a_pp) / (2 a_pq)
                        var difference = a[q, q] - a[p, p];
                        var twice = 2 * a[p, q];
                        var hypotenuse = SquareRoot((difference * difference) + (twice * twice));
                        var t = (twice << bits) / (difference.Sign < 0 ? difference - hypotenuse : difference + hypotenuse);
                        var c = SquareRoot((BigInteger.One << (4 * bits)) / ((one * one) + (t * t)));
                        var s = (t * c) >> bits;
                        Rotate(a, p, q, c, s, bits, columns: true);
                        Rotate(a, p, q, c, s, bits, columns: false);
                        Rotate(v, p, q, c, s, bits, columns: true);
                        a[p, q] = a[q, p] = BigInteger.Zero;
                    }
                }
            }

            var index = Enumerable.Range(0, n).OrderByDescending(i => a[i, i]).ToArray();
            if (rotated || a[index[^1], index[^1]] <= BigInteger.One << (bits / 2))
            {
                return null;
            }

            var vectors = new BigInteger[n, n];
            for (int j = 0; j < n; j++)
            {
                for (int i = 0; i < n; i++)
                {
                    vectors[i, j] = v[i, index[j]];
                }
            }

            return (index.Select(i => a[i, i]).ToArray(), vectors);
        }

        private static void Rotate(BigInteger[,] a, int p, int q, BigInteger c, BigInteger s, int bits, bool columns)
        {
            for (int k = 0; k < a.GetLength(0); k++)
            {
                var (x, y) = columns ? (a[k, p], a[k, q]) : (a[p, k], a[q, k]);
                var (u, w) = (((c * x) - (s * y)) >> bits, ((s * x) + (c * y)) >> bits);
                if (columns)
                {
                    (a[k, p], a[k, q]) = (u, w);
                }
                else
                {
                    (a[p, k], a[q, k]) = (u, w);
                }
            }
        }

        private static BigInteger SquareRoot(BigInteger n)
        {
            if (n.IsZero)
            {
                return n;
            }

            var x = BigInteger.One << (int)((n.GetBitLength() + 1) / 2);
            while (true)
            {
                var y = (x + (n / x)) >> 1;
                if (y >= x)
                {
                    return x;
                }

                x = y;
            }
        }

        /// <summary>
        /// The group of each eigenvalue. If not all gaps are clear, the exact number of different ones (from the characteristic polynomial) says how many of the
        /// largest gaps separate the groups. <c>null</c> when the precision does not tell them apart clearly.
        /// </summary>
        private static int[]? Cluster(BigInteger[] values, Lazy<int> distinct, int bits)
        {
            var gaps = Enumerable.Range(0, values.Length - 1).Select(i => ((values[i] - values[i + 1]) << bits) / values[i]).ToArray();
            var clear = BigInteger.One << (2 * bits / 3);
            int groups = gaps.All(g => g > clear) ? values.Length : distinct.Value;
            var separators = Enumerable.Range(0, gaps.Length).OrderByDescending(i => gaps[i]).Take(groups - 1).ToHashSet();
            var result = new int[values.Length];
            for (int i = 0; i < gaps.Length; i++)
            {
                bool separate = separators.Contains(i);
                if (separate ? gaps[i] <= clear : gaps[i] >= BigInteger.One << ((bits / 2) + 16))
                {
                    return null;
                }

                result[i + 1] = result[i] + (separate ? 1 : 0);
            }

            return result;
        }

        private static StateSpace? Project(StateSpace model, Rational[,] l, Rational[] d, Rational[] lambda, BigInteger[,] vectors, int r, int bits, int digits, bool discrete)
        {
            int n = d.Length;
            int places = (bits * 30103 / 100000) + 2;
            var inverse = RMat.Inverse(l)!;
            var root = d.Select(x => RationalMath.Sqrt(x, places)).ToArray();

            // x = T z with T = L S U Sigma^(-1/2); the first r rows of the inverse are Sigma^(1/2) U^T S^(-1) L^(-1)
            var right = new Rational[n, r];
            var left = new Rational[r, n];
            for (int j = 0; j < r; j++)
            {
                var half = RationalMath.Root(lambda[j], 4, places);
                for (int i = 0; i < n; i++)
                {
                    var u = new Rational(vectors[i, j], BigInteger.One << bits);
                    right[i, j] = RationalMath.Round(root[i] * u / half, places);
                    left[j, i] = RationalMath.Round(u * half / root[i], places);
                }
            }

            var t = RMat.Mul(l, right);
            var back = RMat.Mul(left, inverse);
            var a = Round(RMat.Mul(RMat.Mul(back, ToRational(model.A)), t), digits + 10);
            var b = Round(RMat.Mul(back, ToRational(model.B)), digits + 10);
            var c = Round(RMat.Mul(ToRational(model.C), t), digits + 10);
            var result = new StateSpace(RMat.ToMatrix(a), RMat.ToMatrix(b), RMat.ToMatrix(c), model.D);

            // the exact truncation is stable; rounding must not have changed that
            bool stable = discrete ? new DiscreteStateSpace(result.A, result.B, result.C, result.D, Rational.One).IsStable : result.IsStable;
            return stable ? result : null;
        }

        private static Rational[,] Round(Rational[,] x, int places)
        {
            for (int i = 0; i < x.GetLength(0); i++)
            {
                for (int j = 0; j < x.GetLength(1); j++)
                {
                    x[i, j] = RationalMath.Round(x[i, j], places);
                }
            }

            return x;
        }
    }
}

public sealed partial class DiscreteStateSpace
{
    /// <summary>The balanced realization with the same sample time, see <see cref="StateSpace.Balance"/>. The Gramians are those of discrete time.</summary>
    /// <param name="digits">The accuracy in decimal places, at least 1.</param>
    /// <exception cref="InvalidOperationException">The model is not stable.</exception>
    /// <exception cref="ArgumentException">The minimal realization has more than 16 states.</exception>
    /// <exception cref="NotSupportedException">The transfer matrix is constant.</exception>
    public DiscreteStateSpace Balance(int digits = 30) => Wrap(_model.Balanced(int.MaxValue, digits).Model, exact: false);

    /// <summary>
    /// Balanced truncation in discrete time with the same sample time, see <see cref="StateSpace.BalancedTruncation"/>. The result is stable and the error bound holds on
    /// the unit circle; unlike in continuous time the reduced model is not exactly balanced.
    /// </summary>
    /// <param name="order">The number of states $r \ge 1$.</param>
    /// <param name="digits">The accuracy in decimal places, at least 1.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="order"/> or <paramref name="digits"/> is less than 1.</exception>
    /// <exception cref="ArgumentException">$\sigma_r = \sigma_{r+1}$, or the minimal realization has more than 16 states.</exception>
    /// <exception cref="InvalidOperationException">The model is not stable.</exception>
    /// <exception cref="NotSupportedException">The transfer matrix is constant.</exception>
    public BalancedTruncationResult<DiscreteStateSpace> BalancedTruncation(int order, int digits = 30)
    {
        var result = _model.Balanced(order, digits);
        return new BalancedTruncationResult<DiscreteStateSpace>(Wrap(result.Model, exact: false), result.HankelSingularValues, result.ErrorBound);
    }
}
