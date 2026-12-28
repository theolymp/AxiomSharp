using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Quantum;

/// <summary>The verdict of the positive-partial-transpose test.</summary>
public enum PptVerdict
{
    /// <summary>The partial transpose has a negative eigenvalue: the state is entangled (in every dimension).</summary>
    Entangled,

    /// <summary>The partial transpose is positive and the dimensions are $2\times2$ or $2\times3$: the state is separable.</summary>
    Separable,

    /// <summary>The partial transpose is positive in larger dimensions: the test decides nothing.</summary>
    Inconclusive,
}

/// <summary>
/// Exact entanglement tests on density matrices: partial transpose, the Peres–Horodecki criterion and the two-qubit
/// concurrence. Matrices are indexed by $a\cdot d_B+b$.
/// </summary>
public static class Entanglement
{
    private const int DimensionLimit = 16;

    /// <summary>The partial transpose over the second factor, $\rho^{T_B}_{(ab),(a'b')}=\rho_{(ab'),(a'b)}$.</summary>
    public static CyclotomicNumber[,] PartialTranspose(CyclotomicNumber[,] rho, int dimensionA, int dimensionB)
    {
        ArgumentNullException.ThrowIfNull(rho);
        ArgumentOutOfRangeException.ThrowIfLessThan(dimensionA, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(dimensionB, 1);
        var n = dimensionA * dimensionB;
        if (rho.GetLength(0) != n || rho.GetLength(1) != n)
        {
            throw new ArgumentException("The matrix does not have the size dimensionA * dimensionB.", nameof(rho));
        }

        var result = new CyclotomicNumber[n, n];
        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < n; j++)
            {
                result[i, j] = rho[i / dimensionB * dimensionB + j % dimensionB, j / dimensionB * dimensionB + i % dimensionB];
            }
        }

        return result;
    }

    /// <summary>
    /// The Peres–Horodecki test for a state on $\mathbb{C}^{d_A}\otimes\mathbb{C}^{d_B}$, $d_Ad_B\le16$; positivity is decided
    /// from the signs of the characteristic polynomial.
    /// </summary>
    /// <exception cref="ArgumentException"><paramref name="rho"/> is not a density matrix.</exception>
    public static PptVerdict PptTest(CyclotomicNumber[,] rho, int dimensionA, int dimensionB)
    {
        var transposed = PartialTranspose(rho, dimensionA, dimensionB);
        var n = rho.GetLength(0);
        if (n > DimensionLimit)
        {
            throw new NotSupportedException($"The test is computed up to dimension {DimensionLimit}.");
        }

        var trace = CyclotomicNumber.Zero;
        for (var i = 0; i < n; i++)
        {
            trace += rho[i, i];
            for (var j = 0; j < n; j++)
            {
                if (rho[i, j] != rho[j, i].Conjugate())
                {
                    throw new ArgumentException("A density matrix is Hermitian.", nameof(rho));
                }
            }
        }

        if (trace != CyclotomicNumber.One || !IsPositiveSemidefinite(rho))
        {
            throw new ArgumentException("A density matrix is positive with trace 1.", nameof(rho));
        }

        if (!IsPositiveSemidefinite(transposed))
        {
            return PptVerdict.Entangled;
        }

        return Math.Min(dimensionA, dimensionB) == 1 || (dimensionA * dimensionB <= 6) ? PptVerdict.Separable : PptVerdict.Inconclusive;
    }

    /// <summary>
    /// The concurrence of a two-qubit state, $\max(0,\lambda_1-\lambda_2-\lambda_3-\lambda_4)$ with $\lambda_i^2$ the eigenvalues
    /// of $\rho\,(Y\otimes Y)\bar\rho\,(Y\otimes Y)$, as an exact expression; <c>null</c> where no exact form is implemented.
    /// </summary>
    /// <remarks>
    /// Exact if at most two $\lambda_i$ are non-zero (in particular for pure states and mixtures of two pure states), or if all
    /// $\lambda_i^2$ are rational (Werner and Bell-diagonal states with rational weights).
    /// </remarks>
    public static Expression? Concurrence(DensityMatrix rho)
    {
        ArgumentNullException.ThrowIfNull(rho);
        var m = rho.ToArray();
        if (m.GetLength(0) != 4)
        {
            throw new ArgumentException("The concurrence is defined for two qubits.", nameof(rho));
        }

        if (!IsPositiveSemidefinite(m))
        {
            throw new ArgumentException("A density matrix is positive semidefinite.", nameof(rho));
        }

        // (Y x Y)_{i, 3-i} = -1, 1, 1, -1.
        int[] sign = [-1, 1, 1, -1];
        var flipped = new CyclotomicNumber[4, 4];
        for (var i = 0; i < 4; i++)
        {
            for (var j = 0; j < 4; j++)
            {
                var v = m[3 - i, 3 - j].Conjugate();
                flipped[i, j] = sign[i] * sign[j] > 0 ? v : -v;
            }
        }

        // det(x - R) = x^4 - e1 x^3 + e2 x^2 - e3 x + e4 with e_k >= 0.
        var c = CharacteristicPolynomial(Multiply(m, flipped));
        var e1 = -c[1];
        var e2 = c[2];
        if (c[3].IsZero && c[4].IsZero)
        {
            if (e1.IsZero)
            {
                return Expression.Constant(Rational.Zero);
            }

            // (sqrt(mu1) - sqrt(mu2))^2 = e1 - 2 sqrt(e2); equal roots are decided exactly, even if irrational.
            if (e1 * e1 == CyclotomicNumber.Of(4) * e2)
            {
                return Expression.Constant(Rational.Zero);
            }

            if (e2.IsZero)
            {
                return Root(e1);
            }

            var inner = e2.IsRational && RationalRoot(e2.ToRational()) is { } r
                ? (e1 - CyclotomicNumber.Of(new Rational(2) * r)).ToExpression()
                : e1.ToExpression() - Expression.Constant(new Rational(2)) * Expression.Sqrt(e2.ToExpression());
            return Expression.Sqrt(inner).Simplify();
        }

        return c.All(x => x.IsRational) ? FromRationalEigenvalues(c.Select(x => x.ToRational()).ToArray()) : null;
    }

    private static Expression? FromRationalEigenvalues(Rational[] coefficients)
    {
        var poly = coefficients.ToList();
        var roots = new List<Rational>();
        foreach (var root in Polynomial.Of([.. coefficients.Reverse()]).RationalRoots())
        {
            // Divide by (x - root) as often as it is a factor (coefficients are stored with the leading one first).
            while (poly.Count > 1 && poly.Aggregate(Rational.Zero, (s, a) => s * root + a).IsZero)
            {
                for (var i = 1; i < poly.Count - 1; i++)
                {
                    poly[i] += root * poly[i - 1];
                }

                poly.RemoveAt(poly.Count - 1);
                roots.Add(root);
            }
        }

        if (poly.Count > 1)
        {
            return null;
        }

        var lambdas = roots.OrderByDescending(x => x).Select(x => Expression.Sqrt(Expression.Constant(x)).Simplify()).ToArray();
        var difference = (lambdas[0] - lambdas[1] - lambdas[2] - lambdas[3]).Simplify();
        var sum = CyclotomicNumber.Zero;
        var ordered = roots.OrderByDescending(x => x).ToArray();
        for (var i = 0; i < 4; i++)
        {
            var value = CyclotomicNumber.Sqrt(ordered[i]);
            sum += i == 0 ? value : -value;
        }

        return IsPositive(sum) ? difference : Expression.Constant(Rational.Zero);
    }

    private static Expression Root(CyclotomicNumber x) => Expression.Sqrt(x.ToExpression()).Simplify();

    private static Rational? RationalRoot(Rational x)
    {
        var n = RationalMath.IntegerSqrt(x.Numerator);
        var d = RationalMath.IntegerSqrt(x.Denominator);
        return n * n == x.Numerator && d * d == x.Denominator ? new Rational(n, d) : null;
    }

    private static CyclotomicNumber[,] Multiply(CyclotomicNumber[,] a, CyclotomicNumber[,] b)
    {
        var n = a.GetLength(0);
        var r = Amplitude.Filled(n, n);
        for (var i = 0; i < n; i++)
        {
            for (var k = 0; k < n; k++)
            {
                if (a[i, k].IsZero)
                {
                    continue;
                }

                for (var j = 0; j < n; j++)
                {
                    r[i, j] += a[i, k] * b[k, j];
                }
            }
        }

        return r;
    }

    // Faddeev–LeVerrier: coefficients of det(x I - A), leading 1 first.
    private static CyclotomicNumber[] CharacteristicPolynomial(CyclotomicNumber[,] a)
    {
        var n = a.GetLength(0);
        var c = new CyclotomicNumber[n + 1];
        c[0] = CyclotomicNumber.One;
        var m = Amplitude.Filled(n, n);
        for (var k = 1; k <= n; k++)
        {
            for (var i = 0; i < n; i++)
            {
                m[i, i] += c[k - 1];
            }

            m = Multiply(a, m);
            var trace = CyclotomicNumber.Zero;
            for (var i = 0; i < n; i++)
            {
                trace += m[i, i];
            }

            c[k] = new Rational(-1, k) * trace;
        }

        return c;
    }

    // A Hermitian matrix is positive semidefinite iff (-1)^k c_k >= 0 for all k.
    private static bool IsPositiveSemidefinite(CyclotomicNumber[,] h)
    {
        var c = CharacteristicPolynomial(h);
        for (var k = 1; k < c.Length; k++)
        {
            var value = (k & 1) == 0 ? c[k] : -c[k];
            if (!value.IsZero && !IsPositive(value))
            {
                return false;
            }
        }

        return true;
    }

    // The sign of a real number; zero is decided exactly, otherwise the precision is raised until it is separated from 0.
    private static bool IsPositive(CyclotomicNumber value)
    {
        if (value.IsZero)
        {
            return false;
        }

        for (var digits = 30; digits <= 2000; digits *= 2)
        {
            var x = value.Approximate(digits).Re;
            if (Rational.Abs(x) > new Rational(1, System.Numerics.BigInteger.Pow(10, digits - 5)))
            {
                return x > Rational.Zero;
            }
        }

        throw new NotSupportedException("The sign of a very small number could not be separated from zero.");
    }
}
