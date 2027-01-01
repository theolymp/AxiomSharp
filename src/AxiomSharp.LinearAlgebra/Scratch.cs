using System.Buffers;
using System.Runtime.CompilerServices;

namespace AxiomSharp.LinearAlgebra;

// a pooled working array: at least Length long, with arbitrary contents, cleared on return when it holds references
internal readonly struct Scratch<T>(int length) : IDisposable
{
    public T[] Array { get; } = ArrayPool<T>.Shared.Rent(length);

    public void Dispose() => ArrayPool<T>.Shared.Return(Array, RuntimeHelpers.IsReferenceOrContainsReferences<T>());
}
