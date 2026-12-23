#nullable enable

namespace AxiomSharp.AlgebraicStructures;

// Fundamental structures of abstract algebra:
// groups, rings, fields, vector spaces, modules and algebras.

#region Basic abstractions

/// <summary>
/// Base interface of all algebraic structures.
/// Defines the properties that every structure has.
/// </summary>
/// <typeparam name="T">The element type of the structure.</typeparam>
public interface IAlgebraicStructure<T>
{
    /// <summary>
    /// The carrier set of the structure.
    /// </summary>
    IEnumerable<T> Elements { get; }

    /// <summary>
    /// Tests whether an element belongs to the structure.
    /// </summary>
    bool Contains(T element);

    /// <summary>
    /// The order (number of elements) of the structure.
    /// <c>null</c> for infinite structures.
    /// </summary>
    int? Order { get; }

    /// <summary>
    /// Whether the structure is finite (the order is known).
    /// </summary>
    bool IsFinite => Order.HasValue;

    /// <summary>
    /// Checks the structural properties (associativity, commutativity and so on).
    /// </summary>
    bool VerifyAxioms();
}

/// <summary>
/// Interface of structures with a binary operation.
/// </summary>
/// <typeparam name="T">The element type.</typeparam>
public interface IBinaryOperation<T> where T : IEquatable<T>
{
    /// <summary>
    /// The binary operation of the structure.
    /// </summary>
    T Operation(T left, T right);

    /// <summary>
    /// The symbol of the operation (for example "+", "*", "∘").
    /// </summary>
    string OperationSymbol { get; }

    /// <summary>
    /// Tests whether the operation is associative.
    /// </summary>
    bool IsAssociative { get; }

    /// <summary>
    /// Tests whether the operation is commutative.
    /// </summary>
    bool IsCommutative { get; }
}

#endregion

#region Groups

/// <summary>
/// Interface of mathematical groups.
/// A group is a set with an associative operation, a neutral element and inverses.
/// </summary>
/// <typeparam name="T">The element type of the group.</typeparam>
public interface IGroup<T> : IAlgebraicStructure<T>, IBinaryOperation<T> where T : IEquatable<T>
{
    /// <summary>
    /// The neutral element (identity) of the group.
    /// </summary>
    T Identity { get; }

    /// <summary>
    /// Computes the inverse of an element.
    /// </summary>
    T Inverse(T element);

    /// <summary>
    /// Computes a power of an element (repeated application of the operation).
    /// </summary>
    T Power(T element, int exponent);

    /// <summary>
    /// Tests whether the group is abelian (commutative).
    /// </summary>
    bool IsAbelian { get; }
}

/// <summary>
/// Abstract base class of groups.
/// </summary>
/// <typeparam name="T">The element type of the group.</typeparam>
public abstract class Group<T> : IGroup<T> where T : IEquatable<T>
{
    /// <inheritdoc/>
    public abstract IEnumerable<T> Elements { get; }
    /// <inheritdoc/>
    public abstract T Identity { get; }
    /// <inheritdoc/>
    public abstract string OperationSymbol { get; }
    /// <inheritdoc/>
    public abstract int? Order { get; }

    /// <inheritdoc/>
    public abstract bool Contains(T element);
    /// <inheritdoc/>
    public abstract T Operation(T left, T right);
    /// <inheritdoc/>
    public abstract T Inverse(T element);

    /// <inheritdoc/>
    public virtual T Power(T element, int exponent)
    {
        if (exponent == 0)
        {
            return Identity;
        }

        if (exponent == 1)
        {
            return element;
        }

        if (exponent < 0)
        {
            return Power(Inverse(element), -exponent);
        }

        var result = Identity;
        var current = element;
        var exp = exponent;

        while (exp > 0)
        {
            if (exp % 2 == 1)
            {
                result = Operation(result, current);
            }

            current = Operation(current, current);
            exp /= 2;
        }

        return result;
    }

    /// <inheritdoc/>
    public virtual bool IsAssociative => VerifyAssociativity();
    /// <inheritdoc/>
    public virtual bool IsCommutative => VerifyCommutativity();
    /// <inheritdoc/>
    public virtual bool IsAbelian => IsCommutative;

    /// <inheritdoc/>
    public virtual bool VerifyAxioms()
    {
        return VerifyAssociativity() &&
               VerifyIdentityProperty() &&
               VerifyInverseProperty();
    }

    /// <summary>
    /// Tests associativity by Light's test: the elements $a$ with $(x a) y = x (a y)$ for all $x, y$ form a set closed under the
    /// operation, so it suffices to test $a$ in a generating set ($O(|G|^2 \log |G|)$ products). Performed for finite groups of
    /// order at most <see cref="ExactVerificationLimit"/>; larger or infinite groups are not checked and the method returns
    /// <c>true</c>.
    /// </summary>
    protected virtual bool VerifyAssociativity()
    {
        if (Order is not { } n || n > ExactVerificationLimit)
        {
            return true;
        }

        var elements = Elements.ToList();
        foreach (var g in GroupTheory.GreedyGenerators(elements, Identity, Operation))
        {
            foreach (var x in elements)
            {
                var xg = Operation(x, g);
                foreach (var y in elements)
                {
                    if (!Operation(xg, y).Equals(Operation(x, Operation(g, y))))
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    /// <summary>Largest order for which associativity is verified exactly.</summary>
    public const int ExactVerificationLimit = 2000;

    /// <summary>
    /// Tests commutativity: a group is abelian iff its generators commute pairwise, so a greedy generating set (at most
    /// $\log_2 |G|$ elements) is tested. Performed for finite groups whose elements can be enumerated (order at most $10^6$);
    /// otherwise the method returns <c>true</c> without checking.
    /// </summary>
    protected virtual bool VerifyCommutativity()
    {
        if (Order is not { } n || n > 1_000_000)
        {
            return true;
        }

        var generators = GroupTheory.GreedyGenerators(Elements, Identity, Operation);
        return generators.All(a => generators.All(b => Operation(a, b).Equals(Operation(b, a))));
    }

    /// <summary>
    /// Tests $e \cdot x = x \cdot e = x$ for every element of <see cref="Elements"/> (requires an enumerable carrier set).
    /// </summary>
    protected virtual bool VerifyIdentityProperty()
    {
        var identity = Identity;
        return Elements.All(x => Operation(x, identity).Equals(x) && Operation(identity, x).Equals(x));
    }

    /// <summary>
    /// Tests $x \cdot x^{-1} = x^{-1} \cdot x = e$ for every element of <see cref="Elements"/> (requires an enumerable carrier set).
    /// </summary>
    protected virtual bool VerifyInverseProperty()
    {
        var identity = Identity;
        return Elements.All(x => Operation(x, Inverse(x)).Equals(identity) && Operation(Inverse(x), x).Equals(identity));
    }
}

/// <summary>
/// The cyclic group Z_n = {0, 1, 2, ..., n-1} with addition modulo n.
/// </summary>
public class CyclicGroup : Group<int>
{
    private readonly int _modulus;

    /// <summary>
    /// Creates the cyclic group $\mathbb{Z}_n$ of the given order. Throws <see cref="ArgumentException"/> unless the modulus is positive.
    /// </summary>
    public CyclicGroup(int modulus)
    {
        if (modulus <= 0)
        {
            throw new ArgumentException("Modulus must be positive");
        }

        _modulus = modulus;
    }

    /// <inheritdoc/>
    public override IEnumerable<int> Elements => Enumerable.Range(0, _modulus);
    /// <inheritdoc/>
    public override int Identity => 0;
    /// <inheritdoc/>
    public override string OperationSymbol => "+";
    /// <inheritdoc/>
    public override int? Order => _modulus;

    /// <inheritdoc/>
    public override bool Contains(int element) => element >= 0 && element < _modulus;

    /// <inheritdoc/>
    public override int Operation(int left, int right) => (left + right) % _modulus;

    /// <inheritdoc/>
    public override int Inverse(int element) => element == 0 ? 0 : _modulus - element;

    /// <summary>
    /// Returns the conventional name <c>Z_n</c>.
    /// </summary>
    public override string ToString() => $"Z_{_modulus}";
}

/// <summary>
/// The dihedral group D_n: the symmetry group of the regular n-gon.
/// It contains n rotations and n reflections.
/// </summary>
public class DihedralGroup : Group<DihedralElement>
{
    private readonly int _n;
    private readonly List<DihedralElement> _elements;

    /// <summary>
    /// Creates the dihedral group $D_n$ of order $2n$. Throws <see cref="ArgumentException"/> for $n \lt 3$.
    /// </summary>
    public DihedralGroup(int n)
    {
        if (n < 3)
        {
            throw new ArgumentException("n must be at least 3");
        }

        _n = n;

        _elements = new List<DihedralElement>();
        // rotations r^0, r^1, ..., r^(n-1)
        for (int i = 0; i < n; i++)
        {
            _elements.Add(new DihedralElement(DihedralElementType.Rotation, i));
        }

        // reflections s, sr, sr^2, ..., sr^(n-1)
        for (int i = 0; i < n; i++)
        {
            _elements.Add(new DihedralElement(DihedralElementType.Reflection, i));
        }
    }

    /// <inheritdoc/>
    public override IEnumerable<DihedralElement> Elements => _elements;
    /// <summary>
    /// Rotation $r^k$ by $2\pi k / n$.
    /// </summary>
    public override DihedralElement Identity => new(DihedralElementType.Rotation, 0);
    /// <inheritdoc/>
    public override string OperationSymbol => "∘";
    /// <inheritdoc/>
    public override int? Order => 2 * _n;

    /// <inheritdoc/>
    public override bool Contains(DihedralElement element) => _elements.Contains(element);

    /// <inheritdoc/>
    public override DihedralElement Operation(DihedralElement left, DihedralElement right)
    {
        // multiplication in the dihedral group:
        // r^i * r^j = r^(i+j mod n)
        // r^i * sr^j = sr^(j-i mod n)  
        // sr^i * r^j = sr^(i+j mod n)
        // sr^i * sr^j = r^(j-i mod n)

        if (left.Type == DihedralElementType.Rotation && right.Type == DihedralElementType.Rotation)
        {
            return new DihedralElement(DihedralElementType.Rotation, (left.Index + right.Index) % _n);
        }
        else if (left.Type == DihedralElementType.Rotation && right.Type == DihedralElementType.Reflection)
        {
            return new DihedralElement(DihedralElementType.Reflection, (right.Index - left.Index + _n) % _n);
        }
        else if (left.Type == DihedralElementType.Reflection && right.Type == DihedralElementType.Rotation)
        {
            return new DihedralElement(DihedralElementType.Reflection, (left.Index + right.Index) % _n);
        }
        else // two reflections
        {
            return new DihedralElement(DihedralElementType.Rotation, (right.Index - left.Index + _n) % _n);
        }
    }

    /// <inheritdoc/>
    public override DihedralElement Inverse(DihedralElement element)
    {
        if (element.Type == DihedralElementType.Rotation)
        {
            return element.Index == 0 ? element : new DihedralElement(DihedralElementType.Rotation, _n - element.Index);
        }
        else
        {
            return element; // reflections are their own inverses
        }
    }

    /// <summary>
    /// Returns the conventional name <c>D_n</c>.
    /// </summary>
    public override string ToString() => $"D_{_n}";
}

/// <summary>
/// Element of a dihedral group.
/// </summary>
public record DihedralElement(DihedralElementType Type, int Index) : IEquatable<DihedralElement>
{
    /// <summary>
    /// Returns <c>e</c>, <c>r^k</c>, <c>s</c> or <c>sr^k</c> for rotations and reflections.
    /// </summary>
    public override string ToString() => Type switch
    {
        DihedralElementType.Rotation => Index == 0 ? "e" : $"r^{Index}",
        DihedralElementType.Reflection => Index == 0 ? "s" : $"sr^{Index}",
        _ => "unknown"
    };
}

/// <summary>
/// Kind of an element of a dihedral group $D_n$: rotation $r^k$ or reflection $s r^k$.
/// </summary>
public enum DihedralElementType
{
    /// <summary>
    /// Rotation $r^k$ by $2\pi k / n$.
    /// </summary>
    Rotation,
    Reflection
}

#endregion

#region Rings

/// <summary>
/// Interface of mathematical rings.
/// A ring is a set with two operations, addition and multiplication.
/// </summary>
/// <typeparam name="T">The element type of the ring.</typeparam>
public interface IRing<T> : IAlgebraicStructure<T> where T : IEquatable<T>
{
    /// <summary>
    /// Addition in the ring.
    /// </summary>
    T Add(T left, T right);

    /// <summary>
    /// Multiplication in the ring.
    /// </summary>
    T Multiply(T left, T right);

    /// <summary>
    /// The additive neutral element (zero).
    /// </summary>
    T Zero { get; }

    /// <summary>
    /// The multiplicative neutral element (one), if there is one.
    /// </summary>
    T? One { get; }

    /// <summary>
    /// The additive inverse of an element.
    /// </summary>
    T AdditiveInverse(T element);

    /// <summary>
    /// The multiplicative inverse of an element, if it exists.
    /// </summary>
    T? MultiplicativeInverse(T element);

    /// <summary>
    /// Tests whether the ring is commutative.
    /// </summary>
    bool IsCommutative { get; }

    /// <summary>
    /// Tests whether the ring has a unity.
    /// </summary>
    bool HasUnity { get; }

    /// <summary>
    /// Tests whether the ring is an integral domain (no zero divisors).
    /// </summary>
    bool IsIntegralDomain { get; }

    /// <summary>
    /// The additive neutral element (synonym of <see cref="Zero"/>).
    /// </summary>
    T AdditiveIdentity => Zero;

    /// <summary>
    /// The multiplicative neutral element (synonym of <see cref="One"/>).
    /// </summary>
    T MultiplicativeIdentity => One!;

    /// <summary>
    /// The unity (synonym of <see cref="One"/>).
    /// </summary>
    T Unity => One!;

    /// <summary>
    /// The additive inverse (synonym of <see cref="AdditiveInverse"/>).
    /// </summary>
    T Negate(T element) => AdditiveInverse(element);
}

/// <summary>
/// Abstract base class of rings.
/// </summary>
/// <typeparam name="T">The element type of the ring.</typeparam>
public abstract class Ring<T> : IRing<T>, AxiomSharp.Core.Algebra.ICoefficientRing<T> where T : IEquatable<T>
{
    // Coefficient-domain view (Core.Algebra.ICoefficientRing): lets the shared polynomial kernels run over this ring.
    // Elements of a runtime ring are in canonical form, so equality is Equals.
    T AxiomSharp.Core.Algebra.ICoefficientRing<T>.One => One ?? throw new InvalidOperationException($"{this} has no unity.");
    T AxiomSharp.Core.Algebra.IRingValues<T>.Subtract(T a, T b) => Add(a, AdditiveInverse(b));
    T AxiomSharp.Core.Algebra.ICoefficientRing<T>.Negate(T a) => AdditiveInverse(a);
    bool AxiomSharp.Core.Algebra.IRingValues<T>.IsZero(T a) => a.Equals(Zero);
    bool AxiomSharp.Core.Algebra.ICoefficientRing<T>.AreEqual(T a, T b) => a.Equals(b);
    bool AxiomSharp.Core.Algebra.ICoefficientRing<T>.TryInverse(T a, out T inverse) => RingFacts.TryInverse(this, a, out inverse);
    bool AxiomSharp.Core.Algebra.ICoefficientRing<T>.IsField => this is IField<T>;
    long AxiomSharp.Core.Algebra.ICoefficientRing<T>.Characteristic => _characteristic ??= RingFacts.Characteristic(this);
    long AxiomSharp.Core.Algebra.ICoefficientRing<T>.Cardinality => Order ?? 0;
    private int? _characteristic;

    /// <inheritdoc/>
    public abstract IEnumerable<T> Elements { get; }
    /// <inheritdoc/>
    public abstract int? Order { get; }
    /// <inheritdoc/>
    public abstract T Zero { get; }
    /// <inheritdoc/>
    public abstract T? One { get; }

    /// <inheritdoc/>
    public abstract bool Contains(T element);
    /// <inheritdoc/>
    public abstract T Add(T left, T right);
    /// <inheritdoc/>
    public abstract T Multiply(T left, T right);
    /// <inheritdoc/>
    public abstract T AdditiveInverse(T element);

    /// <inheritdoc/>
    public virtual T? MultiplicativeInverse(T element)
    {
        // default implementation: only for units of finite rings
        if (!HasUnity || One == null)
        {
            return default;
        }

        foreach (var candidate in Elements)
        {
            if (Multiply(element, candidate).Equals(One) && Multiply(candidate, element).Equals(One))
            {
                return candidate;
            }
        }
        return default;
    }

    /// <inheritdoc/>
    public abstract bool IsCommutative { get; }
    /// <inheritdoc/>
    public virtual bool HasUnity => One != null;

    /// <inheritdoc/>
    public virtual bool IsIntegralDomain
    {
        get
        {
            if (!IsCommutative || !HasUnity)
            {
                return false;
            }

            // look for zero divisors
            foreach (var a in Elements.Where(x => !x.Equals(Zero)))
            {
                foreach (var b in Elements.Where(x => !x.Equals(Zero)))
                {
                    if (Multiply(a, b).Equals(Zero))
                    {
                        return false;
                    }
                }
            }
            return true;
        }
    }

    /// <inheritdoc/>
    public virtual bool VerifyAxioms()
    {
        return VerifyAdditiveGroup() &&
               VerifyMultiplicativeAssociativity() &&
               VerifyDistributivity();
    }

    /// <summary>
    /// Tests that $(R,+)$ is an abelian group by wrapping the ring in its additive group.
    /// </summary>
    protected virtual bool VerifyAdditiveGroup()
    {
        // (R, +) must be an abelian group
        var additiveGroup = new RingAdditiveGroup<T>(this);
        return additiveGroup.VerifyAxioms() && additiveGroup.IsAbelian;
    }

    /// <summary>
    /// Tests $(ab)c = a(bc)$. Once distributivity holds the associator $(a, b, c) \mapsto (ab)c - a(bc)$ is additive in each
    /// argument, so it suffices to test the triples of a generating set of $(R, +)$ (at most $\log_2 |R|$ elements); the check
    /// is performed for finite rings of order at most <see cref="ExactVerificationLimit"/>, otherwise it returns <c>true</c>.
    /// </summary>
    protected virtual bool VerifyMultiplicativeAssociativity()
    {
        if (Order is not { } n || n > ExactVerificationLimit)
        {
            return true;
        }

        if (!VerifyDistributivity())
        {
            return n > 100 || AllTriples(Elements.ToList());
        }

        return AllTriples(GroupTheory.GreedyGenerators(Elements, Zero, Add));

        bool AllTriples(List<T> s)
        {
            foreach (var a in s)
            {
                foreach (var b in s)
                {
                    var ab = Multiply(a, b);
                    foreach (var c in s)
                    {
                        if (!Multiply(ab, c).Equals(Multiply(a, Multiply(b, c))))
                        {
                            return false;
                        }
                    }
                }
            }

            return true;
        }
    }

    /// <summary>Largest order for which <see cref="VerifyAxioms"/> checks associativity and distributivity exactly.</summary>
    public const int ExactVerificationLimit = 2000;

    /// <summary>
    /// Tests the distributive laws $a(b+c) = ab + ac$ and $(a+b)c = ac + bc$: they say that left and right multiplication by
    /// every $a$ are additive maps, which (as for homomorphisms) needs only $c$ from a generating set of $(R, +)$, i.e.
    /// $O(|R|^2 \log |R|)$ tests. Performed for finite rings of order at most <see cref="ExactVerificationLimit"/>; otherwise
    /// returns <c>true</c> without checking.
    /// </summary>
    protected virtual bool VerifyDistributivity()
    {
        if (Order is not { } n || n > ExactVerificationLimit)
        {
            return true;
        }

        var elements = Elements.ToList();
        var generators = GroupTheory.GreedyGenerators(elements, Zero, Add);
        foreach (var a in elements)
        {
            foreach (var b in elements)
            {
                var ab = Multiply(a, b);
                var ba = Multiply(b, a);
                foreach (var g in generators)
                {
                    if (!Multiply(a, Add(b, g)).Equals(Add(ab, Multiply(a, g))))
                    {
                        return false;
                    }

                    if (!Multiply(Add(b, g), a).Equals(Add(ba, Multiply(g, a))))
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }
}

/// <summary>
/// Helper: the additive group of a ring.
/// </summary>
internal class RingAdditiveGroup<T> : Group<T> where T : IEquatable<T>
{
    private readonly IRing<T> _ring;

    public RingAdditiveGroup(IRing<T> ring)
    {
        _ring = ring;
    }

    public override IEnumerable<T> Elements => _ring.Elements;
    public override T Identity => _ring.Zero;
    public override string OperationSymbol => "+";
    public override int? Order => _ring.Order;

    public override bool Contains(T element) => _ring.Contains(element);
    public override T Operation(T left, T right) => _ring.Add(left, right);
    public override T Inverse(T element) => _ring.AdditiveInverse(element);
}

/// <summary>
/// The ring of integers modulo n: Z/nZ.
/// </summary>
public class IntegerModuloRing : Ring<int>
{
    private readonly int _modulus;

    /// <summary>
    /// Creates the residue class ring $\mathbb{Z}/n\mathbb{Z}$. Throws <see cref="ArgumentException"/> unless $n \gt 1$.
    /// </summary>
    public IntegerModuloRing(int modulus)
    {
        if (modulus <= 1)
        {
            throw new ArgumentException("Modulus must be > 1");
        }

        _modulus = modulus;
    }

    /// <inheritdoc/>
    /// <summary>Two instances are equal if they have the same modulus (polynomials over them then mix and compare equal).</summary>
    public override bool Equals(object? obj) => obj is IntegerModuloRing other && other.GetType() == GetType() && other._modulus == _modulus;

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(GetType(), _modulus);

    public override IEnumerable<int> Elements => Enumerable.Range(0, _modulus);
    /// <inheritdoc/>
    public override int? Order => _modulus;
    /// <inheritdoc/>
    public override int Zero => 0;
    /// <inheritdoc/>
    public override int One => 1;

    /// <inheritdoc/>
    public override bool Contains(int element) => element >= 0 && element < _modulus;

    /// <inheritdoc/>
    public override int Add(int left, int right) => (int)(((long)left + right) % _modulus);

    /// <inheritdoc/>
    public override int Multiply(int left, int right) => (int)((long)left * right % _modulus);

    /// <inheritdoc/>
    public override int AdditiveInverse(int element) => element == 0 ? 0 : _modulus - element;

    /// <inheritdoc/>
    public override bool IsCommutative => true;

    /// <summary>The modulus $n$.</summary>
    public int Modulus => _modulus;

    /// <summary>True if $\mathbb{Z}/n\mathbb{Z}$ is a field, i.e. $n$ is prime.</summary>
    public bool IsField => Units.Count == _modulus - 1;

    /// <summary>True if $a$ is a unit, i.e. $\gcd(a, n) = 1$.</summary>
    public bool IsUnit(int a) => System.Numerics.BigInteger.GreatestCommonDivisor(a, _modulus).IsOne;

    /// <summary>The unit group $(\mathbb{Z}/n\mathbb{Z})^{\times} = \{a : \gcd(a,n) = 1\}$, of order $\varphi(n)$ (Euler's totient).</summary>
    public IReadOnlyList<int> Units => Elements.Where(IsUnit).ToList();

    /// <summary>
    /// The zero divisors: the non-zero $a$ with $ab = 0$ for some $b \ne 0$; in $\mathbb{Z}/n\mathbb{Z}$ these are exactly
    /// the non-zero non-units ($1 \lt \gcd(a,n)$).
    /// </summary>
    public IReadOnlyList<int> ZeroDivisors => Elements.Where(a => a != 0 && !IsUnit(a)).ToList();

    /// <summary>The nilpotent elements: $a^k = 0$ for some $k$, i.e. every prime factor of $n$ divides $a$.</summary>
    public IReadOnlyList<int> Nilpotents => Elements.Where(a =>
    {
        int power = a;
        for (int k = 0; k < 32 && power != 0; k++)
        {
            power = Multiply(power, a);
        }

        return power == 0;
    }).ToList();

    /// <summary>
    /// The inverse of a unit by the extended Euclidean algorithm ($s a + t n = 1 \Rightarrow a^{-1} = s \bmod n$);
    /// <c>null</c> if $a$ is no unit.
    /// </summary>
    public int? Inverse(int a)
    {
        long r0 = _modulus, r1 = ((a % _modulus) + _modulus) % _modulus, t0 = 0, t1 = 1;
        while (r1 != 0)
        {
            long q = r0 / r1;
            (r0, r1) = (r1, r0 - q * r1);
            (t0, t1) = (t1, t0 - q * t1);
        }
        if (r0 != 1)
        {
            return null;
        }

        return (int)(((t0 % _modulus) + _modulus) % _modulus);
    }

    /// <summary>The inverse of a unit; returns 0 if $a$ is no unit (the base class has no "no inverse" value for <c>int</c>).</summary>
    public override int MultiplicativeInverse(int element) => Inverse(element) ?? 0;

    /// <summary>The multiplicative group of units as a <see cref="CayleyTableGroup{T}"/> (exact group axioms checked).</summary>
    public CayleyTableGroup<int> UnitGroup() => new(Units, Multiply, "·");

    /// <summary>
    /// Returns the conventional name <c>Z/nZ</c>.
    /// </summary>
    public override string ToString() => $"Z/{_modulus}Z";
}

#endregion

#region Fields

/// <summary>
/// Interface of mathematical fields.
/// A field is a commutative ring in which every non-zero element is invertible.
/// </summary>
/// <typeparam name="T">The element type of the field.</typeparam>
public interface IField<T> : IRing<T> where T : IEquatable<T>
{
    /// <summary>
    /// Division in the field (only by non-zero divisors).
    /// </summary>
    T Divide(T dividend, T divisor);
}

/// <summary>
/// Abstract base class of fields.
/// </summary>
/// <typeparam name="T">The element type of the field.</typeparam>
public abstract class Field<T> : Ring<T>, IField<T> where T : IEquatable<T>
{
    /// <inheritdoc/>
    public override bool IsCommutative => true;
    /// <inheritdoc/>
    public override bool IsIntegralDomain => true;

    /// <inheritdoc/>
    public virtual T Divide(T dividend, T divisor)
    {
        if (divisor.Equals(Zero))
        {
            throw new DivideByZeroException("Division by zero in field");
        }

        var inverse = MultiplicativeInverse(divisor);
        if (inverse == null)
        {
            throw new InvalidOperationException($"Element {divisor} has no multiplicative inverse");
        }

        return Multiply(dividend, inverse);
    }

    /// <inheritdoc/>
    public override T? MultiplicativeInverse(T element)
    {
        if (element.Equals(Zero))
        {
            return default;
        }

        // finite fields: search for the inverse
        if (Order.HasValue)
        {
            var one = One;
            if (one == null)
            {
                return default;
            }

            foreach (var candidate in Elements)
            {
                if (Multiply(element, candidate).Equals(one))
                {
                    return candidate;
                }
            }
        }
        return default;
    }
}

/// <summary>
/// The finite field F_p = Z/pZ for a prime p.
/// </summary>
public class FiniteField : Field<int>
{
    private readonly int _prime;

    /// <summary>
    /// Creates the prime field $\mathbb{F}_p = \mathbb{Z}/p\mathbb{Z}$. Throws <see cref="ArgumentException"/> if the modulus is not prime.
    /// </summary>
    public FiniteField(int prime)
    {
        if (!IsPrime(prime))
        {
            throw new ArgumentException("Modulus must be prime for a field");
        }

        _prime = prime;
    }

    /// <inheritdoc/>
    /// <summary>Two instances are equal if they have the same prime (polynomials over them then mix and compare equal).</summary>
    public override bool Equals(object? obj) => obj is FiniteField other && other.GetType() == GetType() && other._prime == _prime;

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(GetType(), _prime);

    public override IEnumerable<int> Elements => Enumerable.Range(0, _prime);
    /// <inheritdoc/>
    public override int? Order => _prime;
    /// <inheritdoc/>
    public override int Zero => 0;
    /// <inheritdoc/>
    public override int One => 1;

    /// <inheritdoc/>
    public override bool Contains(int element) => element >= 0 && element < _prime;

    /// <inheritdoc/>
    public override int Add(int left, int right) => (left + right) % _prime;

    /// <inheritdoc/>
    public override int Multiply(int left, int right) => (int)((long)left * right % _prime);

    /// <inheritdoc/>
    public override int AdditiveInverse(int element) => element == 0 ? 0 : _prime - element;

    /// <summary>
    /// The multiplicative inverse in F_p. <c>Field&lt;int&gt;</c> has no value for "no inverse",
    /// so 0, the only element without an inverse, gives 0.
    /// </summary>
    public override int MultiplicativeInverse(int element)
    {
        if (element == 0)
        {
            return 0;
        }

        // extended Euclidean algorithm
        var (gcd, x, _) = ExtendedGCD(element, _prime);
        if (gcd != 1)
        {
            return 0;
        }

        return ((x % _prime) + _prime) % _prime;
    }

    private static (int gcd, int x, int y) ExtendedGCD(int a, int b)
    {
        if (b == 0)
        {
            return (a, 1, 0);
        }

        var (gcd, x1, y1) = ExtendedGCD(b, a % b);
        var x = y1;
        var y = x1 - (a / b) * y1;

        return (gcd, x, y);
    }

    private static bool IsPrime(int n)
    {
        if (n < 2)
        {
            return false;
        }

        if (n == 2)
        {
            return true;
        }

        if (n % 2 == 0)
        {
            return false;
        }

        for (int i = 3; i * i <= n; i += 2)
        {
            if (n % i == 0)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// Returns the conventional name <c>F_p</c>.
    /// </summary>
    public override string ToString() => $"F_{_prime}";
}

#endregion

#region Vector spaces

/// <summary>
/// Interface of vector spaces over a field.
/// </summary>
/// <typeparam name="V">The vector type.</typeparam>
/// <typeparam name="F">The scalar type (field).</typeparam>
public interface IVectorSpace<V, F> : IAlgebraicStructure<V>
    where F : IEquatable<F>
{
    /// <summary>
    /// The underlying scalar field.
    /// </summary>
    IField<F> ScalarField { get; }

    /// <summary>
    /// Vector addition.
    /// </summary>
    V Add(V left, V right);

    /// <summary>
    /// Scalar multiplication.
    /// </summary>
    V ScalarMultiply(F scalar, V vector);

    /// <summary>
    /// The zero vector.
    /// </summary>
    V Zero { get; }

    /// <summary>
    /// The additive inverse of a vector.
    /// </summary>
    V AdditiveInverse(V vector);

    /// <summary>
    /// The dimension of the vector space (if it is finite).
    /// </summary>
    int? Dimension { get; }

    /// <summary>
    /// A basis of the vector space.
    /// </summary>
    IReadOnlyList<V>? Basis { get; }

    /// <summary>
    /// Tests whether vectors are linearly independent.
    /// </summary>
    bool AreLinearlyIndependent(IEnumerable<V> vectors);

    /// <summary>
    /// Computes a linear combination of vectors.
    /// </summary>
    V LinearCombination(IEnumerable<(F coefficient, V vector)> terms);
}

/// <summary>
/// Abstract base class of vector spaces.
/// </summary>
/// <typeparam name="V">The vector type.</typeparam>
/// <typeparam name="F">The scalar type.</typeparam>
public abstract class VectorSpace<V, F> : IVectorSpace<V, F>, ICoordinateSpace<V, F>
    where F : IEquatable<F>
{
    /// <inheritdoc/>
    public abstract IEnumerable<V> Elements { get; }
    /// <inheritdoc/>
    public abstract int? Order { get; }
    /// <inheritdoc/>
    public abstract IField<F> ScalarField { get; }
    /// <inheritdoc/>
    public abstract V Zero { get; }
    /// <inheritdoc/>
    public abstract int? Dimension { get; }
    /// <inheritdoc/>
    public abstract IReadOnlyList<V>? Basis { get; }

    /// <inheritdoc/>
    public abstract bool Contains(V element);
    /// <inheritdoc/>
    public abstract V Add(V left, V right);
    /// <inheritdoc/>
    public abstract V ScalarMultiply(F scalar, V vector);
    /// <inheritdoc/>
    public abstract V AdditiveInverse(V vector);

    /// <summary>
    /// Equality of vectors; vector types without value equality (for example arrays) override it.
    /// </summary>
    protected virtual bool VectorEquals(V left, V right) => EqualityComparer<V>.Default.Equals(left, right);

    /// <inheritdoc/>
    public virtual V LinearCombination(IEnumerable<(F coefficient, V vector)> terms)
    {
        var result = Zero;
        foreach (var (coefficient, vector) in terms)
        {
            var term = ScalarMultiply(coefficient, vector);
            result = Add(result, term);
        }
        return result;
    }

    /// <summary>
    /// The coordinates $(c_1, \dots, c_n)$ of $v = \sum_i c_i b_i$ with respect to <see cref="Basis"/>. The default
    /// implementation recognises the basis vectors and the zero vector and, over a finite field with $q^n \le 20000$, looks
    /// the vector up in a table of all linear combinations of the basis. Spaces with an explicit coordinate representation
    /// (such as <see cref="FiniteVectorSpace"/>) override it.
    /// </summary>
    /// <exception cref="NotSupportedException">No basis, or the coordinates cannot be determined without an override.</exception>
    /// <exception cref="ArgumentException"><paramref name="vector"/> is not in the span of the basis.</exception>
    public virtual IReadOnlyList<F> Coordinates(V vector)
    {
        var basis = Basis ?? throw new NotSupportedException("Coordinates need a finite basis.");
        int n = basis.Count;
        F[] Unit(int k)
        {
            var c = Enumerable.Repeat(ScalarField.Zero, n).ToArray();
            if (k >= 0)
            {
                c[k] = ScalarField.One!;
            }

            return c;
        }
        for (int k = 0; k < n; k++)
        {
            if (VectorEquals(basis[k], vector))
            {
                return Unit(k);
            }
        }

        if (VectorEquals(Zero, vector))
        {
            return Unit(-1);
        }

        if (ScalarField.Order is { } q && Math.Pow(q, n) <= 20000)
        {
            _coordinateTable ??= TabulateCoordinates(basis, ScalarField.Elements.ToList());
            foreach (var (v, c) in _coordinateTable)
            {
                if (VectorEquals(v, vector))
                {
                    return c;
                }
            }

            throw new ArgumentException("The vector is not in the span of the basis.", nameof(vector));
        }
        throw new NotSupportedException("Coordinates of a general vector need an override of Coordinates(V).");
    }

    private List<(V Vector, F[] Coordinates)>? _coordinateTable;

    private List<(V Vector, F[] Coordinates)> TabulateCoordinates(IReadOnlyList<V> basis, List<F> scalars)
    {
        int n = basis.Count;
        var table = new List<(V, F[])>();
        var digits = new int[n];
        while (true)
        {
            var coefficients = digits.Select(d => scalars[d]).ToArray();
            var v = Zero;
            for (int i = 0; i < n; i++)
            {
                v = Add(v, ScalarMultiply(coefficients[i], basis[i]));
            }

            table.Add((v, coefficients));
            int k = 0;
            while (k < n && ++digits[k] == scalars.Count) { digits[k] = 0; k++; }
            if (k == n)
            {
                return table;
            }
        }
    }

    /// <summary>
    /// Decides linear independence exactly: $v_1, \dots, v_k$ are independent iff the $k \times n$ matrix of their
    /// coordinates (see <see cref="Coordinates"/>) has rank $k$, computed by Gaussian elimination over the scalar field
    /// (<see cref="FieldLinearAlgebra.Rank{F}"/>). The empty family is independent; a family with more vectors than
    /// <see cref="Dimension"/> never is.
    /// </summary>
    public virtual bool AreLinearlyIndependent(IEnumerable<V> vectors)
    {
        var vectorList = vectors.ToList();
        if (vectorList.Count == 0)
        {
            return true;
        }

        if (Dimension is { } d && vectorList.Count > d)
        {
            Steps.Add($"{vectorList.Count} vectors in a space of dimension {d} are dependent", rule: "dimension bound");
            return false;
        }
        var rank = Rank(vectorList);
        Steps.Add(rank == vectorList.Count
            ? $"Rank {rank} equals the number of vectors: linearly independent"
            : $"Rank {rank} is smaller than {vectorList.Count}: linearly dependent", rule: "rank criterion");
        return rank == vectorList.Count;
    }

    /// <summary>The dimension of the span of <paramref name="vectors"/> (rank of their coordinate matrix).</summary>
    public virtual int Rank(IEnumerable<V> vectors)
    {
        var rows = vectors.Select(v => Coordinates(v)).ToList();
        return rows.Count == 0 ? 0 : FieldLinearAlgebra.Rank(ScalarField, rows);
    }

    /// <inheritdoc/>
    public virtual bool VerifyAxioms()
    {
        return VerifyVectorAdditionGroup() &&
               VerifyScalarMultiplicationRules();
    }

    /// <summary>
    /// Tests the abelian group axioms of $(V,+)$ on a small sample (at most the first 5 or 10 elements) and only for spaces of order at most 20; otherwise returns <c>true</c>.
    /// </summary>
    protected virtual bool VerifyVectorAdditionGroup()
    {
        // (V, +) must be an abelian group
        // only small spaces are checked
        if (Order.HasValue && Order.Value <= 20)
        {
            var elementList = Elements.Take(20).ToList();

            // associativity
            foreach (var a in elementList.Take(5))
            {
                foreach (var b in elementList.Take(5))
                {
                    foreach (var c in elementList.Take(5))
                    {
                        var left = Add(Add(a, b), c);
                        var right = Add(a, Add(b, c));
                        if (!VectorEquals(left, right))
                        {
                            return false;
                        }
                    }
                }
            }

            // commutativity
            foreach (var a in elementList.Take(10))
            {
                foreach (var b in elementList.Take(10))
                {
                    if (!VectorEquals(Add(a, b), Add(b, a)))
                    {
                        return false;
                    }
                }
            }

            // neutral element
            foreach (var v in elementList.Take(10))
            {
                if (!VectorEquals(Add(v, Zero), v) || !VectorEquals(Add(Zero, v), v))
                {
                    return false;
                }
            }

            // inverses
            foreach (var v in elementList.Take(10))
            {
                var inv = AdditiveInverse(v);
                if (!VectorEquals(Add(v, inv), Zero) || !VectorEquals(Add(inv, v), Zero))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Tests $1 \cdot v = v$, $(a+b)v = av + bv$ and $a(bv) = (ab)v$ on a small sample (at most 5 vectors and 3 scalars) and only for spaces of order at most 10; otherwise returns <c>true</c>.
    /// </summary>
    protected virtual bool VerifyScalarMultiplicationRules()
    {
        // check of the scalar multiplication on a sample
        if (Order.HasValue && Order.Value <= 10)
        {
            var vectors = Elements.Take(5).ToList();
            var scalars = ScalarField.Elements.Take(5).ToList();

            var one = ScalarField.One;
            if (one == null)
            {
                return false;
            }

            // 1 * v = v
            foreach (var v in vectors)
            {
                if (!VectorEquals(ScalarMultiply(one, v), v))
                {
                    return false;
                }
            }

            // distributivity and associativity on a sample
            foreach (var a in scalars.Take(3))
            {
                foreach (var b in scalars.Take(3))
                {
                    foreach (var v in vectors.Take(3))
                    {
                        // (a + b) * v = a * v + b * v
                        var left = ScalarMultiply(ScalarField.Add(a, b), v);
                        var right = Add(ScalarMultiply(a, v), ScalarMultiply(b, v));
                        if (!VectorEquals(left, right))
                        {
                            return false;
                        }

                        // a * (b * v) = (a * b) * v
                        var left2 = ScalarMultiply(a, ScalarMultiply(b, v));
                        var right2 = ScalarMultiply(ScalarField.Multiply(a, b), v);
                        if (!VectorEquals(left2, right2))
                        {
                            return false;
                        }
                    }
                }
            }
        }

        return true;
    }
}

/// <summary>
/// An immutable vector of residues $(a_0, \dots, a_{n-1})$ with value equality, the element type of
/// <see cref="FiniteVectorSpace"/> and <see cref="FreeResidueModule"/>. It converts implicitly from and to <c>int[]</c>
/// and supports collection expressions (<c>FiniteVector v = [1, 2];</c>).
/// </summary>
[System.Runtime.CompilerServices.CollectionBuilder(typeof(FiniteVector), nameof(Create))]
public sealed class FiniteVector : IEquatable<FiniteVector>, IReadOnlyList<int>
{
    private readonly int[] _entries;

    /// <summary>Creates the vector with the given entries (copied).</summary>
    public FiniteVector(params ReadOnlySpan<int> entries) => _entries = entries.ToArray();

    /// <summary>Collection-expression factory.</summary>
    public static FiniteVector Create(ReadOnlySpan<int> entries) => new(entries);

    /// <summary>Entry $a_i$.</summary>
    public int this[int index] => _entries[index];
    /// <summary>The number of entries $n$.</summary>
    public int Count => _entries.Length;
    /// <summary>The number of entries $n$ (alias of <see cref="Count"/>, as for arrays).</summary>
    public int Length => _entries.Length;

    /// <summary>A copy of the entries.</summary>
    public int[] ToArray() => (int[])_entries.Clone();

    /// <summary>Wraps an array (copied).</summary>
    public static implicit operator FiniteVector(int[] entries) => new(entries);
    /// <summary>A copy of the entries as an array.</summary>
    public static implicit operator int[](FiniteVector vector) => vector.ToArray();

    /// <inheritdoc/>
    public bool Equals(FiniteVector? other) => other is not null && _entries.AsSpan().SequenceEqual(other._entries);
    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as FiniteVector);
    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var h = new HashCode();
        foreach (var e in _entries)
        {
            h.Add(e);
        }

        return h.ToHashCode();
    }
    /// <summary>Value equality.</summary>
    public static bool operator ==(FiniteVector? left, FiniteVector? right) => left?.Equals(right) ?? right is null;
    /// <summary>Value inequality.</summary>
    public static bool operator !=(FiniteVector? left, FiniteVector? right) => !(left == right);

    /// <inheritdoc/>
    public IEnumerator<int> GetEnumerator() => ((IEnumerable<int>)_entries).GetEnumerator();
    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Text such as <c>(1, 2, 0)</c>.</summary>
    public override string ToString() => $"({string.Join(", ", _entries)})";
}

/// <summary>
/// The $n$-dimensional coordinate space $\mathbb{F}_p^n$ over a prime field, with vectors as <see cref="FiniteVector"/>
/// (value equality, so the space works with <see cref="LinearMap{TVector, TScalar}"/>, <see cref="TensorProduct{TVector, TScalar}"/>
/// and the other constructions that need <see cref="IEquatable{T}"/> vectors). It has $p^n$ elements.
/// </summary>
public class FiniteVectorSpace : VectorSpace<FiniteVector, int>, IAlgebraicStructure<FiniteVector>
{
    private readonly FiniteField _field;
    private readonly int _dimension;
    private readonly List<FiniteVector> _basis;

    /// <summary>
    /// Creates the vector space $\mathbb{F}_p^n$ with the standard basis $e_1, \dots, e_n$.
    /// </summary>
    public FiniteVectorSpace(FiniteField field, int dimension)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dimension);
        _field = field;
        _dimension = dimension;
        _basis = GenerateStandardBasis();
    }

    /// <summary>All $p^n$ vectors; the first coordinate varies fastest.</summary>
    public override IEnumerable<FiniteVector> Elements => GenerateAllVectors();

    /// <summary>The exact number of elements $p^n$ (never overflows).</summary>
    public System.Numerics.BigInteger Cardinality => System.Numerics.BigInteger.Pow(_field.Order!.Value, _dimension);

    /// <summary>The order $p^n$ if it fits into an <c>int</c>, otherwise <c>null</c> (use <see cref="Cardinality"/>; the space is still finite).</summary>
    public override int? Order => Cardinality <= int.MaxValue ? (int)Cardinality : null;

    /// <summary>Always <c>true</c>: $\mathbb{F}_p^n$ is finite even when <see cref="Order"/> does not fit into an <c>int</c>.</summary>
    public bool IsFinite => true;

    /// <inheritdoc/>
    public override IField<int> ScalarField => _field;
    /// <inheritdoc/>
    public override FiniteVector Zero => new int[_dimension];
    /// <inheritdoc/>
    public override int? Dimension => _dimension;
    /// <inheritdoc/>
    public override IReadOnlyList<FiniteVector> Basis => _basis;

    /// <summary>The coordinates in the standard basis are the entries themselves.</summary>
    public override IReadOnlyList<int> Coordinates(FiniteVector vector)
    {
        if (!Contains(vector))
        {
            throw new ArgumentException($"{vector} is not in {this}.", nameof(vector));
        }

        return vector.ToArray();
    }

    /// <inheritdoc/>
    public override bool Contains(FiniteVector element)
    {
        return element.Length == _dimension &&
               element.All(x => _field.Contains(x));
    }

    /// <inheritdoc/>
    public override FiniteVector Add(FiniteVector left, FiniteVector right)
    {
        if (left.Length != _dimension || right.Length != _dimension)
        {
            throw new ArgumentException("Vector dimensions must match");
        }

        var result = new int[_dimension];
        for (int i = 0; i < _dimension; i++)
        {
            result[i] = _field.Add(left[i], right[i]);
        }

        return result;
    }

    /// <inheritdoc/>
    public override FiniteVector ScalarMultiply(int scalar, FiniteVector vector)
    {
        if (vector.Length != _dimension)
        {
            throw new ArgumentException("Vector dimension must match");
        }

        var result = new int[_dimension];
        for (int i = 0; i < _dimension; i++)
        {
            result[i] = _field.Multiply(scalar, vector[i]);
        }

        return result;
    }

    /// <inheritdoc/>
    public override FiniteVector AdditiveInverse(FiniteVector vector)
    {
        if (vector.Length != _dimension)
        {
            throw new ArgumentException("Vector dimension must match");
        }

        var result = new int[_dimension];
        for (int i = 0; i < _dimension; i++)
        {
            result[i] = _field.AdditiveInverse(vector[i]);
        }

        return result;
    }

    private List<FiniteVector> GenerateStandardBasis()
    {
        var basis = new List<FiniteVector>();
        for (int i = 0; i < _dimension; i++)
        {
            var basisVector = new int[_dimension];
            basisVector[i] = _field.One;
            basis.Add(basisVector);
        }
        return basis;
    }

    private IEnumerable<FiniteVector> GenerateAllVectors()
    {
        var p = _field.Order!.Value;
        var digits = new int[_dimension];
        while (true)
        {
            yield return digits;   // copied into a new FiniteVector
            int k = 0;
            while (k < _dimension && ++digits[k] == p) { digits[k] = 0; k++; }
            if (k == _dimension)
            {
                yield break;
            }
        }
    }

    /// <summary>
    /// Returns the conventional name <c>F_p^n</c>.
    /// </summary>
    public override string ToString() => $"F_{_field.Order}^{_dimension}";
}

#endregion

#region Modules

/// <summary>
/// Interface of modules over a ring.
/// A module generalises a vector space: the scalars come from a ring instead of a field.
/// </summary>
/// <typeparam name="M">The module type.</typeparam>
/// <typeparam name="R">The ring type.</typeparam>
public interface IModule<M, R> : IAlgebraicStructure<M>
    where M : IEquatable<M>
    where R : IEquatable<R>
{
    /// <summary>
    /// The underlying scalar ring.
    /// </summary>
    IRing<R> ScalarRing { get; }

    /// <summary>
    /// Addition in the module.
    /// </summary>
    M Add(M left, M right);

    /// <summary>
    /// Scalar multiplication.
    /// </summary>
    M ScalarMultiply(R scalar, M element);

    /// <summary>
    /// The neutral element (zero).
    /// </summary>
    M Zero { get; }

    /// <summary>
    /// The additive inverse of an element.
    /// </summary>
    M AdditiveInverse(M element);
}

/// <summary>
/// Abstract base class for modules $M$ over a ring $R$: an abelian group $(M, +)$ with a scalar multiplication
/// $R \times M \to M$ satisfying $r(a + b) = ra + rb$, $(r + s)a = ra + sa$, $(rs)a = r(sa)$ and, for a ring with unity,
/// $1a = a$.
/// </summary>
/// <typeparam name="M">Element type of the module.</typeparam>
/// <typeparam name="R">Element type of the scalar ring.</typeparam>
public abstract class Module<M, R> : IModule<M, R>
    where M : IEquatable<M>
    where R : IEquatable<R>
{
    /// <summary>The number of module elements tested by <see cref="VerifyAxioms"/> (all elements of smaller modules).</summary>
    protected virtual int AxiomSampleSize => 12;

    /// <summary>The number of ring elements tested by <see cref="VerifyAxioms"/> (all elements of smaller rings).</summary>
    protected virtual int ScalarSampleSize => 12;

    /// <inheritdoc/>
    public abstract IEnumerable<M> Elements { get; }
    /// <inheritdoc/>
    public abstract int? Order { get; }
    /// <inheritdoc/>
    public abstract IRing<R> ScalarRing { get; }
    /// <inheritdoc/>
    public abstract M Zero { get; }

    /// <inheritdoc/>
    public abstract bool Contains(M element);
    /// <inheritdoc/>
    public abstract M Add(M left, M right);
    /// <inheritdoc/>
    public abstract M ScalarMultiply(R scalar, M element);
    /// <inheritdoc/>
    public abstract M AdditiveInverse(M element);

    /// <summary>
    /// Checks the module axioms on the first <see cref="AxiomSampleSize"/> elements and the first
    /// <see cref="ScalarSampleSize"/> scalars (exhaustive for a module and a ring of at most that size; larger or infinite
    /// carriers are sampled through their enumeration). Returns <c>false</c> at the first violated axiom.
    /// </summary>
    public virtual bool VerifyAxioms()
    {
        return VerifyAdditiveGroup() && VerifyScalarMultiplicationRules();
    }

    /// <summary>The test sample of module elements (always contains $0$).</summary>
    protected virtual List<M> SampleElements()
    {
        var sample = Elements.Take(AxiomSampleSize).ToList();
        if (!sample.Contains(Zero))
        {
            sample.Add(Zero);
        }

        return sample;
    }

    /// <summary>The test sample of scalars.</summary>
    protected virtual List<R> SampleScalars() => ScalarRing.Elements.Take(ScalarSampleSize).ToList();

    /// <summary>
    /// Tests that $(M, +)$ is an abelian group on the sample: closure, $(a+b)+c = a+(b+c)$, $a + b = b + a$,
    /// $a + 0 = a$ and $a + (-a) = 0$.
    /// </summary>
    protected virtual bool VerifyAdditiveGroup()
    {
        var sample = SampleElements();
        foreach (var a in sample)
        {
            if (!Add(a, Zero).Equals(a) || !Add(a, AdditiveInverse(a)).Equals(Zero))
            {
                return Fail($"0 or -a fails for a = {a}");
            }

            foreach (var b in sample)
            {
                var ab = Add(a, b);
                if (!Contains(ab))
                {
                    return Fail($"{a} + {b} is not in the module");
                }

                if (!ab.Equals(Add(b, a)))
                {
                    return Fail($"{a} + {b} != {b} + {a}");
                }

                foreach (var c in sample)
                {
                    if (!Add(ab, c).Equals(Add(a, Add(b, c))))
                    {
                        return Fail($"associativity fails for {a}, {b}, {c}");
                    }
                }
            }
        }
        Steps.Add($"(M, +) is an abelian group on {sample.Count} sample elements", rule: "module axioms");
        return true;
    }

    /// <summary>
    /// Tests $r(a+b) = ra + rb$, $(r+s)a = ra + sa$, $(rs)a = r(sa)$ and $1a = a$ (if the ring has a unity) on the sample.
    /// </summary>
    protected virtual bool VerifyScalarMultiplicationRules()
    {
        var elements = SampleElements();
        var scalars = SampleScalars();
        var one = ScalarRing.HasUnity ? ScalarRing.One : default;
        foreach (var a in elements)
        {
            if (one is not null && !ScalarMultiply(one, a).Equals(a))
            {
                return Fail($"1·{a} != {a}");
            }

            foreach (var r in scalars)
            {
                var ra = ScalarMultiply(r, a);
                if (!Contains(ra))
                {
                    return Fail($"{r}·{a} is not in the module");
                }

                foreach (var b in elements)
                {
                    if (!ScalarMultiply(r, Add(a, b)).Equals(Add(ra, ScalarMultiply(r, b))))
                    {
                        return Fail($"r(a + b) != ra + rb for r = {r}, a = {a}, b = {b}");
                    }
                }

                foreach (var s in scalars)
                {
                    if (!ScalarMultiply(ScalarRing.Add(r, s), a).Equals(Add(ra, ScalarMultiply(s, a))))
                    {
                        return Fail($"(r + s)a != ra + sa for r = {r}, s = {s}, a = {a}");
                    }

                    if (!ScalarMultiply(ScalarRing.Multiply(r, s), a).Equals(ScalarMultiply(r, ScalarMultiply(s, a))))
                    {
                        return Fail($"(rs)a != r(sa) for r = {r}, s = {s}, a = {a}");
                    }
                }
            }
        }
        Steps.Add($"Scalar multiplication satisfies the module axioms on {elements.Count} elements and {scalars.Count} scalars", rule: "module axioms");
        return true;
    }

    private static bool Fail(string reason)
    {
        Steps.Add($"Module axiom violated: {reason}", rule: "module axioms");
        return false;
    }
}

/// <summary>
/// The free module $(\mathbb{Z}/n\mathbb{Z})^k$ over the residue ring $\mathbb{Z}/n\mathbb{Z}$ (componentwise addition and
/// scalar multiplication modulo $n$). For prime $n$ this is the vector space $\mathbb{F}_n^k$; for composite $n$ it is a module
/// that is not a vector space (e.g. $2 \cdot (3) = (0)$ over $\mathbb{Z}/6\mathbb{Z}$: a non-zero scalar annihilates a
/// non-zero element).
/// </summary>
public sealed class FreeResidueModule : Module<FiniteVector, int>
{
    private readonly IntegerModuloRing _ring;
    private readonly int _modulus;

    /// <summary>Creates $(\mathbb{Z}/n\mathbb{Z})^k$.</summary>
    public FreeResidueModule(int modulus, int rank)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(rank);
        _ring = new IntegerModuloRing(modulus);
        _modulus = modulus;
        Rank = rank;
    }

    /// <summary>The rank $k$ (number of components).</summary>
    public int Rank { get; }

    /// <summary>All $n^k$ elements; the first component varies fastest.</summary>
    public override IEnumerable<FiniteVector> Elements
    {
        get
        {
            var digits = new int[Rank];
            while (true)
            {
                yield return digits;
                int k = 0;
                while (k < Rank && ++digits[k] == _modulus) { digits[k] = 0; k++; }
                if (k == Rank)
                {
                    yield break;
                }
            }
        }
    }

    /// <summary>$n^k$ if it fits into an <c>int</c>, otherwise <c>null</c>.</summary>
    public override int? Order
    {
        get
        {
            var order = System.Numerics.BigInteger.Pow(_modulus, Rank);
            return order <= int.MaxValue ? (int)order : null;
        }
    }

    /// <inheritdoc/>
    public override IRing<int> ScalarRing => _ring;
    /// <inheritdoc/>
    public override FiniteVector Zero => new int[Rank];
    /// <inheritdoc/>
    public override bool Contains(FiniteVector element) => element.Length == Rank && element.All(_ring.Contains);
    /// <inheritdoc/>
    public override FiniteVector Add(FiniteVector left, FiniteVector right)
        => Enumerable.Range(0, Rank).Select(i => _ring.Add(left[i], right[i])).ToArray();
    /// <inheritdoc/>
    public override FiniteVector ScalarMultiply(int scalar, FiniteVector element)
        => element.Select(x => _ring.Multiply(scalar, x)).ToArray();
    /// <inheritdoc/>
    public override FiniteVector AdditiveInverse(FiniteVector element) => element.Select(_ring.AdditiveInverse).ToArray();

    /// <summary>The annihilator $\{r \in R : r m = 0\}$ of an element $m$.</summary>
    public IReadOnlyList<int> Annihilator(FiniteVector element)
        => [.. _ring.Elements.Where(r => ScalarMultiply(r, element).Equals(Zero))];

    /// <summary>Text such as <c>(Z/6Z)^2</c>.</summary>
    public override string ToString() => $"(Z/{_modulus}Z)^{Rank}";
}

#endregion

/// <summary>
/// Factory for the standard algebraic structures.
/// </summary>
public static class AlgebraicStructureFactory
{
    /// <summary>
    /// Creates the cyclic group Z_n.
    /// </summary>
    public static CyclicGroup CreateCyclicGroup(int n) => new(n);

    /// <summary>
    /// Creates the dihedral group D_n.
    /// </summary>
    public static DihedralGroup CreateDihedralGroup(int n) => new(n);

    /// <summary>
    /// Creates the ring Z/nZ.
    /// </summary>
    public static IntegerModuloRing CreateIntegerModuloRing(int n) => new(n);

    /// <summary>
    /// Creates the finite field F_p for a prime p.
    /// </summary>
    public static FiniteField CreateFiniteField(int p) => new(p);

    /// <summary>
    /// Creates the n-dimensional vector space over F_p.
    /// </summary>
    public static FiniteVectorSpace CreateFiniteVectorSpace(int p, int dimension) =>
        new(CreateFiniteField(p), dimension);
}

/// <summary>Facts about a runtime ring shared by <see cref="Ring{T}"/> and <see cref="PolynomialRing{T}"/>.</summary>
internal static class RingFacts
{
    /// <summary>The least $k \ge 1$ with $k \cdot 1 = 0$ for finite rings, $0$ for infinite rings (assumed characteristic $0$, as $\mathbb{Q}$).</summary>
    public static int Characteristic<T>(IRing<T> ring) where T : IEquatable<T>
    {
        if (ring.Order is null || ring.One is not { } one)
        {
            return 0;
        }

        var sum = one;
        int k = 1;
        while (!sum.Equals(ring.Zero)) { sum = ring.Add(sum, one); k++; }
        return k;
    }

    /// <summary>The inverse of the unit <paramref name="c"/>; false for zero and non-units.</summary>
    public static bool TryInverse<T>(IRing<T> ring, T c, out T inverse) where T : IEquatable<T>
    {
        inverse = ring.One!;
        if (c.Equals(ring.Zero))
        {
            return false;
        }

        if (c.Equals(ring.One!))
        {
            return true;
        }

        var inv = ring.MultiplicativeInverse(c);
        if (inv is null || !ring.Multiply(c, inv).Equals(ring.One!))
        {
            return false;
        }

        inverse = inv;
        return true;
    }
}
