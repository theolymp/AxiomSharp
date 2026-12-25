using System.Collections.Immutable;
using System.Numerics;

namespace AxiomSharp.AlgebraicStructures;

/// <summary>
/// Represents a tensor over a vector space.
/// A tensor of type (r,s) has r contravariant and s covariant indices.
/// </summary>
public interface ITensor<TScalar> where TScalar : IEquatable<TScalar>
{
    /// <summary>
    /// Contravariant degree (number of upper indices).
    /// </summary>
    int ContravariantDegree { get; }

    /// <summary>
    /// Covariant degree (number of lower indices).
    /// </summary>
    int CovariantDegree { get; }

    /// <summary>
    /// Total degree of the tensor.
    /// </summary>
    int TotalDegree => ContravariantDegree + CovariantDegree;

    /// <summary>
    /// Gets the component at the specified indices.
    /// </summary>
    TScalar GetComponent(params int[] indices);

    /// <summary>
    /// Sets the component at the specified indices.
    /// </summary>
    void SetComponent(TScalar value, params int[] indices);

    /// <summary>
    /// Dimension of the underlying vector space.
    /// </summary>
    int Dimension { get; }
}

/// <summary>
/// Concrete implementation of a tensor.
/// </summary>
public partial class Tensor<TScalar> : ITensor<TScalar>
    where TScalar : IEquatable<TScalar>
{
    private readonly Dictionary<string, TScalar> _components;
    private readonly int _contravariantDegree;
    private readonly int _covariantDegree;
    private readonly int _dimension;
    private readonly IField<TScalar> _field;

    /// <inheritdoc/>
    public int ContravariantDegree => _contravariantDegree;
    /// <inheritdoc/>
    public int CovariantDegree => _covariantDegree;
    /// <inheritdoc/>
    public int Dimension => _dimension;
    /// <inheritdoc/>
    public int TotalDegree => _contravariantDegree + _covariantDegree;

    /// <summary>
    /// Creates the zero tensor of type $(r,s)$ over an $n$-dimensional space; components are stored sparsely.
    /// </summary>
    public Tensor(int contravariantDegree, int covariantDegree, int dimension, IField<TScalar> field)
    {
        _contravariantDegree = contravariantDegree;
        _covariantDegree = covariantDegree;
        _dimension = dimension;
        _field = field;
        _components = new Dictionary<string, TScalar>();
    }

    /// <inheritdoc/>
    public TScalar GetComponent(params int[] indices)
    {
        if (indices.Length != TotalDegree)
        {
            throw new ArgumentException($"Expected {TotalDegree} indices, got {indices.Length}");
        }

        var key = string.Join(",", indices);
        return _components.TryGetValue(key, out var value) ? value : _field.AdditiveIdentity;
    }

    /// <inheritdoc/>
    public void SetComponent(TScalar value, params int[] indices)
    {
        if (indices.Length != TotalDegree)
        {
            throw new ArgumentException($"Expected {TotalDegree} indices, got {indices.Length}");
        }

        if (indices.Any(i => i < 0 || i >= _dimension))
        {
            throw new ArgumentException($"Indices must be in range [0, {_dimension})");
        }

        var key = string.Join(",", indices);

        if (value.Equals(_field.AdditiveIdentity))
        {
            _components.Remove(key);
        }
        else
        {
            _components[key] = value;
        }
    }

    /// <summary>
    /// Creates a zero tensor.
    /// </summary>
    public static Tensor<TScalar> Zero(int contravariantDegree, int covariantDegree, int dimension, IField<TScalar> field)
    {
        return new Tensor<TScalar>(contravariantDegree, covariantDegree, dimension, field);
    }

    /// <summary>
    /// Adds two tensors of the same type.
    /// </summary>
    public static Tensor<TScalar> Add(Tensor<TScalar> left, Tensor<TScalar> right)
    {
        if (left.ContravariantDegree != right.ContravariantDegree ||
            left.CovariantDegree != right.CovariantDegree ||
            left.Dimension != right.Dimension)
        {
            throw new ArgumentException("Tensors must have same type and dimension");
        }

        var result = new Tensor<TScalar>(left.ContravariantDegree, left.CovariantDegree, left.Dimension, left._field);

        // Add components from both tensors
        foreach (var kvp in left._components)
        {
            result._components[kvp.Key] = kvp.Value;
        }

        foreach (var kvp in right._components)
        {
            if (result._components.ContainsKey(kvp.Key))
            {
                var sum = left._field.Add(result._components[kvp.Key], kvp.Value);
                if (sum.Equals(left._field.AdditiveIdentity))
                {
                    result._components.Remove(kvp.Key);
                }
                else
                {
                    result._components[kvp.Key] = sum;
                }
            }
            else
            {
                result._components[kvp.Key] = kvp.Value;
            }
        }

        return result;
    }

    /// <summary>The non-zero components as (index tuple, value): upper indices first, then lower ones.</summary>
    public IEnumerable<(int[] Indices, TScalar Value)> Components
        => _components.Select(kv => (kv.Key.Length == 0 ? Array.Empty<int>() : kv.Key.Split(',').Select(int.Parse).ToArray(), kv.Value));

    /// <summary>
    /// The tensor product $(S \otimes T)^{i_1 \dots i_r k_1 \dots k_p}{}_{j_1 \dots j_s l_1 \dots l_q} = S^{i}{}_{j}\, T^{k}{}_{l}$, a tensor
    /// of type $(r + p, s + q)$.
    /// </summary>
    public static Tensor<TScalar> TensorProduct(Tensor<TScalar> left, Tensor<TScalar> right)
    {
        if (left.Dimension != right.Dimension)
        {
            throw new ArgumentException("Tensors must have the same dimension");
        }

        var result = new Tensor<TScalar>(left.ContravariantDegree + right.ContravariantDegree,
            left.CovariantDegree + right.CovariantDegree, left.Dimension, left._field);
        foreach (var (a, x) in left.Components)
        {
            foreach (var (b, y) in right.Components)
            {
                var indices = a.Take(left.ContravariantDegree).Concat(b.Take(right.ContravariantDegree))
                    .Concat(a.Skip(left.ContravariantDegree)).Concat(b.Skip(right.ContravariantDegree)).ToArray();
                result.SetComponent(left._field.Multiply(x, y), indices);
            }
        }

        return result;
    }

    /// <summary>
    /// Contraction of the upper index <paramref name="upper"/> with the lower index <paramref name="lower"/> (0-based within
    /// each group): $\sum_k T^{\dots k \dots}{}_{\dots k \dots}$, a tensor of type $(r-1, s-1)$. For a $(1,1)$ tensor this is the trace.
    /// </summary>
    public Tensor<TScalar> Contract(int upper, int lower)
    {
        if (upper < 0 || upper >= _contravariantDegree || lower < 0 || lower >= _covariantDegree)
        {
            throw new ArgumentOutOfRangeException(nameof(upper), "Contraction needs one upper and one lower index.");
        }

        var result = new Tensor<TScalar>(_contravariantDegree - 1, _covariantDegree - 1, _dimension, _field);
        var sums = new Dictionary<string, (int[] Indices, TScalar Value)>();
        foreach (var (indices, value) in Components)
        {
            if (indices[upper] != indices[_contravariantDegree + lower])
            {
                continue;
            }

            var rest = indices.Where((_, i) => i != upper && i != _contravariantDegree + lower).ToArray();
            var key = string.Join(",", rest);
            sums[key] = sums.TryGetValue(key, out var s) ? (rest, _field.Add(s.Value, value)) : (rest, value);
        }
        foreach (var (indices, value) in sums.Values)
        {
            result.SetComponent(value, indices);
        }

        return result;
    }

    /// <summary>Scalar multiplication $(cT)^{i}{}_{j} = c\,T^{i}{}_{j}$.</summary>
    public static Tensor<TScalar> ScalarMultiply(TScalar scalar, Tensor<TScalar> tensor)
    {
        var result = new Tensor<TScalar>(tensor.ContravariantDegree, tensor.CovariantDegree, tensor.Dimension, tensor._field);

        foreach (var kvp in tensor._components)
        {
            var product = tensor._field.Multiply(scalar, kvp.Value);
            if (!product.Equals(tensor._field.Zero))
            {
                result._components[kvp.Key] = product;
            }
        }

        return result;
    }
}

/// <summary>
/// Tensor product of vector spaces and modules.
/// For vector spaces V and W over field F, V ⊗ W is the vector space of bilinear maps.
/// </summary>
public class TensorProduct<TVector, TScalar>
    where TVector : IEquatable<TVector>
    where TScalar : IEquatable<TScalar>
{
    private readonly IVectorSpace<TVector, TScalar> _leftSpace;
    private readonly IVectorSpace<TVector, TScalar> _rightSpace;
    private readonly IField<TScalar> _field;

    /// <summary>
    /// Creates the tensor product $V \otimes W$ of two vector spaces.
    /// </summary>
    public TensorProduct(IVectorSpace<TVector, TScalar> leftSpace,
                        IVectorSpace<TVector, TScalar> rightSpace,
                        IField<TScalar> field)
    {
        _leftSpace = leftSpace;
        _rightSpace = rightSpace;
        _field = field;
    }

    /// <summary>
    /// Dimension of the tensor product space: dim(V ⊗ W) = dim(V) × dim(W)
    /// </summary>
    public int Dimension => VectorSpaceExtensions.FiniteDimension(_leftSpace) * VectorSpaceExtensions.FiniteDimension(_rightSpace);

    /// <summary>
    /// Creates a simple tensor v ⊗ w.
    /// </summary>
    public SimpleTensor<TVector, TScalar> CreateSimpleTensor(TVector left, TVector right)
    {
        if (!_leftSpace.Contains(left))
        {
            throw new ArgumentException("Left vector not in left space");
        }

        if (!_rightSpace.Contains(right))
        {
            throw new ArgumentException("Right vector not in right space");
        }

        return new SimpleTensor<TVector, TScalar>(left, right, _field);
    }

    /// <summary>
    /// Universal property: For any bilinear map f: V × W → X,
    /// there exists a unique linear map F: V ⊗ W → X such that F(v ⊗ w) = f(v, w).
    /// </summary>
    public Func<ITensorElement<TVector, TScalar>, TTarget> UniversalProperty<TTarget>(
        Func<TVector, TVector, TTarget> bilinearMap)
        where TTarget : IEquatable<TTarget>
    {
        return tensorElement =>
        {
            if (tensorElement is SimpleTensor<TVector, TScalar> simple)
            {
                return bilinearMap(simple.Left, simple.Right);
            }
            else if (tensorElement is SumTensor<TVector, TScalar> sum)
            {
                // without a target space only single terms with coefficient 1 can be evaluated
                return sum.Evaluate(bilinearMap);
            }

            throw new ArgumentException("Unknown tensor element type");
        };
    }

    /// <summary>
    /// The universal property of $V \otimes W$: the unique linear map $\tilde\beta$ with $\tilde\beta(v \otimes w) = \beta(v, w)$ for
    /// a bilinear map $\beta$ into the vector space <paramref name="target"/>.
    /// </summary>
    public Func<ITensorElement<TVector, TScalar>, TTarget> UniversalProperty<TTarget>(
        Func<TVector, TVector, TTarget> bilinearMap, IVectorSpace<TTarget, TScalar> target)
        => tensorElement => tensorElement switch
        {
            SimpleTensor<TVector, TScalar> simple => bilinearMap(simple.Left, simple.Right),
            SumTensor<TVector, TScalar> sum => sum.Evaluate(bilinearMap, target),
            _ => throw new ArgumentException("Unknown tensor element type"),
        };
}

/// <summary>
/// Element of a tensor product space.
/// </summary>
public interface ITensorElement<TVector, TScalar>
    where TVector : IEquatable<TVector>
    where TScalar : IEquatable<TScalar>
{
    /// <summary>
    /// Evaluates the tensor element using a bilinear map.
    /// </summary>
    TTarget Evaluate<TTarget>(Func<TVector, TVector, TTarget> bilinearMap)
        where TTarget : IEquatable<TTarget>;
}

/// <summary>
/// Simple tensor v ⊗ w.
/// </summary>
public class SimpleTensor<TVector, TScalar> : ITensorElement<TVector, TScalar>
    where TVector : IEquatable<TVector>
    where TScalar : IEquatable<TScalar>
{
    /// <summary>
    /// The left factor $v$ of $v \otimes w$.
    /// </summary>
    public TVector Left { get; }
    /// <summary>
    /// The right factor $w$ of $v \otimes w$.
    /// </summary>
    public TVector Right { get; }
    private readonly IField<TScalar> _field;

    /// <summary>
    /// Creates the simple tensor $v \otimes w$.
    /// </summary>
    public SimpleTensor(TVector left, TVector right, IField<TScalar> field)
    {
        Left = left;
        Right = right;
        _field = field;
    }

    /// <summary>
    /// Evaluates the tensor through a bilinear map $f$: $f(v,w)$ for a simple tensor.
    /// </summary>
    public TTarget Evaluate<TTarget>(Func<TVector, TVector, TTarget> bilinearMap)
        where TTarget : IEquatable<TTarget>
    {
        return bilinearMap(Left, Right);
    }

    /// <inheritdoc/>
    public override string ToString() => $"{Left} ⊗ {Right}";
}

/// <summary>
/// A finite sum $\sum_k c_k\, (v_k \otimes w_k)$ of simple tensors.
/// </summary>
public class SumTensor<TVector, TScalar> : ITensorElement<TVector, TScalar>
    where TVector : IEquatable<TVector>
    where TScalar : IEquatable<TScalar>
{
    private readonly List<(TScalar coefficient, SimpleTensor<TVector, TScalar> tensor)> _terms;
    private readonly IField<TScalar> _field;

    /// <summary>Creates the empty sum (the zero tensor) over <paramref name="field"/>.</summary>
    public SumTensor(IField<TScalar> field)
    {
        _terms = new List<(TScalar, SimpleTensor<TVector, TScalar>)>();
        _field = field;
    }

    /// <summary>The terms $(c_k, v_k \otimes w_k)$.</summary>
    public IReadOnlyList<(TScalar Coefficient, SimpleTensor<TVector, TScalar> Tensor)> Terms => _terms;

    /// <summary>Appends the term $c\,(v \otimes w)$.</summary>
    public void AddTerm(TScalar coefficient, SimpleTensor<TVector, TScalar> tensor)
    {
        _terms.Add((coefficient, tensor));
    }

    /// <summary>
    /// Applies a bilinear map without a target vector space. This is only defined when no scaling or addition is needed,
    /// i.e. for a single term with coefficient 1; use the overload with a target space otherwise.
    /// </summary>
    /// <exception cref="NotSupportedException">More than one term or a coefficient other than 1.</exception>
    public TTarget Evaluate<TTarget>(Func<TVector, TVector, TTarget> bilinearMap)
        where TTarget : IEquatable<TTarget>
    {
        if (_terms.Count == 1 && _terms[0].coefficient.Equals(_field.One!))
        {
            return _terms[0].tensor.Evaluate(bilinearMap);
        }

        throw new NotSupportedException("Evaluating a sum of tensors needs the target vector space (scaling and addition); use Evaluate(bilinearMap, targetSpace).");
    }

    /// <summary>
    /// The linear extension of a bilinear map $\beta$ (the universal property of $V \otimes W$):
    /// $\tilde\beta\left(\sum_k c_k\, v_k \otimes w_k\right) = \sum_k c_k\, \beta(v_k, w_k)$, computed in <paramref name="target"/>.
    /// </summary>
    public TTarget Evaluate<TTarget>(Func<TVector, TVector, TTarget> bilinearMap, IVectorSpace<TTarget, TScalar> target)
    {
        var result = target.Zero;
        foreach (var (c, t) in _terms)
        {
            result = target.Add(result, target.ScalarMultiply(c, bilinearMap(t.Left, t.Right)));
        }

        return result;
    }
}

/// <summary>
/// The tensor algebra $T(V) = \bigoplus_{k \ge 0} V^{\otimes k}$: the free associative algebra on a vector space $V$, with basis the
/// words $e_{i_1} \otimes \dots \otimes e_{i_k}$ in the basis vectors ($\dim V^{\otimes k} = n^k$).
/// </summary>
/// <remarks>
/// Elements are built as expression trees (scalars, vectors, sums, scalar multiples and tensor products) and evaluated through the
/// universal property. For a finite-dimensional $V$ the <see cref="NormalForm"/> expands an element bilinearly into the unique
/// linear combination $\sum_w c_w\, e_w$ of basis words with coefficients in the field: $\left(\sum_i v_i e_i\right) \otimes
/// \left(\sum_j w_j e_j\right) = \sum_{i,j} v_i w_j\, e_i \otimes e_j$ (no commutation, unlike $S(V)$ and $\Lambda(V)$). Two elements are
/// equal exactly when their normal forms agree.
/// </remarks>
public class TensorAlgebra<TVector, TScalar>
    where TVector : IEquatable<TVector>
    where TScalar : IEquatable<TScalar>
{
    private readonly IVectorSpace<TVector, TScalar> _vectorSpace;
    private readonly IField<TScalar> _field;
    private readonly Func<TVector, IReadOnlyList<TScalar>>? _coordinateFunction;
    private BasisCoordinates<TVector, TScalar>? _coordinates;

    /// <summary>
    /// Creates the tensor algebra $T(V)$ of a vector space. The normal form needs a finite basis of <paramref name="vectorSpace"/>:
    /// basis vectors and (over small finite fields) all vectors are recognised automatically, otherwise pass
    /// <paramref name="coordinates"/>.
    /// </summary>
    public TensorAlgebra(IVectorSpace<TVector, TScalar> vectorSpace, IField<TScalar> field,
        Func<TVector, IReadOnlyList<TScalar>>? coordinates = null)
    {
        _vectorSpace = vectorSpace;
        _field = field;
        _coordinateFunction = coordinates;
    }

    /// <summary>The scalar field.</summary>
    public IField<TScalar> Field => _field;

    /// <summary>
    /// Creates an element of degree 0 (scalar).
    /// </summary>
    public TensorAlgebraElement<TVector, TScalar> FromScalar(TScalar scalar)
    {
        return new TensorAlgebraElement<TVector, TScalar>(0, scalar, _field) { Algebra = this };
    }

    /// <summary>
    /// Creates an element of degree 1 (vector).
    /// </summary>
    public TensorAlgebraElement<TVector, TScalar> FromVector(TVector vector)
    {
        if (!_vectorSpace.Contains(vector))
        {
            throw new ArgumentException("Vector not in vector space");
        }

        return new TensorAlgebraElement<TVector, TScalar>(1, vector, _field) { Algebra = this };
    }

    /// <summary>
    /// Tensor product in the algebra.
    /// </summary>
    public TensorAlgebraElement<TVector, TScalar> TensorProduct(
        TensorAlgebraElement<TVector, TScalar> left,
        TensorAlgebraElement<TVector, TScalar> right)
    {
        return new TensorAlgebraElement<TVector, TScalar>(
            left.Degree + right.Degree,
            (left, right),
            _field
        )
        { Algebra = this };
    }

    /// <summary>The sum $x + y$ (its degree is the larger of the two degrees).</summary>
    public TensorAlgebraElement<TVector, TScalar> Add(TensorAlgebraElement<TVector, TScalar> left, TensorAlgebraElement<TVector, TScalar> right)
        => new(Math.Max(left.Degree, right.Degree), new TensorSum<TVector, TScalar>(left, right), _field) { Algebra = this };

    /// <summary>The scalar multiple $c\,x$.</summary>
    public TensorAlgebraElement<TVector, TScalar> Scale(TScalar scalar, TensorAlgebraElement<TVector, TScalar> element)
        => new(element.Degree, new TensorScale<TVector, TScalar>(scalar, element), _field) { Algebra = this };

    /// <summary>The basis word $e_{i_1} \otimes \dots \otimes e_{i_k}$ (0-based indices) as a normal form.</summary>
    public TensorWordExpansion<TScalar> BasisWord(params int[] word)
    {
        if (word.Any(i => i < 0 || i >= Coordinates.Dimension))
        {
            throw new ArgumentOutOfRangeException(nameof(word));
        }

        return new TensorWordExpansion<TScalar>(_field, [(ImmutableArray.Create(word), _field.One!)]);
    }

    /// <summary>
    /// The normal form $\sum_w c_w e_w$ of <paramref name="element"/>: the bilinear expansion into basis words with the
    /// coefficients of the field (zero terms removed).
    /// </summary>
    /// <exception cref="NotSupportedException">The vector space has no finite basis or vectors cannot be expanded in it.</exception>
    public TensorWordExpansion<TScalar> NormalForm(TensorAlgebraElement<TVector, TScalar> element)
        => element.Fold(
            c => new TensorWordExpansion<TScalar>(_field, [(ImmutableArray<int>.Empty, c)]),
            v => new TensorWordExpansion<TScalar>(_field, Coordinates.Of(v).Select((c, i) => (ImmutableArray.Create(i), c))),
            (x, y) => x.Multiply(y),
            (x, y) => x.Add(y),
            (c, x) => x.Scale(c));

    /// <summary>$\dim V^{\otimes k} = n^k$.</summary>
    public BigInteger GradedDimension(int k) => k < 0 ? BigInteger.Zero : BigInteger.Pow(Coordinates.Dimension, k);

    private BasisCoordinates<TVector, TScalar> Coordinates => _coordinates ??= new(_vectorSpace, _field, _coordinateFunction);

    /// <summary>
    /// The tensor algebra satisfies the universal property:
    /// For any linear map f: V → A (where A is an algebra),
    /// there exists a unique algebra homomorphism F: T(V) → A extending f.
    /// </summary>
    public Func<TensorAlgebraElement<TVector, TScalar>, TTarget> UniversalProperty<TTarget>(
        Func<TVector, TTarget> linearMap,
        Func<TTarget, TTarget, TTarget> multiplication,
        TTarget unit)
        where TTarget : IEquatable<TTarget>
    {
        return element => element.Evaluate(linearMap, multiplication, unit);
    }
}

internal sealed record TensorSum<TVector, TScalar>(TensorAlgebraElement<TVector, TScalar> Left, TensorAlgebraElement<TVector, TScalar> Right)
    where TVector : IEquatable<TVector> where TScalar : IEquatable<TScalar>;

internal sealed record TensorScale<TVector, TScalar>(TScalar Scalar, TensorAlgebraElement<TVector, TScalar> Element)
    where TVector : IEquatable<TVector> where TScalar : IEquatable<TScalar>;

/// <summary>
/// Element of the tensor algebra $T(V)$, built from scalars, vectors, sums, scalar multiples and tensor products; evaluated through
/// the universal property of $T(V)$ (an algebra homomorphism extending a linear map) and compared through its
/// <see cref="NormalForm"/>.
/// </summary>
public class TensorAlgebraElement<TVector, TScalar> : IEquatable<TensorAlgebraElement<TVector, TScalar>>
    where TVector : IEquatable<TVector>
    where TScalar : IEquatable<TScalar>
{
    /// <summary>The tensor degree (0 for scalars, 1 for vectors, sum of degrees for products, the maximum for sums).</summary>
    public int Degree { get; }
    private readonly object _data;
    private readonly IField<TScalar> _field;

    /// <summary>Creates an element of degree <paramref name="degree"/> from a scalar, a vector or a pair of elements.</summary>
    public TensorAlgebraElement(int degree, object data, IField<TScalar> field)
    {
        Degree = degree;
        _data = data;
        _field = field;
    }

    /// <summary>The algebra that created the element (needed for the normal form), or <c>null</c>.</summary>
    public TensorAlgebra<TVector, TScalar>? Algebra { get; init; }

    /// <summary>The normal form $\sum_w c_w e_w$ (see <see cref="TensorAlgebra{TVector, TScalar}.NormalForm"/>).</summary>
    /// <exception cref="InvalidOperationException">The element was not created by a <see cref="TensorAlgebra{TVector, TScalar}"/>.</exception>
    public TensorWordExpansion<TScalar> NormalForm()
        => (Algebra ?? throw new InvalidOperationException("The element was not created by a tensor algebra.")).NormalForm(this);

    internal TResult Fold<TResult>(Func<TScalar, TResult> scalar, Func<TVector, TResult> vector, Func<TResult, TResult, TResult> product,
        Func<TResult, TResult, TResult> sum, Func<TScalar, TResult, TResult> scale) => _data switch
        {
            TScalar c when Degree == 0 => scalar(c),
            TVector v when Degree == 1 => vector(v),
            TensorSum<TVector, TScalar> s => sum(s.Left.Fold(scalar, vector, product, sum, scale), s.Right.Fold(scalar, vector, product, sum, scale)),
            TensorScale<TVector, TScalar> m => scale(m.Scalar, m.Element.Fold(scalar, vector, product, sum, scale)),
            (TensorAlgebraElement<TVector, TScalar> left, TensorAlgebraElement<TVector, TScalar> right) =>
                product(left.Fold(scalar, vector, product, sum, scale), right.Fold(scalar, vector, product, sum, scale)),
            _ => throw new InvalidOperationException($"Cannot evaluate tensor algebra element of degree {Degree}")
        };

    /// <summary>
    /// Evaluates the unique algebra homomorphism $T(V) \to A$ extending <paramref name="linearMap"/>; scalars $c$ are mapped
    /// to $c \cdot 1_A$ by <paramref name="scalarMap"/>. Sums need the overload with an addition.
    /// </summary>
    public TTarget Evaluate<TTarget>(
        Func<TVector, TTarget> linearMap,
        Func<TTarget, TTarget, TTarget> multiplication,
        Func<TScalar, TTarget> scalarMap)
        => Evaluate(linearMap, multiplication, scalarMap,
            (_, _) => throw new NotSupportedException("The element contains a sum: pass the addition of the target algebra."));

    /// <summary>The homomorphism $T(V) \to A$ on elements with sums and scalar multiples ($c\,x \mapsto (c \cdot 1_A)\,F(x)$).</summary>
    public TTarget Evaluate<TTarget>(
        Func<TVector, TTarget> linearMap,
        Func<TTarget, TTarget, TTarget> multiplication,
        Func<TScalar, TTarget> scalarMap,
        Func<TTarget, TTarget, TTarget> addition)
        => Fold(scalarMap, linearMap, multiplication, addition, (c, x) => multiplication(scalarMap(c), x));

    /// <summary>
    /// Evaluates with only the unit $1_A$: valid when every scalar occurring is $1$ (otherwise the image $c \cdot 1_A$ is
    /// unknown and <see cref="NotSupportedException"/> is thrown; use the overload with a scalar map).
    /// </summary>
    public TTarget Evaluate<TTarget>(
        Func<TVector, TTarget> linearMap,
        Func<TTarget, TTarget, TTarget> multiplication,
        TTarget unit)
        where TTarget : IEquatable<TTarget>
        => Evaluate(linearMap, multiplication, c => c.Equals(_field.One!)
            ? unit
            : throw new NotSupportedException("Scalars other than 1 need a scalar map c -> c·1_A."));

    /// <summary>Equal normal forms (elements without an algebra are compared by reference).</summary>
    public bool Equals(TensorAlgebraElement<TVector, TScalar>? other)
        => other is not null && (ReferenceEquals(this, other)
            || Algebra is not null && other.Algebra is not null && NormalForm().Equals(other.NormalForm()));

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as TensorAlgebraElement<TVector, TScalar>);

    /// <inheritdoc/>
    public override int GetHashCode() => Algebra is null ? base.GetHashCode() : NormalForm().GetHashCode();

    /// <summary>The normal form as text, e.g. <c>2 e0⊗e1 + e1⊗e0</c>.</summary>
    public override string ToString() => Algebra is null ? $"tensor of degree {Degree}" : NormalForm().ToString();
}

/// <summary>
/// The normal form $\sum_w c_w\, e_{w_1} \otimes \dots \otimes e_{w_k}$ of an element of the tensor algebra: a linear combination of
/// basis words (non-commutative: $e_0 \otimes e_1 \ne e_1 \otimes e_0$).
/// </summary>
public sealed class TensorWordExpansion<TScalar> : BasisExpansion<TScalar> where TScalar : IEquatable<TScalar>
{
    internal TensorWordExpansion(IField<TScalar> field, IEnumerable<(ImmutableArray<int>, TScalar)> terms) : base(field, terms, "⊗") { }

    /// <summary>The tensor product: words are concatenated, coefficients multiplied.</summary>
    public TensorWordExpansion<TScalar> Multiply(TensorWordExpansion<TScalar> other)
        => new(Field, from a in RawTerms from b in other.RawTerms select (a.Word.AddRange(b.Word), Field.Multiply(a.Coefficient, b.Coefficient)));

    /// <summary>The sum.</summary>
    public TensorWordExpansion<TScalar> Add(TensorWordExpansion<TScalar> other) => new(Field, RawTerms.Concat(other.RawTerms));

    /// <summary>The scalar multiple $c\,x$.</summary>
    public TensorWordExpansion<TScalar> Scale(TScalar c) => new(Field, RawTerms.Select(t => (t.Word, Field.Multiply(c, t.Coefficient))));

    /// <summary>The homogeneous component of degree $k$ (an element of $V^{\otimes k}$).</summary>
    public TensorWordExpansion<TScalar> Component(int k) => new(Field, RawTerms.Where(t => t.Word.Length == k));
}

/// <summary>
/// Converts vectors to coordinates with respect to the basis $e_1, \dots, e_n$ of a finite-dimensional space.
/// </summary>
internal sealed class BasisCoordinates<TVector, TScalar>
    where TVector : IEquatable<TVector>
    where TScalar : IEquatable<TScalar>
{
    private readonly IVectorSpace<TVector, TScalar> _space;
    private readonly IField<TScalar> _field;
    private readonly Func<TVector, IReadOnlyList<TScalar>>? _coordinates;
    private Dictionary<TVector, TScalar[]>? _table;

    public BasisCoordinates(IVectorSpace<TVector, TScalar> space, IField<TScalar> field, Func<TVector, IReadOnlyList<TScalar>>? coordinates)
    {
        _space = space;
        _field = field;
        _coordinates = coordinates;
        Basis = space.Basis ?? throw new NotSupportedException("The construction needs a vector space with a finite basis.");
    }

    public IReadOnlyList<TVector> Basis { get; }
    public int Dimension => Basis.Count;

    public TScalar[] Of(TVector v)
    {
        if (_coordinates is not null)
        {
            var c = _coordinates(v).ToArray();
            if (c.Length != Dimension)
            {
                throw new ArgumentException($"Expected {Dimension} coordinates.");
            }

            return c;
        }
        if (_space is ICoordinateSpace<TVector, TScalar> coordinateSpace)
        {
            return [.. coordinateSpace.Coordinates(v)];
        }

        for (int i = 0; i < Dimension; i++)
        {
            if (Basis[i].Equals(v))
            {
                return Unit(i);
            }
        }

        if (v.Equals(_space.Zero))
        {
            return Enumerable.Repeat(_field.Zero, Dimension).ToArray();
        }
        // finite fields: tabulate all linear combinations once (q^n <= 10^6)
        if (_field.Order is { } q && Math.Pow(q, Dimension) <= 1e6)
        {
            _table ??= Tabulate(_field.Elements.ToList());
            return _table.TryGetValue(v, out var c) ? c : throw new ArgumentException($"{v} is not in the span of the basis.");
        }
        throw new NotSupportedException("Coordinates of a general vector need a coordinate function (pass coordinates: v => ...).");
    }

    public TScalar[] Unit(int i)
    {
        var c = Enumerable.Repeat(_field.Zero, Dimension).ToArray();
        c[i] = _field.One!;
        return c;
    }

    private Dictionary<TVector, TScalar[]> Tabulate(List<TScalar> scalars)
    {
        var table = new Dictionary<TVector, TScalar[]>();
        var digits = new int[Dimension];
        while (true)
        {
            var coeffs = digits.Select(d => scalars[d]).ToArray();
            var v = _space.Zero;
            for (int i = 0; i < Dimension; i++)
            {
                v = _space.Add(v, _space.ScalarMultiply(coeffs[i], Basis[i]));
            }

            table.TryAdd(v, coeffs);
            int k = 0;
            while (k < Dimension && ++digits[k] == scalars.Count) { digits[k] = 0; k++; }
            if (k == Dimension)
            {
                return table;
            }
        }
    }
}

/// <summary>
/// An element $\sum_I c_I\, e_I$ of an algebra with a basis indexed by words $I = (i_1, \dots, i_k)$ of basis indices
/// (0-based), e.g. $e_{0} \wedge e_{2}$ in $\Lambda(V)$ or $e_0 e_0 e_1$ in $S(V)$. Immutable; zero coefficients are not stored.
/// </summary>
/// <typeparam name="TScalar">Scalar type.</typeparam>
public class BasisExpansion<TScalar> where TScalar : IEquatable<TScalar>
{
    private readonly ImmutableDictionary<string, (ImmutableArray<int> Word, TScalar Coefficient)> _terms;
    private readonly string _separator;

    internal BasisExpansion(IField<TScalar> field, IEnumerable<(ImmutableArray<int> Word, TScalar Coefficient)> terms, string separator)
    {
        Field = field;
        _separator = separator;
        var builder = ImmutableDictionary.CreateBuilder<string, (ImmutableArray<int>, TScalar)>();
        foreach (var (word, c) in terms)
        {
            var key = string.Join(",", word);
            var sum = builder.TryGetValue(key, out var existing) ? field.Add(existing.Item2, c) : c;
            if (sum.Equals(field.Zero))
            {
                builder.Remove(key);
            }
            else
            {
                builder[key] = (word, sum);
            }
        }
        _terms = builder.ToImmutable();
    }

    /// <summary>The scalar field.</summary>
    public IField<TScalar> Field { get; }

    /// <summary>The non-zero terms $(I, c_I)$, sorted by degree and then lexicographically.</summary>
    public IEnumerable<(ImmutableArray<int> Basis, TScalar Coefficient)> Terms
        => _terms.Values.OrderBy(t => t.Word.Length).ThenBy(t => string.Join(",", t.Word.Select(i => i.ToString("D4"))));

    /// <summary>True for the zero element.</summary>
    public bool IsZero => _terms.Count == 0;

    /// <summary>The highest degree $|I|$ of a non-zero term; 0 for the zero element and for scalars.</summary>
    public int Degree => _terms.Count == 0 ? 0 : _terms.Values.Max(t => t.Word.Length);

    /// <summary>True if all non-zero terms have the same degree.</summary>
    public bool IsHomogeneous => _terms.Values.Select(t => t.Word.Length).Distinct().Count() <= 1;

    /// <summary>The coefficient $c_I$ of the stored basis word $I$ (zero if absent).</summary>
    public TScalar CoefficientOf(params int[] word)
        => _terms.TryGetValue(string.Join(",", word), out var t) ? t.Coefficient : Field.Zero;

    internal IEnumerable<(ImmutableArray<int> Word, TScalar Coefficient)> RawTerms => _terms.Values;

    /// <summary>Text such as <c>2 e0∧e1 + e2</c> (1-based would differ: indices are 0-based).</summary>
    public override string ToString()
    {
        if (IsZero)
        {
            return "0";
        }

        return string.Join(" + ", Terms.Select(t =>
        {
            var basis = t.Basis.Length == 0 ? "1" : string.Join(_separator, t.Basis.Select(i => "e" + i));
            return t.Coefficient.Equals(Field.One!) ? basis : t.Basis.Length == 0 ? $"{t.Coefficient}" : $"{t.Coefficient} {basis}";
        }));
    }

    /// <summary>Equal coefficients for all basis words.</summary>
    public override bool Equals(object? obj)
        => obj is BasisExpansion<TScalar> other && other.GetType() == GetType() && _terms.Count == other._terms.Count
           && _terms.All(kv => other._terms.TryGetValue(kv.Key, out var t) && t.Coefficient.Equals(kv.Value.Coefficient));

    /// <inheritdoc/>
    public override int GetHashCode() => _terms.Aggregate(_terms.Count, (h, kv) => h ^ HashCode.Combine(kv.Key, kv.Value.Coefficient));
}

/// <summary>
/// The symmetric algebra $S(V) \cong F[x_1, \dots, x_n]$: commutative products of vectors, with basis the monomials
/// $e_{i_1} e_{i_2} \cdots e_{i_k}$, $i_1 \le \dots \le i_k$; $\dim S^k(V) = \binom{n+k-1}{k}$.
/// </summary>
public class SymmetricAlgebra<TVector, TScalar>
    where TVector : IEquatable<TVector>
    where TScalar : IEquatable<TScalar>
{
    private readonly IField<TScalar> _field;
    private readonly BasisCoordinates<TVector, TScalar> _coordinates;

    /// <summary>
    /// Creates $S(V)$. Vectors are expanded in the basis of <paramref name="vectorSpace"/>: basis vectors and (over small
    /// finite fields) all vectors are recognised automatically, otherwise pass <paramref name="coordinates"/>.
    /// </summary>
    public SymmetricAlgebra(IVectorSpace<TVector, TScalar> vectorSpace, IField<TScalar> field,
        Func<TVector, IReadOnlyList<TScalar>>? coordinates = null)
    {
        _field = field;
        _coordinates = new BasisCoordinates<TVector, TScalar>(vectorSpace, field, coordinates);
    }

    /// <summary>The vector $v = \sum_i v_i e_i$ as an element of degree 1.</summary>
    public SymmetricAlgebraElement<TVector, TScalar> FromVector(TVector v)
        => new(_field, _coordinates.Of(v).Select((c, i) => (ImmutableArray.Create(i), c)));

    /// <summary>The scalar $c$ (degree 0).</summary>
    public SymmetricAlgebraElement<TVector, TScalar> FromScalar(TScalar c) => new(_field, [(ImmutableArray<int>.Empty, c)]);

    /// <summary>The commutative product $v w = w v$ of two vectors.</summary>
    public SymmetricAlgebraElement<TVector, TScalar> SymmetricProduct(TVector v, TVector w) => FromVector(v).Multiply(FromVector(w));

    /// <summary>$\dim S^k(V) = \binom{n+k-1}{k}$, the number of monomials of degree $k$ in $n$ variables.</summary>
    /// <exception cref="OverflowException">The dimension does not fit into <see cref="int"/>.</exception>
    public int GradedDimension(int k)
    {
        int n = _coordinates.Dimension;
        // C(n + k - 1, k) = C(n + k - 1, n - 1); S^0 is the field itself, whatever n
        return k < 0 ? 0 : k == 0 ? 1 : n == 0 ? 0 : Binomial((long)n + k - 1, Math.Min(k, n - 1));
    }

    /// <summary>The symmetric algebra is isomorphic to the polynomial algebra $F[x_1, \dots, x_n]$.</summary>
    public bool IsPolynomialAlgebra => true;

    internal static int Binomial(long n, long k)
    {
        if (k < 0 || k > n)
        {
            return 0;
        }

        k = Math.Min(k, n - k);
        BigInteger r = BigInteger.One;
        for (long i = 1; i <= k; i++)
        {
            r = r * (n - k + i) / i;
            // the partial products C(n - k + i, i) only grow, so the first one past int settles it
            if (r > int.MaxValue)
            {
                throw new OverflowException($"The binomial coefficient C({n}, {k}) does not fit into an int.");
            }
        }

        return (int)r;
    }
}

/// <summary>Element of a symmetric algebra: a polynomial in the basis vectors.</summary>
public class SymmetricAlgebraElement<TVector, TScalar> : BasisExpansion<TScalar>
    where TVector : IEquatable<TVector>
    where TScalar : IEquatable<TScalar>
{
    internal SymmetricAlgebraElement(IField<TScalar> field, IEnumerable<(ImmutableArray<int>, TScalar)> terms)
        : base(field, terms.Select(t => (ImmutableArray.CreateRange(t.Item1.Order()), t.Item2)), "") { }

    /// <summary>The commutative product: monomials multiply by merging their (sorted) index words.</summary>
    public SymmetricAlgebraElement<TVector, TScalar> Multiply(SymmetricAlgebraElement<TVector, TScalar> other)
        => new(Field, from a in RawTerms from b in other.RawTerms select (a.Word.AddRange(b.Word), Field.Multiply(a.Coefficient, b.Coefficient)));

    /// <summary>The sum of two elements.</summary>
    public SymmetricAlgebraElement<TVector, TScalar> Add(SymmetricAlgebraElement<TVector, TScalar> other)
        => new(Field, RawTerms.Concat(other.RawTerms));
}

/// <summary>
/// The exterior (Grassmann) algebra $\Lambda(V) = T(V)/\langle v \otimes v \rangle$ with basis
/// $e_{i_1} \wedge \dots \wedge e_{i_k}$, $i_1 \lt \dots \lt i_k$; $e_i \wedge e_j = -e_j \wedge e_i$, $e_i \wedge e_i = 0$.
/// </summary>
public class ExteriorAlgebra<TVector, TScalar>
    where TVector : IEquatable<TVector>
    where TScalar : IEquatable<TScalar>
{
    private readonly IField<TScalar> _field;
    private readonly BasisCoordinates<TVector, TScalar> _coordinates;

    /// <summary>
    /// Creates $\Lambda(V)$. Vectors are expanded in the basis of <paramref name="vectorSpace"/>: basis vectors and (over small
    /// finite fields) all vectors are recognised automatically, otherwise pass <paramref name="coordinates"/>.
    /// </summary>
    public ExteriorAlgebra(IVectorSpace<TVector, TScalar> vectorSpace, IField<TScalar> field,
        Func<TVector, IReadOnlyList<TScalar>>? coordinates = null)
    {
        _field = field;
        _coordinates = new BasisCoordinates<TVector, TScalar>(vectorSpace, field, coordinates);
    }

    /// <summary>The vector $v = \sum_i v_i e_i$ as a 1-form.</summary>
    public ExteriorAlgebraElement<TVector, TScalar> FromVector(TVector v)
        => new(_field, _coordinates.Of(v).Select((c, i) => (ImmutableArray.Create(i), c)));

    /// <summary>The scalar $c$ (a 0-form).</summary>
    public ExteriorAlgebraElement<TVector, TScalar> FromScalar(TScalar c) => new(_field, [(ImmutableArray<int>.Empty, c)]);

    /// <summary>
    /// $v \wedge w = \sum_{i \lt j} (v_i w_j - v_j w_i)\, e_i \wedge e_j$; in particular $v \wedge v = 0$ and $v \wedge w = -w \wedge v$.
    /// </summary>
    public ExteriorAlgebraElement<TVector, TScalar> WedgeProduct(TVector v, TVector w) => FromVector(v).WedgeProduct(FromVector(w));

    /// <summary>The $k$-vector $v_1 \wedge \dots \wedge v_k$ (zero if the vectors are linearly dependent).</summary>
    public ExteriorAlgebraElement<TVector, TScalar> CreateKForm(params TVector[] vectors)
        => vectors.Aggregate(FromScalar(_field.One!), (acc, v) => acc.WedgeProduct(FromVector(v)));

    /// <summary>Dimension of the exterior algebra: $\dim \Lambda(V) = 2^n$.</summary>
    /// <exception cref="OverflowException">$2^n$ does not fit into an <c>int</c> ($n \ge 31$).</exception>
    public int TotalDimension => _coordinates.Dimension < 31 ? 1 << _coordinates.Dimension
        : throw new OverflowException($"2^{_coordinates.Dimension} does not fit into an int.");

    /// <summary>Dimension of the $k$-th graded component: $\dim \Lambda^k(V) = \binom{n}{k}$.</summary>
    public int GradedDimension(int k) => SymmetricAlgebra<TVector, TScalar>.Binomial(_coordinates.Dimension, k);
}

/// <summary>Element of an exterior algebra: a linear combination of basis blades $e_{i_1} \wedge \dots \wedge e_{i_k}$.</summary>
public class ExteriorAlgebraElement<TVector, TScalar> : BasisExpansion<TScalar>
    where TVector : IEquatable<TVector>
    where TScalar : IEquatable<TScalar>
{
    internal ExteriorAlgebraElement(IField<TScalar> field, IEnumerable<(ImmutableArray<int>, TScalar)> terms)
        : base(field, Normalize(field, terms), "∧") { }

    /// <summary>The zero element.</summary>
    public static ExteriorAlgebraElement<TVector, TScalar> Zero(IField<TScalar> field) => new(field, []);

    /// <summary>
    /// The coefficient of $e_{i_1} \wedge \dots \wedge e_{i_k}$ for any order of the indices: reordering to increasing order
    /// multiplies by the sign of the sorting permutation, repeated indices give 0.
    /// </summary>
    public TScalar Coefficient(params int[] indices)
    {
        var (sign, sorted) = SortSign(indices);
        if (sign == 0)
        {
            return Field.Zero;
        }

        var c = CoefficientOf([.. sorted]);
        return sign > 0 ? c : Field.AdditiveInverse(c);
    }

    /// <summary>
    /// The wedge product, bilinear and associative, with $e_I \wedge e_J = \operatorname{sgn}(\pi)\, e_{\pi(I J)}$ for the
    /// permutation $\pi$ sorting the concatenated indices, and $0$ if $I$ and $J$ share an index.
    /// </summary>
    public ExteriorAlgebraElement<TVector, TScalar> WedgeProduct(ExteriorAlgebraElement<TVector, TScalar> other)
        => new(Field, from a in RawTerms from b in other.RawTerms select (a.Word.AddRange(b.Word), Field.Multiply(a.Coefficient, b.Coefficient)));

    /// <summary>The sum of two elements.</summary>
    public ExteriorAlgebraElement<TVector, TScalar> Add(ExteriorAlgebraElement<TVector, TScalar> other)
        => new(Field, RawTerms.Concat(other.RawTerms));

    /// <summary>The scalar multiple $c\,\omega$.</summary>
    public ExteriorAlgebraElement<TVector, TScalar> Scale(TScalar c)
        => new(Field, RawTerms.Select(t => (t.Word, Field.Multiply(c, t.Coefficient))));

    private static IEnumerable<(ImmutableArray<int>, TScalar)> Normalize(IField<TScalar> field, IEnumerable<(ImmutableArray<int>, TScalar)> terms)
    {
        foreach (var (word, c) in terms)
        {
            var (sign, sorted) = SortSign([.. word]);
            if (sign == 0)
            {
                continue;
            }

            yield return ([.. sorted], sign > 0 ? c : field.AdditiveInverse(c));
        }
    }

    // sign of the sorting permutation (0 for a repeated index) and the sorted indices
    internal static (int Sign, int[] Sorted) SortSign(int[] indices)
    {
        var a = (int[])indices.Clone();
        int sign = 1;
        for (int i = 1; i < a.Length; i++)
        {
            for (int j = i; j > 0 && a[j - 1] >= a[j]; j--)
            {
                if (a[j - 1] == a[j])
                {
                    return (0, a);
                }

                (a[j - 1], a[j]) = (a[j], a[j - 1]);
                sign = -sign;
            }
        }

        return (sign, a);
    }
}

/// <summary>
/// The Clifford algebra $\mathrm{Cl}(V, Q)$: generated by $V$ with $v^2 = Q(v)$. Polarising, $vw + wv = P(v, w)$ with the polar
/// form $P(v, w) = Q(v + w) - Q(v) - Q(w)$, so in a basis $e_1, \dots, e_n$ the relations are $e_i^2 = Q(e_i)$ and
/// $e_j e_i = -e_i e_j + P(e_i, e_j)$ for $i \lt j$. The blades $e_{i_1} \cdots e_{i_k}$ with $i_1 \lt \dots \lt i_k$ form a
/// basis, so $\dim \mathrm{Cl}(V,Q) = 2^n$.
/// </summary>
/// <remarks>Products are brought to this normal form by rewriting: an adjacent pair $e_j e_i$ with $j \gt i$ becomes
/// $-e_i e_j + P(e_i, e_j)$, a repeated $e_i e_i$ becomes $Q(e_i)$. For an orthogonal basis ($P(e_i, e_j) = 0$) every product of
/// blades is a single signed blade; otherwise lower-grade terms appear. The polar form needs no division by 2, so any
/// characteristic is allowed.</remarks>
public class CliffordAlgebra<TVector, TScalar>
    where TVector : IEquatable<TVector>
    where TScalar : IEquatable<TScalar>
{
    private readonly IField<TScalar> _field;
    private readonly BasisCoordinates<TVector, TScalar> _coordinates;
    private readonly TScalar[] _squares;

    /// <summary>Creates $\mathrm{Cl}(V,Q)$ for any basis of <paramref name="vectorSpace"/> (orthogonal for $Q$ or not).</summary>
    public CliffordAlgebra(IVectorSpace<TVector, TScalar> vectorSpace, Func<TVector, TScalar> quadraticForm, IField<TScalar> field,
        Func<TVector, IReadOnlyList<TScalar>>? coordinates = null)
    {
        _field = field;
        _coordinates = new BasisCoordinates<TVector, TScalar>(vectorSpace, field, coordinates);
        var basis = _coordinates.Basis;
        _squares = basis.Select(quadraticForm).ToArray();
        int n = basis.Count;
        _polar = new TScalar[n, n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                _polar[i, j] = i == j
                    ? field.Add(_squares[i], _squares[i])
                    : field.Add(quadraticForm(vectorSpace.Add(basis[i], basis[j])), field.AdditiveInverse(field.Add(_squares[i], _squares[j])));
            }
        }
    }

    private readonly TScalar[,] _polar;

    /// <summary>The polar form $P(e_i, e_j) = Q(e_i + e_j) - Q(e_i) - Q(e_j)$ on the basis ($P(e_i, e_i) = 2Q(e_i)$).</summary>
    public TScalar PolarForm(int i, int j) => _polar[i, j];

    /// <summary>True if the basis is orthogonal for $Q$ ($P(e_i, e_j) = 0$ for $i \ne j$).</summary>
    public bool IsOrthogonalBasis
    {
        get
        {
            for (int i = 0; i < _squares.Length; i++)
            {
                for (int j = i + 1; j < _squares.Length; j++)
                {
                    if (!_polar[i, j].Equals(_field.Zero))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }

    /// <summary>The values $Q(e_i)$ of the quadratic form on the basis.</summary>
    public IReadOnlyList<TScalar> BasisSquares => _squares;

    /// <summary>The vector $v$ as a grade-1 element.</summary>
    public CliffordAlgebraElement<TVector, TScalar> FromVector(TVector v)
        => new(this, _coordinates.Of(v).Select((c, i) => (ImmutableArray.Create(i), c)));

    /// <summary>The scalar $c$ (grade 0).</summary>
    public CliffordAlgebraElement<TVector, TScalar> FromScalar(TScalar c) => new(this, [(ImmutableArray<int>.Empty, c)]);

    /// <summary>The Clifford product $v w$; $v v = Q(v)$ and $v w + w v = 2B(v,w)$ with the polar form $B$.</summary>
    public CliffordAlgebraElement<TVector, TScalar> CliffordProduct(TVector v, TVector w) => FromVector(v).Multiply(FromVector(w));

    /// <summary>Dimension of the Clifford algebra: $\dim \mathrm{Cl}(V) = 2^n$.</summary>
    /// <exception cref="OverflowException">$2^n$ does not fit into an <c>int</c> ($n \ge 31$).</exception>
    public int Dimension => _coordinates.Dimension < 31 ? 1 << _coordinates.Dimension
        : throw new OverflowException($"2^{_coordinates.Dimension} does not fit into an int.");

    /// <summary>
    /// The $\mathbb{Z}_2$-grading $\mathrm{Cl} = \mathrm{Cl}^{+} \oplus \mathrm{Cl}^{-}$ into even and odd blades:
    /// $\sum_{k \text{ even}} \binom{n}{k} = \sum_{k \text{ odd}} \binom{n}{k} = 2^{n-1}$ for $n \ge 1$ (and $(1, 0)$ for $n = 0$).
    /// </summary>
    public (int evenDimension, int oddDimension) GradedDimensions()
    {
        int n = _coordinates.Dimension;
        return n == 0 ? (1, 0) : (1 << (n - 1), 1 << (n - 1));
    }

    internal IField<TScalar> Field => _field;

    // product of two basis words in normal form: rewrite e_j e_i (j > i) = -e_i e_j + P(e_i, e_j) and e_i e_i = Q(e_i)
    internal IEnumerable<(ImmutableArray<int> Word, TScalar Coefficient)> BladeProduct(ImmutableArray<int> a, ImmutableArray<int> b, TScalar coefficient)
    {
        var pending = new Stack<(List<int> Word, TScalar Coefficient)>();
        pending.Push(([.. a, .. b], coefficient));
        while (pending.Count > 0)
        {
            var (word, c) = pending.Pop();
            if (c.Equals(_field.Zero))
            {
                continue;
            }

            int k = 0;
            while (k + 1 < word.Count && word[k] < word[k + 1])
            {
                k++;
            }

            if (k + 1 >= word.Count) { yield return ([.. word], c); continue; }
            int x = word[k], y = word[k + 1];
            if (x == y)
            {
                var shorter = new List<int>(word);
                shorter.RemoveRange(k, 2);
                pending.Push((shorter, _field.Multiply(c, _squares[x])));
                continue;
            }
            var swapped = new List<int>(word);
            (swapped[k], swapped[k + 1]) = (y, x);
            pending.Push((swapped, _field.AdditiveInverse(c)));
            var p = _polar[x, y];
            if (!p.Equals(_field.Zero))
            {
                var contracted = new List<int>(word);
                contracted.RemoveRange(k, 2);
                pending.Push((contracted, _field.Multiply(c, p)));
            }
        }
    }
}

/// <summary>Element of a Clifford algebra (multivector): a linear combination of basis blades.</summary>
public class CliffordAlgebraElement<TVector, TScalar> : BasisExpansion<TScalar>
    where TVector : IEquatable<TVector>
    where TScalar : IEquatable<TScalar>
{
    private readonly CliffordAlgebra<TVector, TScalar> _algebra;

    internal CliffordAlgebraElement(CliffordAlgebra<TVector, TScalar> algebra, IEnumerable<(ImmutableArray<int>, TScalar)> terms)
        : base(algebra.Field, terms.SelectMany(t => algebra.BladeProduct(ImmutableArray<int>.Empty, t.Item1, t.Item2)), "")
    {
        _algebra = algebra;
    }

    /// <summary>The highest grade of a non-zero blade (0 for scalars and zero).</summary>
    public int Grade => Degree;

    /// <summary>The Clifford product, extended bilinearly from the blade products.</summary>
    public CliffordAlgebraElement<TVector, TScalar> Multiply(CliffordAlgebraElement<TVector, TScalar> other)
        => new(_algebra, from a in RawTerms
                         from b in other.RawTerms
                         from t in _algebra.BladeProduct(a.Word, b.Word, Field.Multiply(a.Coefficient, b.Coefficient))
                         select t);

    /// <summary>The sum of two elements.</summary>
    public CliffordAlgebraElement<TVector, TScalar> Add(CliffordAlgebraElement<TVector, TScalar> other)
        => new(_algebra, RawTerms.Concat(other.RawTerms));
}

/// <summary>
/// Factory for creating common tensor constructions.
/// </summary>
public static class TensorFactory
{
    /// <summary>
    /// Creates the tensor product of two vector spaces.
    /// </summary>
    public static TensorProduct<TVector, TScalar> TensorProduct<TVector, TScalar>(
        IVectorSpace<TVector, TScalar> left,
        IVectorSpace<TVector, TScalar> right,
        IField<TScalar> field)
        where TVector : IEquatable<TVector>
        where TScalar : IEquatable<TScalar>
    {
        return new TensorProduct<TVector, TScalar>(left, right, field);
    }

    /// <summary>
    /// Creates the symmetric algebra (polynomial algebra).
    /// </summary>
    public static SymmetricAlgebra<TVector, TScalar> SymmetricAlgebra<TVector, TScalar>(
        IVectorSpace<TVector, TScalar> vectorSpace,
        IField<TScalar> field,
        Func<TVector, IReadOnlyList<TScalar>>? coordinates = null)
        where TVector : IEquatable<TVector>
        where TScalar : IEquatable<TScalar>
    {
        return new SymmetricAlgebra<TVector, TScalar>(vectorSpace, field, coordinates);
    }

    /// <summary>
    /// Creates the exterior algebra (Grassmann algebra).
    /// </summary>
    public static ExteriorAlgebra<TVector, TScalar> ExteriorAlgebra<TVector, TScalar>(
        IVectorSpace<TVector, TScalar> vectorSpace,
        IField<TScalar> field,
        Func<TVector, IReadOnlyList<TScalar>>? coordinates = null)
        where TVector : IEquatable<TVector>
        where TScalar : IEquatable<TScalar>
    {
        return new ExteriorAlgebra<TVector, TScalar>(vectorSpace, field, coordinates);
    }

    /// <summary>
    /// Creates a Clifford algebra with the given quadratic form.
    /// </summary>
    public static CliffordAlgebra<TVector, TScalar> CliffordAlgebra<TVector, TScalar>(
        IVectorSpace<TVector, TScalar> vectorSpace,
        Func<TVector, TScalar> quadraticForm,
        IField<TScalar> field,
        Func<TVector, IReadOnlyList<TScalar>>? coordinates = null)
        where TVector : IEquatable<TVector>
        where TScalar : IEquatable<TScalar>
    {
        return new CliffordAlgebra<TVector, TScalar>(vectorSpace, quadraticForm, field, coordinates);
    }
}

internal static class VectorSpaceExtensions
{
    /// <summary>
    /// Dimension of a vector space, failing clearly for infinite-dimensional spaces.
    /// </summary>
    internal static int FiniteDimension<TVector, TScalar>(IVectorSpace<TVector, TScalar> space)
        where TScalar : IEquatable<TScalar>
        => space.Dimension ?? throw new NotSupportedException("Operation requires a finite-dimensional vector space");
}
