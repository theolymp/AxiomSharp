# Rules for Fast, Modern C#

These rules apply to new code and to code that is changed anyway. Correct results come first, then a clear interface, then speed.
Rewriting code that runs once gains nothing: measure allocated bytes and time before and after, and keep the change only if it shows.

The numbers come from a small program on .NET 10.0.16 and 11.0.1 (x64, best of nine runs, the machine was busy). They show orders of
magnitude, not exact factors.

## Which type

| Use | For |
|---|---|
| `readonly record struct` | small values without identity, created often, up to about four machine words: points, pairs, bounds, numbers |
| `sealed record` | results with many parts, with steps, or with text; anything shared by reference |
| `sealed class` | state that changes, caches, builders, objects whose identity matters |
| `ref struct` | a view of a span during one call |

- Two doubles as a record struct: 5 ns and 0 bytes; as a record class: 13 to 15 ns and 32 bytes.
- At 80 bytes the struct no longer gains time reliably. Pass structs above four words with `in`, or use a class.
- A public struct always has a `default` value. It must be valid, or the type stays a class. `default(Rational)` is 0, for example.
- Changing a public type between class and struct breaks callers. It needs an entry under "Breaking changes".
- Expression nodes stay classes: trees share their parts, and a struct cannot contain itself.
- Classes and records are `sealed` unless they are meant as a base.

## Arrays and buffers

| Situation | Use |
|---|---|
| input that is only read | `ReadOnlySpan<T>`, and `params ReadOnlySpan<T>` for lists of arguments |
| output the caller provides | `Span<T>` as the last parameter, next to a method that returns a new object |
| data kept in an immutable object | `ImmutableArray<T>`: as fast as an array in a loop (632 to 612 ns for 1000 elements) |
| data that lives across `await` or in a field as a slice | `ReadOnlyMemory<T>` |
| fixed small length | `new T[8]` in a local, or `InlineArray2<T>` to `InlineArray16<T>` as part of a struct |
| variable length with a small bound | `stackalloc` up to 512 bytes, otherwise `ArrayPool<T>` with `try`/`finally` |
| constant tables of primitive numbers | `static ReadOnlySpan<double> Table => [...]` |

- No `T[]` in new public properties: callers could change the content, and records would compare the reference instead of the values.
- A local array of constant small length that does not leave the method costs nothing since .NET 10: `new double[8]`, `new double[64]` and
  `new Rational[4]` allocate 0 bytes. `new double[100]` allocates 824 bytes, `new double[n]` always allocates.
- `stackalloc` works only for types without references. `Rational` holds a `BigInteger` and cannot be used; pool such arrays and clear them on return.
- Never `stackalloc` in a loop, in a recursion, or with a length that was not checked. The stack in the browser is small.
- No `ToList` or `ToArray` only to loop over the result.

## Loops, LINQ and SIMD

1. First look for a method that exists: `TensorPrimitives`, `MemoryExtensions`, `BitOperations`. The dot product of 1000 doubles takes 89 ns with
   `TensorPrimitives` and 633 ns in a loop.
2. `Vector128`, `Vector256` and `Vector512` by hand only where no such method exists and a measurement asks for it. Always with a scalar rest, a test that
   compares both paths, and a specification in `tools/prove` for primitive kernels. `Vector128` is the width that WebAssembly offers.
3. SIMD changes the order of floating-point additions and thus the last digits. Results that are promised bit for bit, and error bounds, need the
   scalar order or a bound that covers both.
4. Exact numbers do not fit into SIMD lanes. They become faster with common denominators, word-sized paths and fewer intermediate reductions.
5. LINQ is fine where code runs once. In a loop that runs per sample, per frame or per slider move use `foreach` over a span: four to seven times faster in the test.

## Language features

- `extension(T x) { ... }` blocks for short forms, also for properties, static members and operators.
- `field` instead of a written backing field, for checks and for lazy values: `get => field ??= Compute();`.
- `operator +=` as an instance method for buffers and accumulators that own their memory: ten additions of 1000 doubles allocate 8 kB instead of 80 kB. Never on
  immutable types, where `a += b` must not change other references to the same object.
- Arrays convert to spans implicitly, also as receivers of extension methods. Check calls with `null`, `[..]` and arrays when a span overload joins an array overload.
- `static` lambdas, or a state argument, in hot paths. The closure object is still allocated, even when the delegate is not.
- `allows ref struct` on type parameters that only pass values through; static abstract members and struct type arguments for kernels without virtual calls.
- `FrozenDictionary` and `FrozenSet` for tables that are built once and read often.
- C# 14 is the limit for shared code; newer features only under `#if NET11_0_OR_GREATER`.

## Proof of a change

A change for speed needs the same results in all existing tests, a test with an upper bound for the allocated bytes, and the numbers before and after in the
commit or in [Performance](performance.md).
