using System.Numerics;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Quantum;

/// <summary>The exact number $\mathrm{sign}\cdot\sqrt{\text{square}}$ with a rational square.</summary>
public readonly record struct SignedRoot(int Sign, Rational Square)
{
    /// <summary>$0$.</summary>
    public static SignedRoot Zero => new(0, Rational.Zero);

    /// <summary>Whether the value is $0$.</summary>
    public bool IsZero => Sign == 0;

    /// <summary>The value as an expression.</summary>
    public Expression ToExpression() => Sign switch
    {
        0 => Expression.Constant(Rational.Zero),
        > 0 => Expression.Sqrt(Expression.Constant(Square)),
        _ => -Expression.Sqrt(Expression.Constant(Square)),
    };

    /// <summary>The value as a cyclotomic number (needs the factorization of the square).</summary>
    public CyclotomicNumber ToCyclotomic() => Sign == 0 ? CyclotomicNumber.Zero : Sign * CyclotomicNumber.Sqrt(Square);

    /// <inheritdoc/>
    public override string ToString() => Sign == 0 ? "0" : $"{(Sign < 0 ? "-" : "")}sqrt({Square})";
}

/// <summary>A coupled state $|J,M\rangle=\sum C\,|j_1m_1\rangle|j_2m_2\rangle$.</summary>
public sealed partial record CoupledState(Rational J, Rational M, IReadOnlyList<(Rational M1, Rational M2, SignedRoot Coefficient)> Terms);

/// <summary>
/// Clebsch–Gordan coefficients, Wigner $3j$ and $6j$ symbols and spin matrices, exact, in the Condon–Shortley phase convention
/// ($\hbar=1$). Spins are non-negative integers or half-integers up to $500$; a violated selection rule gives $0$.
/// </summary>
public static class AngularMomentum
{
    private const int SpinLimit = 500;

    /// <summary>$\langle j_1m_1\,j_2m_2\,|\,JM\rangle$ (Racah's formula).</summary>
    /// <exception cref="ArgumentException">A spin is not a non-negative half-integer, or $j-m$ is not an integer.</exception>
    public static SignedRoot ClebschGordan(Rational j1, Rational m1, Rational j2, Rational m2, Rational j, Rational m)
    {
        int a = Twice(j1), b = Twice(j2), c = Twice(j);
        int x = TwiceProjection(a, m1), y = TwiceProjection(b, m2), z = TwiceProjection(c, m);
        if (x + y != z || Math.Abs(x) > a || Math.Abs(y) > b || Math.Abs(z) > c || !Triangle(a, b, c))
        {
            return SignedRoot.Zero;
        }

        int t1 = (a + b - c) / 2, t2 = (a - x) / 2, t3 = (b + y) / 2, t4 = (c - b + x) / 2, t5 = (c - a - y) / 2;
        var sum = Rational.Zero;
        for (var k = Math.Max(0, Math.Max(-t4, -t5)); k <= Math.Min(t1, Math.Min(t2, t3)); k++)
        {
            var term = new Rational(1, F(k) * F(t1 - k) * F(t2 - k) * F(t3 - k) * F(t4 + k) * F(t5 + k));
            sum += (k & 1) == 0 ? term : -term;
        }

        if (sum.IsZero)
        {
            return SignedRoot.Zero;
        }

        var square = new Rational((c + 1) * F((c + a - b) / 2) * F((c - a + b) / 2) * F((a + b - c) / 2), F((a + b + c) / 2 + 1))
            * new Rational(F((c + z) / 2) * F((c - z) / 2) * F((a - x) / 2) * F((a + x) / 2) * F((b - y) / 2) * F((b + y) / 2))
            * sum * sum;
        return new SignedRoot(sum > Rational.Zero ? 1 : -1, square);
    }

    /// <summary>
    /// $\begin{pmatrix}j_1&amp;j_2&amp;j_3\\m_1&amp;m_2&amp;m_3\end{pmatrix}=\frac{(-1)^{j_1-j_2-m_3}}{\sqrt{2j_3+1}}
    /// \langle j_1m_1\,j_2m_2|j_3\,{-m_3}\rangle$.
    /// </summary>
    public static SignedRoot Wigner3J(Rational j1, Rational j2, Rational j3, Rational m1, Rational m2, Rational m3)
    {
        var cg = ClebschGordan(j1, m1, j2, m2, j3, -m3);
        if (cg.IsZero)
        {
            return cg;
        }

        var phase = (Twice(j1) - Twice(j2) - TwiceProjection(Twice(j3), m3)) / 2;
        return new SignedRoot((phase & 1) == 0 ? cg.Sign : -cg.Sign, cg.Square / (new Rational(2) * j3 + Rational.One));
    }

    /// <summary>The Wigner $6j$ symbol $\{j_1\,j_2\,j_3;\;j_4\,j_5\,j_6\}$ (Racah's single sum).</summary>
    public static SignedRoot Wigner6J(Rational j1, Rational j2, Rational j3, Rational j4, Rational j5, Rational j6)
    {
        int a = Twice(j1), b = Twice(j2), c = Twice(j3), d = Twice(j4), e = Twice(j5), f = Twice(j6);
        (int, int, int)[] triads = [(a, b, c), (a, e, f), (d, b, f), (d, e, c)];
        if (triads.Any(t => !Triangle(t.Item1, t.Item2, t.Item3)))
        {
            return SignedRoot.Zero;
        }

        var low = triads.Max(t => (t.Item1 + t.Item2 + t.Item3) / 2);
        int[] quads = [(a + b + d + e) / 2, (b + c + e + f) / 2, (c + a + f + d) / 2];
        var sum = Rational.Zero;
        for (var k = low; k <= quads.Min(); k++)
        {
            var denominator = BigInteger.One;
            foreach (var (p, q, r) in triads)
            {
                denominator *= F(k - (p + q + r) / 2);
            }

            foreach (var q in quads)
            {
                denominator *= F(q - k);
            }

            var term = new Rational(F(k + 1), denominator);
            sum += (k & 1) == 0 ? term : -term;
        }

        if (sum.IsZero)
        {
            return SignedRoot.Zero;
        }

        var square = sum * sum;
        foreach (var (p, q, r) in triads)
        {
            square *= new Rational(F((p + q - r) / 2) * F((p - q + r) / 2) * F((-p + q + r) / 2), F((p + q + r) / 2 + 1));
        }

        return new SignedRoot(sum > Rational.Zero ? 1 : -1, square);
    }

    /// <summary>All states $|J,M\rangle$ of two coupled spins, $J$ from $j_1+j_2$ down to $|j_1-j_2|$, $M$ from $J$ down.</summary>
    public static IReadOnlyList<CoupledState> Couple(Rational j1, Rational j2)
    {
        int a = Twice(j1), b = Twice(j2);
        var states = new List<CoupledState>();
        for (var c = a + b; c >= Math.Abs(a - b); c -= 2)
        {
            for (var z = c; z >= -c; z -= 2)
            {
                var terms = new List<(Rational, Rational, SignedRoot)>();
                for (var x = a; x >= -a; x -= 2)
                {
                    if (Math.Abs(z - x) <= b)
                    {
                        Rational m1 = new(x, 2), m2 = new(z - x, 2);
                        var value = ClebschGordan(j1, m1, j2, m2, new Rational(c, 2), new Rational(z, 2));
                        if (!value.IsZero)
                        {
                            terms.Add((m1, m2, value));
                        }
                    }
                }

                states.Add(new CoupledState(new Rational(c, 2), new Rational(z, 2), terms));
            }
        }

        return states;
    }

    /// <summary>
    /// The $(2j+1)$-dimensional matrices $J_x,J_y,J_z,J_+,J_-$ in the basis $m=j,j-1,\dots,-j$ ($j\le25$), with
    /// $[J_x,J_y]=iJ_z$ and $J^2=j(j+1)$.
    /// </summary>
    public static (CyclotomicNumber[,] X, CyclotomicNumber[,] Y, CyclotomicNumber[,] Z, CyclotomicNumber[,] Plus, CyclotomicNumber[,] Minus)
        SpinMatrices(Rational j)
    {
        var a = Twice(j);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(a, 50, nameof(j));
        var n = a + 1;
        var (x, y, z, plus, minus) = (Amplitude.Filled(n, n), Amplitude.Filled(n, n), Amplitude.Filled(n, n), Amplitude.Filled(n, n), Amplitude.Filled(n, n));
        var half = new Rational(1, 2);
        for (var i = 0; i < n; i++)
        {
            z[i, i] = CyclotomicNumber.Of(new Rational(a - 2 * i, 2));
            if (i > 0)
            {
                // J+ |j, j-i> = sqrt(i (2j+1-i)) |j, j-i+1>.
                var value = CyclotomicNumber.Sqrt(new Rational(i * (a + 1 - i)));
                plus[i - 1, i] = value;
                minus[i, i - 1] = value;
                x[i - 1, i] = x[i, i - 1] = half * value;
                y[i - 1, i] = -CyclotomicNumber.I * (half * value);
                y[i, i - 1] = CyclotomicNumber.I * (half * value);
            }
        }

        return (x, y, z, plus, minus);
    }

    private static bool Triangle(int a, int b, int c) => c >= Math.Abs(a - b) && c <= a + b && ((a + b + c) & 1) == 0;

    private static int Twice(Rational j)
    {
        var t = j * new Rational(2);
        return t.Denominator.IsOne && t.Numerator.Sign >= 0 && t.Numerator <= 2 * SpinLimit
            ? (int)t.Numerator
            : throw new ArgumentException($"{j} is not a spin between 0 and {SpinLimit}.");
    }

    private static int TwiceProjection(int twiceJ, Rational m)
    {
        var t = m * new Rational(2);
        return t.Denominator.IsOne && BigInteger.Abs(t.Numerator) <= 4 * SpinLimit && ((twiceJ - (int)t.Numerator) & 1) == 0
            ? (int)t.Numerator
            : throw new ArgumentException($"j - m must be an integer (m = {m}).");
    }

    private static BigInteger F(int n)
    {
        var r = BigInteger.One;
        for (var i = 2; i <= n; i++)
        {
            r *= i;
        }

        return r;
    }
}
