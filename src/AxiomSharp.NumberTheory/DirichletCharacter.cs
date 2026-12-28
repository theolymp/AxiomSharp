using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumberTheory;

/// <summary>
/// The group of Dirichlet characters modulo $n\le10^6$, built from generators of $(\mathbb{Z}/n)^*$ (a primitive root per odd
/// prime power, $-1$ and $5$ for powers of two).
/// </summary>
public sealed class DirichletGroup
{
    private readonly List<int> _orders = [];
    private readonly List<int[]> _logs = [];

    /// <summary>Creates the character group modulo <paramref name="modulus"/>.</summary>
    public DirichletGroup(int modulus)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(modulus, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(modulus, 1_000_000);
        Modulus = modulus;
        foreach (var (prime, e) in PrimeNumbers.PrimeFactorization((long)modulus))
        {
            var p = (int)prime;
            var q = 1;
            for (var i = 0; i < e; i++)
            {
                q *= p;
            }

            if (p > 2)
            {
                var g = (int)ModularArithmetic.PrimitiveRoot(q)!.Value;
                var order = q / p * (p - 1);
                var log = new int[q];
                long x = 1;
                for (var k = 0; k < order; k++)
                {
                    log[x] = k;
                    x = x * g % q;
                }

                _orders.Add(order);
                _logs.Add(log);
            }
            else if (e >= 2)
            {
                // a = (-1)^s 5^t (mod 2^e)
                var sign = new int[q];
                var five = new int[q];
                var order = q / 4;
                long x = 1;
                for (var k = 0; k < order; k++)
                {
                    five[x] = five[q - (int)x] = k;
                    sign[q - (int)x] = 1;
                    x = x * 5 % q;
                }

                _orders.Add(2);
                _logs.Add(sign);
                if (order > 1)
                {
                    _orders.Add(order);
                    _logs.Add(five);
                }
            }
        }
    }

    /// <summary>The modulus $n$.</summary>
    public int Modulus { get; }

    /// <summary>$\varphi(n)$, the number of characters.</summary>
    public int Order => _orders.Aggregate(1, (a, b) => a * b);

    /// <summary>Orders of the cyclic factors of $(\mathbb{Z}/n)^*$ belonging to the generators.</summary>
    public IReadOnlyList<int> GeneratorOrders => _orders;

    /// <summary>The character with index $0\le i&lt;\varphi(n)$; index $0$ is the principal character.</summary>
    public DirichletCharacter this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, Order);
            var k = new int[_orders.Count];
            for (var i = 0; i < k.Length; i++)
            {
                k[i] = index % _orders[i];
                index /= _orders[i];
            }

            return new DirichletCharacter(this, k);
        }
    }

    /// <summary>All characters.</summary>
    public IEnumerable<DirichletCharacter> Characters => Enumerable.Range(0, Order).Select(i => this[i]);

    // chi(a) = exp(2 pi i angle), or null if gcd(a, n) > 1.
    internal Rational? Angle(int[] exponents, BigInteger a)
    {
        var r = (int)ModularArithmetic.Mod(a, Modulus);
        if (BigInteger.GreatestCommonDivisor(r, Modulus) != 1)
        {
            return null;
        }

        var angle = Rational.Zero;
        for (var i = 0; i < _orders.Count; i++)
        {
            angle += new Rational((long)exponents[i] * _logs[i][r % _logs[i].Length] % _orders[i], _orders[i]);
        }

        return angle - Rational.Floor(angle);
    }
}

/// <summary>A Dirichlet character $\chi$ modulo $n$ with values that are exact roots of unity or $0$.</summary>
public sealed class DirichletCharacter : IEquatable<DirichletCharacter>
{
    private const int LevelLimit = 10_000;
    private readonly int[] _exponents;

    internal DirichletCharacter(DirichletGroup group, int[] exponents)
    {
        Group = group;
        _exponents = exponents;
    }

    /// <summary>The group this character belongs to.</summary>
    public DirichletGroup Group { get; }

    /// <summary>The modulus $n$.</summary>
    public int Modulus => Group.Modulus;

    /// <summary>$\theta\in[0,1)$ with $\chi(a)=e^{2\pi i\theta}$, or <c>null</c> if $\chi(a)=0$.</summary>
    public Rational? Angle(BigInteger a) => Group.Angle(_exponents, a);

    /// <summary>$\chi(a)$.</summary>
    public CyclotomicNumber this[BigInteger a] => Angle(a) is { } t
        ? CyclotomicNumber.RootOfUnity((int)t.Numerator, (int)t.Denominator)
        : CyclotomicNumber.Zero;

    /// <summary>The multiplicative order of the character.</summary>
    public int Order
    {
        get
        {
            var order = BigInteger.One;
            for (var i = 0; i < _exponents.Length; i++)
            {
                var m = Group.GeneratorOrders[i];
                var o = m / (int)BigInteger.GreatestCommonDivisor(m, _exponents[i]);
                order = order / BigInteger.GreatestCommonDivisor(order, o) * o;
            }

            return (int)order;
        }
    }

    /// <summary>Whether $\chi(a)=1$ for every $a$ coprime to $n$.</summary>
    public bool IsPrincipal => _exponents.All(k => k == 0);

    /// <summary>Whether $\chi(-1)=1$.</summary>
    public bool IsEven => Angle(-1) is { IsZero: true };

    /// <summary>The smallest $f\mid n$ such that $\chi(a)=1$ whenever $a\equiv1\pmod f$ and $\gcd(a,n)=1$.</summary>
    public int Conductor
    {
        get
        {
            for (var f = 1; f < Modulus; f++)
            {
                if (Modulus % f != 0)
                {
                    continue;
                }

                var trivial = true;
                for (var a = 1; a < Modulus && trivial; a += f)
                {
                    trivial = Angle(a) is not { IsZero: false };
                }

                if (trivial)
                {
                    return f;
                }
            }

            return Modulus;
        }
    }

    /// <summary>Whether the conductor equals the modulus.</summary>
    public bool IsPrimitive => Conductor == Modulus;

    /// <summary>$\overline\chi$.</summary>
    public DirichletCharacter Conjugate() => new(Group, _exponents.Select((k, i) => (Group.GeneratorOrders[i] - k) % Group.GeneratorOrders[i]).ToArray());

    /// <summary>The pointwise product.</summary>
    public static DirichletCharacter operator *(DirichletCharacter x, DirichletCharacter y) => x.Modulus == y.Modulus
        ? new(x.Group, x._exponents.Select((k, i) => (k + y._exponents[i]) % x.Group.GeneratorOrders[i]).ToArray())
        : throw new ArgumentException("The characters have different moduli.");

    /// <summary>The Gauss sum $\tau_a(\chi)=\sum_{m\bmod n}\chi(m)\,e^{2\pi iam/n}$ as an exact cyclotomic number.</summary>
    /// <exception cref="NotSupportedException">$\mathrm{lcm}(\text{order},n)>10^4$.</exception>
    public CyclotomicNumber GaussSum(BigInteger? a = null)
    {
        var order = Order;
        var level = (long)order / (long)BigInteger.GreatestCommonDivisor(order, Modulus) * Modulus;
        if (level > LevelLimit)
        {
            throw new NotSupportedException($"Gauss sums are computed in cyclotomic fields of level at most {LevelLimit}.");
        }

        var shift = (int)ModularArithmetic.Mod(a ?? 1, Modulus);
        var weights = new Rational[level];
        for (var m = 0; m < Modulus; m++)
        {
            if (Angle(m) is { } t)
            {
                var j = (t.Numerator * (level / t.Denominator) + (long)m * shift % Modulus * (level / Modulus)) % level;
                weights[(int)j] += Rational.One;
            }
        }

        return CyclotomicNumber.SumOfRootsOfUnity(weights);
    }

    /// <inheritdoc/>
    public bool Equals(DirichletCharacter? other) => other is not null && other.Modulus == Modulus && _exponents.AsSpan().SequenceEqual(other._exponents);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as DirichletCharacter);

    /// <inheritdoc/>
    public override int GetHashCode() => _exponents.Aggregate(Modulus, HashCode.Combine);

    /// <inheritdoc/>
    public override string ToString() => $"chi mod {Modulus} [{string.Join(", ", _exponents)}]";
}
