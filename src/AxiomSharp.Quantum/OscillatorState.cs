using System.Collections.Immutable;
using System.Numerics;
using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Physics;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Quantum;

/// <summary>
/// The state $n$ of the harmonic oscillator in one dimension. Positions $\xi = x/x_0$ are in oscillator lengths
/// $x_0 = \sqrt{\hbar/(m\omega)}$, momenta in $\hbar/x_0$.
/// </summary>
public sealed class OscillatorState
{
    /// <summary>The largest level that is supported.</summary>
    public const int Largest = 60;

    private readonly Rational[] _hermite;

    /// <summary>The state with $n$ quanta.</summary>
    /// <exception cref="ArgumentOutOfRangeException">$n$ is negative or above <see cref="Largest"/>.</exception>
    public OscillatorState(int level)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(level);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(level, Largest);
        Level = level;
        // H_{k+1} = 2 x H_k - 2 k H_{k-1}
        Rational[] before = [0], now = [1];
        for (var k = 0; k < level; k++)
        {
            var next = new Rational[k + 2];
            for (var i = 0; i < next.Length; i++)
            {
                var shifted = i > 0 ? now[i - 1] * 2 : Rational.Zero;
                var old = i < before.Length ? before[i] * (2 * k) : Rational.Zero;
                next[i] = shifted - old;
            }

            (before, now) = (now, next);
        }

        _hermite = now;
    }

    /// <summary>The number of quanta $n$, which is also the number of nodes.</summary>
    public int Level { get; }

    // 2^n n!
    private Rational Norm
    {
        get
        {
            var product = BigInteger.One;
            for (var i = 1; i <= Level; i++)
            {
                product *= 2 * i;
            }

            return new(product, BigInteger.One);
        }
    }

    private static Expression C(Rational value) => Expression.Constant(value);

    /// <summary>$\psi_n(\xi) = H_n(\xi) e^{-\xi^2/2} / \sqrt{2^n n! \sqrt\pi}$, unit $x_0^{-1/2}$.</summary>
    public Expression WaveFunction(Expression xi)
    {
        ArgumentNullException.ThrowIfNull(xi);
        var factor = Expression.Sqrt(C(Norm) * Expression.Sqrt(Expression.Pi));
        return (Polynomial.Of(_hermite).ToExpression(xi) * Expression.Exp(-(xi * xi) / C(2)) / factor).Simplify();
    }

    /// <summary>The probability density $\psi_n(\xi)^2$.</summary>
    public Expression Density(Expression xi)
    {
        var psi = WaveFunction(xi);
        return (psi * psi).Simplify();
    }

    // integral of x^shift a b e^{-x^2} divided by sqrt(pi): (2j-1)!!/2^j for the even power 2j
    private static Rational Moment(Rational[] a, Rational[] b, int shift)
    {
        var sum = Rational.Zero;
        for (var i = 0; i < a.Length; i++)
        {
            for (var j = 0; j < b.Length; j++)
            {
                var power = i + j + shift;
                if (power % 2 != 0 || a[i].IsZero || b[j].IsZero)
                {
                    continue;
                }

                var value = Rational.One;
                for (var k = 1; k < power; k += 2)
                {
                    value *= new Rational(k, 2);
                }

                sum += a[i] * b[j] * value;
            }
        }

        return sum;
    }

    /// <summary>The exact expectation value $\langle\xi^k\rangle$.</summary>
    /// <exception cref="ArgumentOutOfRangeException">$k$ is negative (the integral diverges in general) or above 100.</exception>
    public Rational Expectation(int power)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(power);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(power, 100);
        return Moment(_hermite, _hermite, power) / Norm;
    }

    /// <summary>$\langle p^2\rangle$ in $(\hbar/x_0)^2$, from the derivative of the wave function.</summary>
    public Rational SquaredMomentumExpectation
    {
        get
        {
            // psi' = (H' - xi H) e^{-xi^2/2}
            var q = new Rational[_hermite.Length + 1];
            for (var j = 0; j < _hermite.Length; j++)
            {
                q[j + 1] -= _hermite[j];
                if (j > 0)
                {
                    q[j - 1] += _hermite[j] * j;
                }
            }

            return Moment(q, q, 0) / Norm;
        }
    }

    /// <summary>The overlap of two states: 1 for the same level, else 0, computed from the integral.</summary>
    public Expression Overlap(OscillatorState other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var sum = Moment(_hermite, other._hermite, 0);
        return sum.IsZero ? C(0) : (C(sum) / Expression.Sqrt(C(Norm * other.Norm))).Simplify();
    }

    private static int Digits(int digits)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digits, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digits, 500);
        return digits;
    }

    /// <summary>The nodes in oscillator lengths, ascending, with <paramref name="digits"/> correct decimals.</summary>
    public ImmutableArray<Rational> Nodes(int digits = 30) => [.. OrbitalRoots.Of(_hermite, Digits(digits))];

    /// <summary>
    /// The most likely position $|\xi|$ with <paramref name="digits"/> correct decimals (it is taken on both sides): the
    /// outermost maximum of the density, which is the highest one.
    /// </summary>
    public Rational MostLikelyPosition(int digits = 30)
    {
        // the extrema of psi: H' - xi H = 0
        var q = new Rational[_hermite.Length + 1];
        for (var j = 0; j < _hermite.Length; j++)
        {
            q[j + 1] -= _hermite[j];
            if (j > 0)
            {
                q[j - 1] += _hermite[j] * j;
            }
        }

        return Level == 0 ? Rational.Zero : RationalMath.Round(OrbitalRoots.Of(q, Digits(digits) + 2).Max(), digits);
    }

    /// <summary>The energy $\hbar\omega (n + \tfrac12)$.</summary>
    public SiResult<Energy> Energy(Si<AngularFrequency> frequency) =>
        new((C(PhysicalConstants.Planck * new Rational((2 * Level) + 1, 4)) * frequency.Value / Expression.Pi).Simplify());

    /// <summary>The oscillator length $x_0 = \sqrt{\hbar/(m\omega)}$ for a mass given by the caller.</summary>
    public static SiResult<Length> Length(Si<Mass> mass, Si<AngularFrequency> frequency) =>
        new(Expression.Sqrt(C(PhysicalConstants.Planck / 2) / (Expression.Pi * mass.Value * frequency.Value)).Simplify());

    /// <inheritdoc />
    public override string ToString() => $"oscillator level {Level}";
}
