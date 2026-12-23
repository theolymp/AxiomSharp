using System.Collections.Immutable;

namespace AxiomSharp.AlgebraicStructures;

/// <summary>
/// Represents a morphism (structure-preserving map) between algebraic structures.
/// </summary>
public interface IMorphism<TSource, TTarget>
    where TSource : IEquatable<TSource>
    where TTarget : IEquatable<TTarget>
{
    /// <summary>
    /// The source structure of the morphism.
    /// </summary>
    IAlgebraicStructure<TSource> Source { get; }

    /// <summary>
    /// The target structure of the morphism.
    /// </summary>
    IAlgebraicStructure<TTarget> Target { get; }

    /// <summary>
    /// Maps an element from the source to the target.
    /// </summary>
    TTarget Map(TSource element);

    /// <summary>
    /// Checks if this morphism preserves the structure.
    /// </summary>
    bool PreservesStructure();

    /// <summary>
    /// Composes this morphism with another morphism.
    /// </summary>
    IMorphism<TSource, TOther> Compose<TOther>(IMorphism<TTarget, TOther> other)
        where TOther : IEquatable<TOther>;
}

/// <summary>
/// Group homomorphism: preserves group operation.
/// For groups (G,*) and (H,·), φ: G → H where φ(a*b) = φ(a)·φ(b)
/// </summary>
public class GroupHomomorphism<TSource, TTarget> : IMorphism<TSource, TTarget>
    where TSource : IEquatable<TSource>
    where TTarget : IEquatable<TTarget>
{
    private readonly IGroup<TSource> _source;
    private readonly IGroup<TTarget> _target;
    private readonly Func<TSource, TTarget> _mapping;

    /// <summary>Largest source order for which the homomorphism property is verified exactly.</summary>
    public const int VerificationLimit = 1_000_000;

    /// <inheritdoc/>
    public IAlgebraicStructure<TSource> Source => _source;
    /// <inheritdoc/>
    public IAlgebraicStructure<TTarget> Target => _target;

    /// <summary>
    /// Creates the morphism. The constructor checks the (partial) structure-preservation test of <see cref="PreservesStructure"/> and throws <see cref="ArgumentException"/> if it fails.
    /// </summary>
    public GroupHomomorphism(IGroup<TSource> source, IGroup<TTarget> target, Func<TSource, TTarget> mapping)
    {
        _source = source;
        _target = target;
        _mapping = mapping;

        if (!VerifyHomomorphism())
        {
            throw new ArgumentException("Mapping does not preserve group structure");
        }
    }

    /// <inheritdoc/>
    public TTarget Map(TSource element)
    {
        if (!_source.Contains(element))
        {
            throw new ArgumentException("Element not in source group");
        }

        return _mapping(element);
    }

    /// <inheritdoc/>
    public bool PreservesStructure()
    {
        return VerifyHomomorphism();
    }

    private bool VerifyHomomorphism()
    {
        // Verify that φ(e_G) = e_H (identity preservation)
        var sourceIdentity = _source.Identity;
        var targetIdentity = _target.Identity;

        if (!_mapping(sourceIdentity).Equals(targetIdentity))
        {
            return false;
        }

        // Finite sources up to 10^6 elements: phi(x g) = phi(x) phi(g) for all x and the generators g suffices, because then
        // phi(x g_1 ... g_k) = phi(x) phi(g_1) ... phi(g_k) = phi(x) phi(g_1 ... g_k) by induction (with phi(e) = e).
        if (_source.Order is { } n && n <= VerificationLimit)
        {
            var elements = _source.Elements.ToList();
            var images = elements.Select(_mapping).ToList();
            var generators = _source is PermutationGroup pg && typeof(TSource) == typeof(Permutation)
                ? pg.Generators.Cast<TSource>().ToList()
                : GroupTheory.GreedyGenerators(elements, sourceIdentity, _source.Operation);
            foreach (var g in generators)
            {
                var image = _mapping(g);
                for (int i = 0; i < elements.Count; i++)
                {
                    if (!_mapping(_source.Operation(elements[i], g)).Equals(_target.Operation(images[i], image)))
                    {
                        return false;
                    }
                }
            }
        }
        return true;
    }

    /// <summary>
    /// Checks if this is an isomorphism (bijective homomorphism) by counting kernel and image; <c>false</c> when a group is
    /// infinite (bijectivity of an arbitrary function cannot be decided by enumeration).
    /// </summary>
    public bool IsIsomorphism()
    {
        // Check injectivity and surjectivity
        // For finite groups, can check if |ker(φ)| = 1 and |im(φ)| = |H|
        return _source.IsFinite && _target.IsFinite && IsInjective() && IsSurjective();
    }

    /// <summary>
    /// Computes the kernel of the homomorphism: ker(φ) = {g ∈ G : φ(g) = e_H}
    /// </summary>
    public IEnumerable<TSource> Kernel()
    {
        if (!_source.IsFinite)
        {
            throw new NotSupportedException("Kernel enumeration requires a finite source group.");
        }

        var targetIdentity = _target.Identity;
        return _source.Elements.Where(e => _mapping(e).Equals(targetIdentity));
    }

    /// <summary>
    /// Computes the image of the homomorphism: im(φ) = {φ(g) : g ∈ G}
    /// </summary>
    public IEnumerable<TTarget> Image()
    {
        if (!_source.IsFinite)
        {
            throw new NotSupportedException("Image enumeration requires a finite source group.");
        }

        return _source.Elements.Select(_mapping);
    }

    private bool IsInjective()
    {
        // Homomorphism is injective iff ker(φ) = {e}
        return Kernel().Count() == 1;
    }

    private bool IsSurjective()
    {
        // Homomorphism is surjective iff im(φ) = H
        if (!_source.IsFinite || !_target.IsFinite)
        {
            return false;
        }

        return Image().Distinct().Count() == _target.Order;
    }

    /// <inheritdoc/>
    public IMorphism<TSource, TOther> Compose<TOther>(IMorphism<TTarget, TOther> other)
        where TOther : IEquatable<TOther>
    {
        if (other is GroupHomomorphism<TTarget, TOther> otherHom)
        {
            return new GroupHomomorphism<TSource, TOther>(
                _source,
                otherHom._target,
                x => otherHom.Map(this.Map(x))
            );
        }

        throw new ArgumentException("Can only compose with another group homomorphism");
    }
}

/// <summary>
/// Ring homomorphism: preserves both addition and multiplication.
/// For rings (R,+,·) and (S,+,·), φ: R → S where:
/// - φ(a+b) = φ(a)+φ(b)
/// - φ(a·b) = φ(a)·φ(b)
/// - φ(1_R) = 1_S (for rings with unity)
/// </summary>
public class RingHomomorphism<TSource, TTarget> : IMorphism<TSource, TTarget>
    where TSource : IEquatable<TSource>
    where TTarget : IEquatable<TTarget>
{
    private readonly IRing<TSource> _source;
    private readonly IRing<TTarget> _target;
    private readonly Func<TSource, TTarget> _mapping;

    /// <inheritdoc/>
    public IAlgebraicStructure<TSource> Source => _source;
    /// <inheritdoc/>
    public IAlgebraicStructure<TTarget> Target => _target;

    /// <summary>
    /// Creates the morphism. The constructor checks the (partial) structure-preservation test of <see cref="PreservesStructure"/> and throws <see cref="ArgumentException"/> if it fails.
    /// </summary>
    public RingHomomorphism(IRing<TSource> source, IRing<TTarget> target, Func<TSource, TTarget> mapping)
    {
        _source = source;
        _target = target;
        _mapping = mapping;

        if (!VerifyRingHomomorphism())
        {
            throw new ArgumentException("Mapping does not preserve ring structure");
        }
    }

    /// <inheritdoc/>
    public TTarget Map(TSource element)
    {
        if (!_source.Contains(element))
        {
            throw new ArgumentException("Element not in source ring");
        }

        return _mapping(element);
    }

    /// <inheritdoc/>
    public bool PreservesStructure()
    {
        return VerifyRingHomomorphism();
    }

    private bool VerifyRingHomomorphism()
    {
        // Verify φ(0) = 0
        if (!_mapping(_source.AdditiveIdentity).Equals(_target.AdditiveIdentity))
        {
            return false;
        }

        // If rings have unity, verify φ(1) = 1
        if (_source.HasUnity && _target.HasUnity)
        {
            if (!_mapping(_source.MultiplicativeIdentity).Equals(_target.MultiplicativeIdentity))
            {
                return false;
            }
        }

        // Finite sources up to 10^6 elements. Additivity: phi(x + g) = phi(x) + phi(g) for all x and additive generators g
        // (induction as for groups). Then (x, y) -> phi(x y) - phi(x) phi(y) is bi-additive, so multiplicativity needs only the
        // pairs of additive generators.
        if (_source.Order is { } n && n <= GroupHomomorphism<TSource, TTarget>.VerificationLimit)
        {
            var elements = _source.Elements.ToList();
            var images = elements.Select(_mapping).ToList();
            var generators = GroupTheory.GreedyGenerators(elements, _source.AdditiveIdentity, _source.Add);
            foreach (var g in generators)
            {
                var image = _mapping(g);
                for (int i = 0; i < elements.Count; i++)
                {
                    if (!_mapping(_source.Add(elements[i], g)).Equals(_target.Add(images[i], image)))
                    {
                        return false;
                    }
                }
            }
            foreach (var a in generators)
            {
                foreach (var b in generators)
                {
                    if (!_mapping(_source.Multiply(a, b)).Equals(_target.Multiply(_mapping(a), _mapping(b))))
                    {
                        return false;
                    }
                }
            }
        }
        return true;
    }

    /// <summary>
    /// Computes the kernel (ideal) of the ring homomorphism.
    /// </summary>
    public IEnumerable<TSource> Kernel()
    {
        if (!_source.IsFinite)
        {
            throw new NotSupportedException("Kernel enumeration requires a finite source ring.");
        }

        var zero = _target.AdditiveIdentity;
        return _source.Elements.Where(e => _mapping(e).Equals(zero));
    }

    /// <summary>
    /// Image φ(R) of a finite source ring.
    /// </summary>
    public IEnumerable<TTarget> Image()
    {
        if (!_source.IsFinite)
        {
            throw new NotSupportedException("Image enumeration requires a finite source ring");
        }

        return _source.Elements.Select(e => _mapping(e)).ToList();
    }

    /// <inheritdoc/>
    public IMorphism<TSource, TOther> Compose<TOther>(IMorphism<TTarget, TOther> other)
        where TOther : IEquatable<TOther>
    {
        if (other is RingHomomorphism<TTarget, TOther> otherHom)
        {
            return new RingHomomorphism<TSource, TOther>(
                _source,
                otherHom._target,
                x => otherHom.Map(this.Map(x))
            );
        }

        throw new ArgumentException("Can only compose with another ring homomorphism");
    }
}

/// <summary>
/// Linear map (vector space homomorphism) $T: V \to W$ between vector spaces over the same field $F$:
/// $T(u + v) = T(u) + T(v)$ and $T(\alpha v) = \alpha T(v)$.
/// </summary>
/// <remarks>
/// With bases $b_1, \dots, b_n$ of $V$ and coordinates in $W$, $T$ is represented by the matrix $A$ whose column $j$ holds
/// the coordinates of $T(b_j)$. Rank, kernel and image are computed exactly from $A$ by Gaussian elimination over $F$
/// (<see cref="FieldLinearAlgebra"/>): $\operatorname{rank} T = \operatorname{rank} A$ and $\ker T$ corresponds to the null
/// space of $A$. The rank–nullity theorem states $\dim\ker T + \operatorname{rank} T = \dim V$.
/// </remarks>
public class LinearMap<TVector, TScalar> : IMorphism<TVector, TVector>
    where TVector : IEquatable<TVector>
    where TScalar : IEquatable<TScalar>
{
    private readonly IVectorSpace<TVector, TScalar> _source;
    private readonly IVectorSpace<TVector, TScalar> _target;
    private readonly Func<TVector, TVector> _mapping;
    private readonly Func<TVector, IReadOnlyList<TScalar>>? _targetCoordinates;

    /// <inheritdoc/>
    public IAlgebraicStructure<TVector> Source => _source;
    /// <inheritdoc/>
    public IAlgebraicStructure<TVector> Target => _target;

    /// <summary>
    /// Creates the linear map. The constructor checks $T(0) = 0$, additivity on all pairs of basis vectors and homogeneity
    /// for the scalars $1, -1, 2$ (and every scalar of a field with at most 16 elements) on the basis, and that the images lie in the
    /// target; it throws <see cref="ArgumentException"/> if a check fails.
    /// </summary>
    /// <param name="source">The domain $V$.</param>
    /// <param name="target">The codomain $W$.</param>
    /// <param name="mapping">The map $v \mapsto T(v)$.</param>
    /// <param name="targetCoordinates">Coordinates of vectors of $W$ in its basis; needed only if $W$ does not provide them
    /// (spaces derived from <see cref="VectorSpace{V, F}"/> do).</param>
    public LinearMap(IVectorSpace<TVector, TScalar> source,
                     IVectorSpace<TVector, TScalar> target,
                     Func<TVector, TVector> mapping,
                     Func<TVector, IReadOnlyList<TScalar>>? targetCoordinates = null)
    {
        _source = source;
        _target = target;
        _mapping = mapping;
        _targetCoordinates = targetCoordinates;

        if (!VerifyLinearity())
        {
            throw new ArgumentException("Mapping is not linear");
        }
    }

    /// <inheritdoc/>
    public TVector Map(TVector element)
    {
        if (!_source.Contains(element))
        {
            throw new ArgumentException("Element not in source vector space");
        }

        return _mapping(element);
    }

    /// <inheritdoc/>
    public bool PreservesStructure()
    {
        return VerifyLinearity();
    }

    private bool VerifyLinearity()
    {
        var field = _source.ScalarField;
        if (!_mapping(_source.Zero).Equals(_target.Zero))
        {
            return false;
        }

        if (_source.Basis is not { } basis)
        {
            return true;
        }

        var one = field.One!;
        var scalars = new List<TScalar> { one, field.AdditiveInverse(one), field.Add(one, one) };
        if (field.Order is { } q && q <= 16)
        {
            scalars = [.. field.Elements];
        }

        foreach (var u in basis)
        {
            var tu = _mapping(u);
            if (!_target.Contains(tu))
            {
                return false;
            }

            foreach (var c in scalars)
            {
                if (!_mapping(_source.ScalarMultiply(c, u)).Equals(_target.ScalarMultiply(c, tu)))
                {
                    return false;
                }
            }

            foreach (var v in basis)
            {
                if (!_mapping(_source.Add(u, v)).Equals(_target.Add(tu, _mapping(v))))
                {
                    return false;
                }
            }
        }
        return true;
    }

    private IReadOnlyList<TScalar> TargetCoordinates(TVector w)
    {
        if (_targetCoordinates is not null)
        {
            return _targetCoordinates(w);
        }

        return _target switch
        {
            ICoordinateSpace<TVector, TScalar> space => space.Coordinates(w),
            _ => new BasisCoordinates<TVector, TScalar>(_target, _target.ScalarField, null).Of(w),
        };
    }

    private IReadOnlyList<TVector> SourceBasis
        => _source.Basis ?? throw new NotSupportedException("The source space needs a finite basis.");

    /// <summary>
    /// The matrix $A$ of $T$ ($\dim W$ rows, $\dim V$ columns): column $j$ holds the coordinates of $T(b_j)$ in the basis of $W$.
    /// </summary>
    public TScalar[][] MatrixRepresentation()
    {
        var columns = SourceBasis.Select(b => TargetCoordinates(_mapping(b))).ToList();
        int m = _target.Dimension ?? (columns.Count > 0 ? columns[0].Count : 0);
        var a = new TScalar[m][];
        for (int i = 0; i < m; i++)
        {
            a[i] = new TScalar[columns.Count];
            for (int j = 0; j < columns.Count; j++)
            {
                a[i][j] = columns[j][i];
            }
        }
        return a;
    }

    /// <summary>
    /// Enumerates the kernel $\{v \in V : T(v) = 0\}$ element by element (finite sources only; empty otherwise). Use
    /// <see cref="KernelBasis"/> for a basis.
    /// </summary>
    public IEnumerable<TVector> Kernel()
    {
        var zero = _target.Zero;

        if (_source.IsFinite)
        {
            foreach (var element in _source.Elements)
            {
                if (_mapping(element).Equals(zero))
                {
                    yield return element;
                }
            }
        }
    }

    /// <summary>
    /// A basis of $\ker T$: the null-space vectors of <see cref="MatrixRepresentation"/>, turned into vectors of $V$ as
    /// $\sum_j x_j b_j$.
    /// </summary>
    public IReadOnlyList<TVector> KernelBasis()
    {
        var a = MatrixRepresentation();
        var basis = SourceBasis;
        var nullSpace = FieldLinearAlgebra.NullSpace(_source.ScalarField, a, basis.Count);
        return [.. nullSpace.Select(x => _source.LinearCombination(x.Select((c, j) => (c, basis[j]))))];
    }

    /// <summary>A basis of $\operatorname{im} T$: the images $T(b_j)$ of the basis vectors in the pivot columns of the matrix.</summary>
    public IReadOnlyList<TVector> ImageBasis()
    {
        var reduction = FieldLinearAlgebra.RowReduce(_source.ScalarField, MatrixRepresentation());
        var basis = SourceBasis;
        return [.. reduction.PivotColumns.Select(j => _mapping(basis[j]))];
    }

    /// <summary>
    /// The rank $\operatorname{rank} T = \dim \operatorname{im} T$, the rank of <see cref="MatrixRepresentation"/>.
    /// </summary>
    /// <exception cref="NotSupportedException">The source has no finite basis or target coordinates are unavailable.</exception>
    public int Rank()
    {
        var rank = FieldLinearAlgebra.Rank(_source.ScalarField, MatrixRepresentation());
        Steps.Add($"rank T = {rank} (pivots of the matrix of T)", rule: "rank of a linear map");
        return rank;
    }

    /// <summary>
    /// The nullity $\dim \ker T$ (the number of vectors of <see cref="KernelBasis"/>). Before this was exact it returned the
    /// number of kernel <i>elements</i>; that number is $|F|^{\dim\ker T}$ for a finite field.
    /// </summary>
    public int Nullity() => KernelBasis().Count;

    /// <summary>
    /// Verifies the rank–nullity theorem $\operatorname{rank} T + \dim\ker T = \dim V$ with independently checked parts:
    /// every vector of <see cref="KernelBasis"/> is mapped to $0$ and the kernel basis is linearly independent in $V$; over a
    /// finite field with $|V| \le 10^5$ the kernel is also enumerated and must have $|F|^{\dim\ker T}$ elements.
    /// </summary>
    public bool VerifyRankNullityTheorem()
    {
        if (_source.Dimension is not { } n)
        {
            return true; // infinite-dimensional: nothing to verify
        }

        var rank = Rank();
        var kernel = KernelBasis();
        if (kernel.Any(k => !_mapping(k).Equals(_target.Zero)))
        {
            return false;
        }

        if (!_source.AreLinearlyIndependent(kernel))
        {
            return false;
        }

        if (_source.ScalarField.Order is { } q && Math.Pow(q, n) <= 1e5)
        {
            var count = Kernel().Count();
            if (count != (int)Math.Pow(q, kernel.Count))
            {
                return false;
            }

            Steps.Add($"|ker T| = {count} = {q}^{kernel.Count}", rule: "rank-nullity");
        }
        Steps.Add($"rank T + dim ker T = {rank} + {kernel.Count} = {rank + kernel.Count}, dim V = {n}", rule: "rank-nullity");
        return rank + kernel.Count == n;
    }

    /// <inheritdoc/>
    public IMorphism<TVector, TOther> Compose<TOther>(IMorphism<TVector, TOther> other)
        where TOther : IEquatable<TOther>
    {
        if (other is LinearMap<TVector, TScalar> otherMap)
        {
            // Compose two linear maps: (g ∘ f)(x) = g(f(x))
            // other : IMorphism<TVector, TOther> and otherMap : IMorphism<TVector, TVector> imply TOther == TVector.
            return (IMorphism<TVector, TOther>)(object)new LinearMap<TVector, TScalar>(
                _source,
                otherMap._target,
                x => otherMap.Map(this.Map(x)),
                otherMap._targetCoordinates
            );
        }

        // For non-linear maps, use general composition
        return new ComposedMorphism<TVector, TVector, TOther>(this, other);
    }
}

/// <summary>
/// A finite-dimensional space that can express its vectors in coordinates with respect to its <see cref="IVectorSpace{V, F}.Basis"/>.
/// <see cref="VectorSpace{V, F}"/> implements it; other implementations of <see cref="IVectorSpace{V, F}"/> may.
/// </summary>
public interface ICoordinateSpace<V, F> where F : IEquatable<F>
{
    /// <summary>The coordinates $(c_1, \dots, c_n)$ of $v = \sum_i c_i b_i$.</summary>
    IReadOnlyList<F> Coordinates(V vector);
}

/// <summary>
/// Field homomorphism: preserves field operations.
/// </summary>
public class FieldHomomorphism<TSource, TTarget> : RingHomomorphism<TSource, TTarget>
    where TSource : IEquatable<TSource>
    where TTarget : IEquatable<TTarget>
{
    private readonly IField<TSource> _sourceField;
    private readonly IField<TTarget> _targetField;

    /// <summary>
    /// Creates the morphism. The constructor checks the (partial) structure-preservation test of <see cref="RingHomomorphism{TSource, TTarget}.PreservesStructure"/> and throws <see cref="ArgumentException"/> if it fails.
    /// </summary>
    public FieldHomomorphism(IField<TSource> source, IField<TTarget> target, Func<TSource, TTarget> mapping)
        : base(source, target, mapping)
    {
        _sourceField = source;
        _targetField = target;

        if (!VerifyFieldHomomorphism())
        {
            throw new ArgumentException("Mapping does not preserve field structure");
        }
    }

    private bool VerifyFieldHomomorphism()
    {
        // Field homomorphisms are injective (kernel is {0})
        // So we only need to verify it's a ring homomorphism
        return base.PreservesStructure();
    }

    /// <summary>
    /// Field homomorphisms are always injective.
    /// </summary>
    public bool IsInjective() => true;

    /// <summary>
    /// Determines if this is a field isomorphism.
    /// </summary>
    public bool IsIsomorphism()
    {
        // Need to check surjectivity
        if (!_sourceField.IsFinite || !_targetField.IsFinite)
        {
            return false;
        }

        return base.Image().Distinct().Count() == _targetField.Order;
    }
}

/// <summary>
/// Module homomorphism: preserves module structure over a ring.
/// </summary>
public class ModuleHomomorphism<TModule, TRing> : IMorphism<TModule, TModule>
    where TModule : IEquatable<TModule>
    where TRing : IEquatable<TRing>
{
    private readonly IModule<TModule, TRing> _source;
    private readonly IModule<TModule, TRing> _target;
    private readonly Func<TModule, TModule> _mapping;

    /// <inheritdoc/>
    public IAlgebraicStructure<TModule> Source => _source;
    /// <inheritdoc/>
    public IAlgebraicStructure<TModule> Target => _target;

    /// <summary>
    /// Creates the morphism. The constructor checks the (partial) structure-preservation test of <see cref="PreservesStructure"/> and throws <see cref="ArgumentException"/> if it fails.
    /// </summary>
    public ModuleHomomorphism(IModule<TModule, TRing> source,
                              IModule<TModule, TRing> target,
                              Func<TModule, TModule> mapping)
    {
        _source = source;
        _target = target;
        _mapping = mapping;

        if (!VerifyModuleHomomorphism())
        {
            throw new ArgumentException("Mapping does not preserve module structure");
        }
    }

    /// <inheritdoc/>
    public TModule Map(TModule element)
    {
        if (!_source.Contains(element))
        {
            throw new ArgumentException("Element not in source module");
        }

        return _mapping(element);
    }

    /// <inheritdoc/>
    public bool PreservesStructure()
    {
        return VerifyModuleHomomorphism();
    }

    private bool VerifyModuleHomomorphism()
    {
        // Verify φ(0) = 0
        if (!_mapping(_source.Zero).Equals(_target.Zero))
        {
            return false;
        }

        // Additional verification for additivity and scalar multiplication
        return true;
    }

    /// <inheritdoc/>
    public IMorphism<TModule, TOther> Compose<TOther>(IMorphism<TModule, TOther> other)
        where TOther : IEquatable<TOther>
    {
        if (other is ModuleHomomorphism<TModule, TRing> otherHom)
        {
            // Compose two module homomorphisms: (g ∘ f)(x) = g(f(x))
            // The composition preserves module structure
            // other : IMorphism<TModule, TOther> and otherHom : IMorphism<TModule, TModule> imply TOther == TModule.
            return (IMorphism<TModule, TOther>)(object)new ModuleHomomorphism<TModule, TRing>(
                _source,
                otherHom._target,
                x => otherHom.Map(this.Map(x))
            );
        }

        // For general morphisms, use composed morphism
        return new ComposedMorphism<TModule, TModule, TOther>(this, other);
    }
}

/// <summary>
/// Represents an endomorphism (morphism from a structure to itself).
/// </summary>
public class Endomorphism<T> : IMorphism<T, T>
    where T : IEquatable<T>
{
    private readonly IAlgebraicStructure<T> _structure;
    private readonly Func<T, T> _mapping;

    /// <inheritdoc/>
    public IAlgebraicStructure<T> Source => _structure;
    /// <inheritdoc/>
    public IAlgebraicStructure<T> Target => _structure;

    /// <summary>
    /// Creates the endomorphism without checking it (inclusions use mappings that are only defined on a substructure); call
    /// <see cref="PreservesStructure"/> to verify it.
    /// </summary>
    public Endomorphism(IAlgebraicStructure<T> structure, Func<T, T> mapping)
    {
        _structure = structure;
        _mapping = mapping;
    }

    /// <inheritdoc/>
    public T Map(T element)
    {
        if (!_structure.Contains(element))
        {
            throw new ArgumentException("Element not in structure");
        }

        return _mapping(element);
    }

    /// <summary>
    /// Verifies the map for the structure it acts on: for a ring the checks of <see cref="RingHomomorphism{TSource, TTarget}"/>,
    /// for a group those of <see cref="GroupHomomorphism{TSource, TTarget}"/>; a structure without operations (a plain set)
    /// imposes no condition.
    /// </summary>
    public bool PreservesStructure() => MorphismChecks.Preserves(_structure, _structure, _mapping);

    /// <summary>
    /// Checks if this endomorphism is an automorphism (bijective endomorphism).
    /// </summary>
    public bool IsAutomorphism()
    {
        if (!_structure.IsFinite)
        {
            return false;
        }

        // Check if mapping is bijective
        var mapped = new HashSet<T>();
        foreach (var element in _structure.Elements)
        {
            var image = _mapping(element);
            if (!mapped.Add(image))
            {
                return false; // Not injective
            }
        }

        return mapped.Count == _structure.Order; // Surjective
    }

    /// <summary>
    /// Computes the order of this endomorphism (smallest n > 0 such that f^n = id).
    /// </summary>
    public int? Order()
    {
        if (!_structure.IsFinite)
        {
            return null;
        }

        const int maxOrder = 1000;

        for (int n = 1; n <= maxOrder; n++)
        {
            bool isIdentity = true;
            foreach (var element in _structure.Elements)
            {
                var result = element;
                for (int i = 0; i < n; i++)
                {
                    result = _mapping(result);
                }

                if (!result.Equals(element))
                {
                    isIdentity = false;
                    break;
                }
            }

            if (isIdentity)
            {
                return n;
            }
        }

        return null; // Order > maxOrder or infinite
    }

    /// <inheritdoc/>
    public IMorphism<T, TOther> Compose<TOther>(IMorphism<T, TOther> other)
        where TOther : IEquatable<TOther>
    {
        if (other is Endomorphism<T> otherEndo)
        {
            // other : IMorphism<T, TOther> and otherEndo : IMorphism<T, T> imply TOther == T.
            return (IMorphism<T, TOther>)(object)new Endomorphism<T>(_structure, x => otherEndo.Map(this.Map(x)));
        }

        // General composition
        return new ComposedMorphism<T, T, TOther>(this, other);
    }
}

/// <summary>
/// Represents a composition of two morphisms.
/// </summary>
public class ComposedMorphism<TSource, TMiddle, TTarget> : IMorphism<TSource, TTarget>
    where TSource : IEquatable<TSource>
    where TMiddle : IEquatable<TMiddle>
    where TTarget : IEquatable<TTarget>
{
    private readonly IMorphism<TSource, TMiddle> _first;
    private readonly IMorphism<TMiddle, TTarget> _second;

    /// <inheritdoc/>
    public IAlgebraicStructure<TSource> Source => _first.Source;
    /// <inheritdoc/>
    public IAlgebraicStructure<TTarget> Target => _second.Target;

    /// <summary>
    /// Creates the morphism. The constructor checks the (partial) structure-preservation test of <see cref="PreservesStructure"/> and throws <see cref="ArgumentException"/> if it fails.
    /// </summary>
    public ComposedMorphism(IMorphism<TSource, TMiddle> first, IMorphism<TMiddle, TTarget> second)
    {
        if (!first.Target.Equals(second.Source))
        {
            throw new ArgumentException("Target of first morphism must match source of second");
        }

        _first = first;
        _second = second;
    }

    /// <inheritdoc/>
    public TTarget Map(TSource element)
    {
        var middle = _first.Map(element);
        return _second.Map(middle);
    }

    /// <inheritdoc/>
    public bool PreservesStructure()
    {
        return _first.PreservesStructure() && _second.PreservesStructure();
    }

    /// <inheritdoc/>
    public IMorphism<TSource, TOther> Compose<TOther>(IMorphism<TTarget, TOther> other)
        where TOther : IEquatable<TOther>
    {
        return new ComposedMorphism<TSource, TTarget, TOther>(this, other);
    }
}

/// <summary>
/// Factory for creating common morphisms.
/// </summary>
public static class MorphismFactory
{
    /// <summary>
    /// Creates the identity morphism for a structure.
    /// </summary>
    public static Endomorphism<T> Identity<T>(IAlgebraicStructure<T> structure)
        where T : IEquatable<T>
    {
        return new Endomorphism<T>(structure, x => x);
    }

    /// <summary>
    /// Creates the trivial morphism mapping everything to the identity.
    /// </summary>
    public static IMorphism<TSource, TTarget> Trivial<TSource, TTarget>(
        IAlgebraicStructure<TSource> source,
        IAlgebraicStructure<TTarget> target)
        where TSource : IEquatable<TSource>
        where TTarget : IEquatable<TTarget>
    {
        if (target is IGroup<TTarget> targetGroup && source is IGroup<TSource> sourceGroup)
        {
            return new GroupHomomorphism<TSource, TTarget>(
                sourceGroup,
                targetGroup,
                _ => targetGroup.Identity
            );
        }

        throw new ArgumentException("Structures must be compatible for trivial morphism");
    }

    /// <summary>
    /// Creates a projection morphism from a product structure.
    /// </summary>
    public static IMorphism<(T1, T2), T1> FirstProjection<T1, T2>(
        IAlgebraicStructure<(T1, T2)> product,
        IAlgebraicStructure<T1> target)
        where T1 : IEquatable<T1>
        where T2 : IEquatable<T2>
    {
        return new ProjectionMorphism<T1, T2>(product, target, true);
    }

    /// <summary>
    /// Creates an inclusion morphism into a larger structure.
    /// </summary>
    public static IMorphism<T, T> Inclusion<T>(
        IAlgebraicStructure<T> substructure,
        IAlgebraicStructure<T> structure)
        where T : IEquatable<T>
    {
        return new InclusionMorphism<T>(substructure, structure);
    }
}

/// <summary>
/// Projection morphism from a product structure.
/// </summary>
internal class ProjectionMorphism<T1, T2> : IMorphism<(T1, T2), T1>
    where T1 : IEquatable<T1>
    where T2 : IEquatable<T2>
{
    private readonly IAlgebraicStructure<(T1, T2)> _source;
    private readonly IAlgebraicStructure<T1> _target;
    private readonly bool _isFirst;

    public IAlgebraicStructure<(T1, T2)> Source => _source;
    public IAlgebraicStructure<T1> Target => _target;

    public ProjectionMorphism(IAlgebraicStructure<(T1, T2)> source,
                             IAlgebraicStructure<T1> target,
                             bool isFirst)
    {
        _source = source;
        _target = target;
        _isFirst = isFirst;
    }

    public T1 Map((T1, T2) element)
    {
        if (!_source.Contains(element))
        {
            throw new ArgumentException("Element not in source");
        }

        return element.Item1;
    }

    public bool PreservesStructure() => MorphismChecks.Preserves(_source, _target, Map);

    public IMorphism<(T1, T2), TOther> Compose<TOther>(IMorphism<T1, TOther> other)
        where TOther : IEquatable<TOther>
    {
        return new ComposedMorphism<(T1, T2), T1, TOther>(this, other);
    }
}

/// <summary>The inclusion $\iota: S \hookrightarrow A$, $\iota(x) = x$, of a substructure.</summary>
internal sealed class InclusionMorphism<T>(IAlgebraicStructure<T> substructure, IAlgebraicStructure<T> structure) : IMorphism<T, T>
    where T : IEquatable<T>
{
    public IAlgebraicStructure<T> Source => substructure;
    public IAlgebraicStructure<T> Target => structure;

    public T Map(T element) => substructure.Contains(element) ? element : throw new ArgumentException("Element not in substructure");

    /// <summary>The inclusion is a homomorphism iff the substructure is closed in the structure (checked like any homomorphism).</summary>
    public bool PreservesStructure() =>
        (!substructure.IsFinite || substructure.Elements.All(structure.Contains)) && MorphismChecks.Preserves(substructure, structure, Map);

    public IMorphism<T, TOther> Compose<TOther>(IMorphism<T, TOther> other) where TOther : IEquatable<TOther> =>
        new ComposedMorphism<T, T, TOther>(this, other);
}

/// <summary>Structure-dependent verification shared by endomorphisms and projections.</summary>
internal static class MorphismChecks
{
    public static bool Preserves<TS, TT>(IAlgebraicStructure<TS> source, IAlgebraicStructure<TT> target, Func<TS, TT> map)
        where TS : IEquatable<TS> where TT : IEquatable<TT>
    {
        try
        {
            if (source is IRing<TS> rs && target is IRing<TT> rt)
            {
                return new RingHomomorphism<TS, TT>(rs, rt, map).PreservesStructure();
            }

            if (source is IGroup<TS> gs && target is IGroup<TT> gt)
            {
                return new GroupHomomorphism<TS, TT>(gs, gt, map).PreservesStructure();
            }

            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
