#nullable enable

using System.Collections;
using System.Numerics;
using System.Numerics.Tensors;
using System.Runtime.CompilerServices;

namespace AxiomSharp.LinearAlgebra;

/// <summary>
/// A vector over any ring <typeparamref name="TElement"/> (see <see cref="Matrix{TElement}"/>), immutable.
/// <c>v * w</c> is the dot product, <c>v * s</c> the scalar multiple.
/// </summary>
/// <typeparam name="TElement">The component type.</typeparam>
[CollectionBuilder(typeof(VectorBuilder), nameof(VectorBuilder.Create))]
public sealed class Vector<TElement> : IEquatable<Vector<TElement>>, IEnumerable<TElement>
    where TElement : IAdditionOperators<TElement, TElement, TElement>, ISubtractionOperators<TElement, TElement, TElement>,
        IMultiplyOperators<TElement, TElement, TElement>, IUnaryNegationOperators<TElement, TElement>,
        IAdditiveIdentity<TElement, TElement>, IMultiplicativeIdentity<TElement, TElement>, IEqualityOperators<TElement, TElement, bool>
{
    private readonly TElement[] _d;

    private Vector(TElement[] data) => _d = data;

    internal static Vector<TElement> Wrap(TElement[] data) => new(data);

    /// <summary>A vector with the given components (copied).</summary>
    public Vector(params ReadOnlySpan<TElement> elements) => _d = elements.ToArray();

    /// <summary>Number of components.</summary>
    public int Dimension => _d.Length;

    /// <summary>The component <paramref name="index"/> (zero-based).</summary>
    public TElement this[int index] => _d[index];

    /// <summary>The components without copying.</summary>
    public ReadOnlySpan<TElement> AsSpan() => _d;

    /// <summary>The zero vector.</summary>
    public static Vector<TElement> Zero(int dimension) => new(Matrix<TElement>.ZeroArray(dimension));

    /// <summary>The unit vector $e_{\text{position}}$.</summary>
    public static Vector<TElement> Unit(int dimension, int position)
    {
        var d = Matrix<TElement>.ZeroArray(dimension);
        d[position] = TElement.MultiplicativeIdentity;
        return new(d);
    }

    /// <inheritdoc/>
    public IEnumerator<TElement> GetEnumerator() => ((IEnumerable<TElement>)_d).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => _d.GetEnumerator();

    /// <summary>Deconstruction of a 2D vector.</summary>
    public void Deconstruct(out TElement x, out TElement y)
    {
        if (Dimension != 2)
        {
            throw new InvalidOperationException("Vector is not 2-dimensional.");
        }

        (x, y) = (_d[0], _d[1]);
    }

    /// <summary>Deconstruction of a 3D vector.</summary>
    public void Deconstruct(out TElement x, out TElement y, out TElement z)
    {
        if (Dimension != 3)
        {
            throw new InvalidOperationException("Vector is not 3-dimensional.");
        }

        (x, y, z) = (_d[0], _d[1], _d[2]);
    }

    private void RequireSameDimension(Vector<TElement> o)
    {
        if (Dimension != o.Dimension)
        {
            throw new ArgumentException($"Dimensions differ: {Dimension} and {o.Dimension}.");
        }
    }

    /// <summary>$v + w$.</summary>
    public Vector<TElement> Add(Vector<TElement> other)
    {
        RequireSameDimension(other);
        var r = new TElement[_d.Length];
        TensorPrimitives.Add<TElement>(_d, other._d, r);
        return new(r);
    }

    /// <summary>$v - w$.</summary>
    public Vector<TElement> Subtract(Vector<TElement> other)
    {
        RequireSameDimension(other);
        var r = new TElement[_d.Length];
        TensorPrimitives.Subtract<TElement>(_d, other._d, r);
        return new(r);
    }

    /// <summary>$-v$.</summary>
    public Vector<TElement> Negate()
    {
        var r = new TElement[_d.Length];
        TensorPrimitives.Negate<TElement>(_d, r);
        return new(r);
    }

    /// <summary>$\lambda v$.</summary>
    public Vector<TElement> ScalarMultiply(TElement scalar)
    {
        var r = new TElement[_d.Length];
        TensorPrimitives.Multiply<TElement>(_d, scalar, r);
        return new(r);
    }

    /// <summary>The dot product $\sum v_i w_i$ (<see cref="TensorPrimitives.Dot{T}"/>).</summary>
    public TElement Dot(Vector<TElement> other)
    {
        RequireSameDimension(other);
        return TensorPrimitives.Dot<TElement>(_d, other._d);
    }

    /// <summary>The cross product of two 3D vectors.</summary>
    public Vector<TElement> Cross(Vector<TElement> o)
    {
        if (Dimension != 3 || o.Dimension != 3)
        {
            throw new InvalidOperationException("The cross product needs 3D vectors.");
        }

        return new([_d[1] * o._d[2] - _d[2] * o._d[1], _d[2] * o._d[0] - _d[0] * o._d[2], _d[0] * o._d[1] - _d[1] * o._d[0]]);
    }

    /// <summary>The vector as an $n \times 1$ matrix.</summary>
    public Matrix<TElement> ToColumnMatrix() => Matrix<TElement>.Create(Dimension, 1, _d);

    /// <summary>The vector as a $1 \times n$ matrix.</summary>
    public Matrix<TElement> ToRowMatrix() => Matrix<TElement>.Create(1, Dimension, _d);

    /// <summary>$v + w$.</summary>
    public static Vector<TElement> operator +(Vector<TElement> a, Vector<TElement> b) => a.Add(b);
    /// <summary>$v - w$.</summary>
    public static Vector<TElement> operator -(Vector<TElement> a, Vector<TElement> b) => a.Subtract(b);
    /// <summary>$-v$.</summary>
    public static Vector<TElement> operator -(Vector<TElement> a) => a.Negate();
    /// <summary>$\lambda v$.</summary>
    public static Vector<TElement> operator *(TElement s, Vector<TElement> v) => v.ScalarMultiply(s);
    /// <summary>$v \lambda$.</summary>
    public static Vector<TElement> operator *(Vector<TElement> v, TElement s) => v.ScalarMultiply(s);
    /// <summary>The dot product.</summary>
    public static TElement operator *(Vector<TElement> a, Vector<TElement> b) => a.Dot(b);
    /// <summary>Component-wise equality.</summary>
    public static bool operator ==(Vector<TElement>? a, Vector<TElement>? b) => a is null ? b is null : a.Equals(b);
    /// <summary>Component-wise inequality.</summary>
    public static bool operator !=(Vector<TElement>? a, Vector<TElement>? b) => !(a == b);

    /// <inheritdoc/>
    public bool Equals(Vector<TElement>? other)
    {
        if (other is null || Dimension != other.Dimension)
        {
            return false;
        }

        for (int i = 0; i < _d.Length; i++)
        {
            if (!(_d[i] == other._d[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Vector<TElement> v && Equals(v);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        var h = new HashCode();
        foreach (var x in _d)
        {
            h.Add(x);
        }

        return h.ToHashCode();
    }

    /// <summary>The components in brackets, e.g. <c>[1, 2, 3]</c> (the literal form).</summary>
    public override string ToString() => "[" + string.Join(", ", _d) + "]";
}
