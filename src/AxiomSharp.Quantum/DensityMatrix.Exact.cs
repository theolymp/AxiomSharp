using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Quantum;

public sealed partial class DensityMatrix
{
    /// <summary>The eigenvalues in ascending order, to about <paramref name="digits"/> decimal places (Jacobi rotations in rational arithmetic).</summary>
    public ImmutableArray<Rational> ApproximateEigenvalues(int digits)
    {
        var (values, _) = ExactHermitianEigen(_r, digits);

        // every eigenvalue occurs twice in the real embedding
        var sorted = values.OrderBy(v => v).ToArray();
        return [.. Enumerable.Range(0, Dimension).Select(i => RationalMath.Round(sorted[2 * i], digits))];
    }

    /// <summary>$S(\rho) = -\operatorname{tr}(\rho\log_2\rho)$ to about <paramref name="digits"/> decimal places.</summary>
    public Rational VonNeumannEntropy(int digits)
    {
        var tiny = Rational.Pow(new Rational(1, 10), digits + 3);
        var ln2 = RationalMath.Ln(2, digits + 10);
        var sum = Rational.Zero;
        foreach (var l in ApproximateEigenvalues(digits + 8))
        {
            if (l > tiny)
            {
                sum -= l * RationalMath.Ln(l, digits + 8) / ln2;
            }
        }

        return RationalMath.Round(sum, digits);
    }

    /// <summary>$\tfrac12\operatorname{tr}|\rho - \sigma|$ to about <paramref name="digits"/> decimal places.</summary>
    public Rational TraceDistance(DensityMatrix other, int digits)
    {
        CheckSameSize(other);
        var diff = new CyclotomicNumber[Dimension, Dimension];
        for (var i = 0; i < Dimension; i++)
        {
            for (var j = 0; j < Dimension; j++)
            {
                diff[i, j] = _r[i, j] - other._r[i, j];
            }
        }

        var (values, _) = ExactHermitianEigen(diff, digits + 6);
        var sum = values.Aggregate(Rational.Zero, (s, v) => s + Rational.Abs(v));
        return RationalMath.Round(sum / 4, digits);
    }

    /// <summary>
    /// $S(\rho\|\sigma) = \operatorname{tr}\rho(\log_2\rho - \log_2\sigma)$ to about <paramref name="digits"/> decimal places;
    /// <c>null</c> when it is infinite (the support of $\rho$ is not contained in that of $\sigma$).
    /// </summary>
    public Rational? RelativeEntropy(DensityMatrix other, int digits)
    {
        CheckSameSize(other);
        var d = Dimension;
        var work = digits + 10;
        var tiny = Rational.Pow(new Rational(1, 10), digits + 4);
        var ln2 = RationalMath.Ln(2, work);
        var (mu, v) = ExactHermitianEigen(other._r, work);
        var rho = Embed(_r, work);
        var sum = -VonNeumannEntropy(work);
        for (var k = 0; k < 2 * d; k++)
        {
            // v^T R v for the real embedding R of rho equals <x + iy| rho |x + iy>; each eigenvalue counts twice
            var weight = Rational.Zero;
            for (var i = 0; i < 2 * d; i++)
            {
                for (var j = 0; j < 2 * d; j++)
                {
                    weight += v[i, k] * rho[i, j] * v[j, k];
                }
            }

            weight /= 2;
            if (weight <= tiny)
            {
                continue;
            }

            if (mu[k] <= tiny)
            {
                return null;
            }

            sum -= RationalMath.Round(weight, work) * RationalMath.Ln(mu[k], work) / ln2;
        }

        return RationalMath.Round(sum, digits);
    }

    // [[Re, -Im], [Im, Re]], exactly symmetric because only the upper triangle of the Hermitian matrix is read
    private static Rational[,] Embed(CyclotomicNumber[,] m, int digits)
    {
        int d = m.GetLength(0);
        var a = new Rational[2 * d, 2 * d];
        for (var i = 0; i < d; i++)
        {
            for (var j = i; j < d; j++)
            {
                var z = m[i, j].Approximate(digits);
                var im = i == j ? Rational.Zero : z.Im;
                a[i, j] = a[j, i] = a[d + i, d + j] = a[d + j, d + i] = z.Re;
                a[d + i, j] = a[j, d + i] = -im;
                a[d + j, i] = a[i, d + j] = im;
            }
        }

        return a;
    }

    private static (Rational[] Values, Rational[,] Vectors) ExactHermitianEigen(CyclotomicNumber[,] m, int digits)
    {
        int work = digits + 8;
        var a = Embed(m, work);
        int n = a.GetLength(0);
        var v = new Rational[n, n];
        for (var i = 0; i < n; i++)
        {
            v[i, i] = Rational.One;
        }

        Rational R(Rational x) => RationalMath.Round(x, work);
        var tolerance = Rational.Pow(new Rational(1, 10), digits + 3);
        for (var sweep = 0; sweep < 60; sweep++)
        {
            var rotated = false;
            for (var p = 0; p < n - 1; p++)
            {
                for (var q = p + 1; q < n; q++)
                {
                    if (Rational.Abs(a[p, q]) <= tolerance)
                    {
                        continue;
                    }

                    rotated = true;
                    var theta = (a[q, q] - a[p, p]) / (2 * a[p, q]);
                    var t = 1 / (Rational.Abs(theta) + RationalMath.Sqrt(theta * theta + 1, work));
                    t = R(theta < Rational.Zero ? -t : t);
                    var c = R(1 / RationalMath.Sqrt(t * t + 1, work));
                    var s = R(t * c);
                    for (var k = 0; k < n; k++)
                    {
                        (a[k, p], a[k, q]) = (R(c * a[k, p] - s * a[k, q]), R(s * a[k, p] + c * a[k, q]));
                        (v[k, p], v[k, q]) = (R(c * v[k, p] - s * v[k, q]), R(s * v[k, p] + c * v[k, q]));
                    }

                    for (var k = 0; k < n; k++)
                    {
                        (a[p, k], a[q, k]) = (R(c * a[p, k] - s * a[q, k]), R(s * a[p, k] + c * a[q, k]));
                    }
                }
            }

            if (!rotated)
            {
                break;
            }
        }

        return ([.. Enumerable.Range(0, n).Select(i => a[i, i])], v);
    }
}
