#nullable enable

namespace AxiomSharp.Core.Compilation;

/// <summary>A user function on a whole block: <paramref name="results"/> has the length of <paramref name="arguments"/>.</summary>
public delegate void NumericBlockFunction<T>(ReadOnlySpan<T> arguments, Span<T> results)
    where T : INumber<T>;

/// <summary>The floating-point version of a function: for single calls and optionally for blocks.</summary>
internal sealed record NumericKernel<T>(Func<T, T> Scalar, NumericBlockFunction<T>? Block)
    where T : INumber<T>;
