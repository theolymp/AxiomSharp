using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Chemistry;

/// <summary>
/// The eigenvalues of the symmetric Hückel matrix as roots of its characteristic polynomial. All of them are real: the
/// factorisation over the rationals gives the multiplicities and the exact roots of the factors of degree one and two,
/// Newton's method started at floating-point eigenvalues the roots of the other factors, and a change of sign in disjoint
/// intervals, as many as the degree, certifies them.
/// </summary>
internal static class HuckelRoots
{
    private static readonly BigInteger Scale = BigInteger.Pow(10, 80);
    private static readonly BigInteger Radius = BigInteger.Pow(10, 16);   // 10^-64

    internal static List<PolynomialRoot> Solve(Rational[,] h, Rational[] characteristic)
    {
        var starts = Eigenvalues(h);
        var radius = new Rational(Radius, Scale);
        var result = new List<PolynomialRoot>();
        foreach (var (factor, multiplicity, _) in PolynomialRoots.Factor(characteristic).Factors)
        {
            var part = factor.MakeMonic();
            if (part.Degree <= 2)
            {
                var exact = part.Degree == 1 ? [AlgebraicNumber.Of(-part[0])] : PolynomialRoots.QuadraticRoots(part[1], part[0]);
                foreach (var z in exact)
                {
                    result.Add(new(z.IsRational ? z.A : z.Approximate(64).Re, Rational.Zero, Rational.Zero, multiplicity, z));
                }

                continue;
            }

            var roots = Isolate(part, starts);
            if (roots is null)
            {
                // eigenvalues too close for floating point starts: the general (slower) solver
                return [.. PolynomialRoots.Roots(characteristic, EvaluationContext.Empty.WithDigits(60))];
            }

            result.AddRange(roots.Select(x => new PolynomialRoot(new Rational(x, Scale), Rational.Zero, radius, multiplicity, null)));
        }

        return result;
    }

    // certified approximations X / Scale of all roots of a square-free polynomial with real roots only
    private static List<BigInteger>? Isolate(Polynomial<Rational> part, double[] starts)
    {
        var lcm = BigInteger.One;
        foreach (var c in part.Coefficients)
        {
            lcm = lcm * c.Denominator / BigInteger.GreatestCommonDivisor(lcm, c.Denominator);
        }

        var a = part.Coefficients.Select(c => c.Numerator * (lcm / c.Denominator)).ToArray();
        var found = new List<BigInteger>();
        var last = double.NaN;
        foreach (var start in starts)
        {
            if (found.Count == a.Length - 1 || Math.Abs(start - last) < 1e-9)
            {
                continue;
            }

            last = start;
            var x = new BigInteger(start * 1e15) * (Scale / 1_000_000_000_000_000);
            var converged = false;
            for (var step = 0; step < 12 && !converged; step++)
            {
                BigInteger value = BigInteger.Zero, slope = BigInteger.Zero;
                for (var i = a.Length - 1; i >= 0; i--)
                {
                    slope = slope * x / Scale + value;
                    value = value * x / Scale + a[i] * Scale;
                }

                if (slope.IsZero)
                {
                    break;
                }

                var delta = value * Scale / slope;
                x -= delta;
                converged = BigInteger.Abs(delta) < Radius / 1000;
            }

            if (converged && Math.Abs((double)x / (double)Scale - start) < 1e-6 && found.All(f => BigInteger.Abs(f - x) > 2 * Radius)
                && Sign(a, x - Radius) * Sign(a, x + Radius) <= 0)
            {
                found.Add(x);
            }
        }

        return found.Count == a.Length - 1 ? found : null;
    }

    private static int Sign(BigInteger[] a, BigInteger x)
    {
        BigInteger value = BigInteger.Zero, power = BigInteger.One;
        for (var i = a.Length - 1; i >= 0; i--)
        {
            value = value * x + a[i] * power;
            power *= Scale;
        }

        return value.Sign;
    }

    // the matrix r(H) for the polynomial r that is weights[k] at roots[k], in 80-digit arithmetic, rounded to 30 digits
    internal static Rational[,] Interpolated(Rational[,] h, IReadOnlyList<PolynomialRoot> roots, IReadOnlyList<Rational> weights)
    {
        var x = roots.Select(r => r.Real.Numerator * Scale / r.Real.Denominator).ToArray();
        var count = x.Length;
        var m = new BigInteger[count + 1];
        m[0] = Scale;
        for (var k = 0; k < count; k++)
        {
            for (var j = k + 1; j > 0; j--)
            {
                m[j] = m[j - 1] - x[k] * m[j] / Scale;
            }

            m[0] = -x[k] * m[0] / Scale;
        }

        var r = new BigInteger[count];
        var q = new BigInteger[count];
        for (var k = 0; k < count; k++)
        {
            if (weights[k].IsZero)
            {
                continue;
            }

            q[count - 1] = m[count];
            for (var j = count - 1; j > 0; j--)
            {
                q[j - 1] = m[j] + x[k] * q[j] / Scale;
            }

            var value = BigInteger.Zero;
            for (var j = count - 1; j >= 0; j--)
            {
                value = value * x[k] / Scale + q[j];
            }

            for (var j = 0; j < count; j++)
            {
                r[j] += weights[k].Numerator * q[j] * Scale / (weights[k].Denominator * value);
            }
        }

        var n = h.GetLength(0);
        var total = new BigInteger[n, n];
        for (var d = count - 1; d >= 0; d--)
        {
            var next = new BigInteger[n, n];
            for (var i = 0; i < n; i++)
            {
                for (var l = 0; l < n; l++)
                {
                    if (h[i, l].IsZero)
                    {
                        continue;
                    }

                    for (var j = 0; j < n; j++)
                    {
                        next[i, j] += h[i, l].Numerator * total[l, j] / h[i, l].Denominator;
                    }
                }

                next[i, i] += r[d];
            }

            total = next;
        }

        var shown = BigInteger.Pow(10, 30);
        var unit = Scale / shown;
        var result = new Rational[n, n];
        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < n; j++)
            {
                var v = total[i, j] + unit / 2;
                var floor = BigInteger.Divide(v, unit) - (v.Sign < 0 && !(v % unit).IsZero ? 1 : 0);
                result[i, j] = new Rational(floor, shown);
            }
        }

        return result;
    }

    // cyclic Jacobi rotations: starting values only
    private static double[] Eigenvalues(Rational[,] h)
    {
        var n = h.GetLength(0);
        var a = new double[n, n];
        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < n; j++)
            {
                a[i, j] = h[i, j].ToDouble();
            }
        }

        for (var sweep = 0; sweep < 30; sweep++)
        {
            for (var p = 0; p < n; p++)
            {
                for (var q = p + 1; q < n; q++)
                {
                    if (Math.Abs(a[p, q]) < 1e-15)
                    {
                        continue;
                    }

                    var theta = (a[q, q] - a[p, p]) / (2 * a[p, q]);
                    var t = (theta >= 0 ? 1 : -1) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1));
                    var c = 1 / Math.Sqrt(t * t + 1);
                    var s = t * c;
                    for (var k = 0; k < n; k++)
                    {
                        var (u, v) = (a[k, p], a[k, q]);
                        (a[k, p], a[k, q]) = (c * u - s * v, s * u + c * v);
                    }

                    for (var k = 0; k < n; k++)
                    {
                        var (u, v) = (a[p, k], a[q, k]);
                        (a[p, k], a[q, k]) = (c * u - s * v, s * u + c * v);
                    }
                }
            }
        }

        return [.. Enumerable.Range(0, n).Select(i => a[i, i]).Order()];
    }
}
