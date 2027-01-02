# Compiled functions

Two forms of `Compile` turn an expression into a function of positional arguments.

| You need | Use | Arithmetic |
|---|---|---|
| exact results, proofs, further symbolic work | `expr.Compile(x, y)` | exact fractions; irrational values with the guaranteed accuracy of `Evaluate` |
| speed where rounded results are enough | `expr.Compile<double>(x, y)` (`float`, `Half`) | that of the type |
| decimal results for arithmetic, such as amounts of money | `expr.Compile<decimal>(x, y)` | 28 to 29 significant digits |

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#CompileDouble)]

## What the type changes

The expression is not simplified or reordered. Constant parts are evaluated exactly and rounded once, so
$\frac1{10}+\frac15$ becomes the nearest `double` of $\frac3{10}$. Everything that depends on a parameter is computed
in the type, so results carry rounding errors and no case throws:

| Case | Result |
|---|---|
| $x/0$ | infinity with the sign of $x$ (and of the zero); $0/0$ is NaN |
| logarithm of a negative number, `sqrt` of a negative number | NaN |
| $\ln 0$ | $-\infty$ |
| $0^0$, $x^0$ | $1$ |
| $x^{p/q}$ with odd $q$, $x<0$ | the real root, as in exact evaluation |
| $x^{p/q}$ with even $q$, $x<0$ | NaN |
| `sign`, `kronecker` of NaN | NaN |
| `arccot` | value in $(0,\pi)$ |

Integer exponents up to $\pm32$ are computed by repeated multiplication, a division by a power of two as a
multiplication (both give the same value as the division). `log` is the natural logarithm.

### Decimal

`Compile<decimal>` supports $+$, $-$, $\cdot$, $/$, powers with a constant integer exponent, `abs` and `sign`. It is
interpreted, and the compile options have no effect. Exact constant parts, such as $\frac13$ or $\sqrt2$, are rounded once
to the nearest `decimal`. Every other function of a parameter, and every other power, throws `NotSupportedException` at
compile time naming the function; so do recursions. Calls do not allocate. Unlike the binary types, `decimal` has no
infinity and no NaN:

| Case | Result |
|---|---|
| $x/0$, $0/0$, $0^{-n}$ | `DivideByZeroException` |
| a value beyond $\pm7.9\cdot10^{28}$, also an intermediate one or a constant | `OverflowException` |
| a value below $10^{-28}$ | rounded to $0$ (so a later division by it throws) |

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#CompileDecimal)]

`abs` and `sign` are function expressions; there is no `min` or `max` expression to compile.

## The Fast option

Nothing that changes a result happens unless it is asked for. `NumericCompileOptions.Fast` (or its single switches)
allows:

| Switch | Effect | What may differ |
|---|---|---|
| `FusedMultiplyAdd` | product and sum in one instruction | rounded once instead of twice |
| `Horner` | a polynomial in the only parameter in Horner form, coefficients exact | rounding, NaN instead of an infinity for infinite arguments, cancelled factors are no longer evaluated |
| `ReciprocalDivision` | $x/c$ as $x\cdot\frac1c$ | the last bit |

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#CompileFast)]

Near a root of a polynomial the relative error can be large in every form; use exact evaluation where that matters.

## Where double loses digits

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#CompileCancellation)]

## Value and gradient

`AxiomSharp.Calculus` compiles a function and its symbolic partial derivatives into one function with shared parts:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#CompileGradient)]

## Functions

The elementary functions are built in, and with `AxiomSharp.Calculus` also `heaviside`, `step`, `rect` and
`kronecker`. A user function needs its own floating-point version, registered globally with
`FunctionRegistry.RegisterNumeric<T>` or per context with `WithNumericFunction<T>`, optionally with a block form:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#CompileUserFunction)]

Without it, compiling a call that depends on a parameter throws `NotSupportedException`; a constant call is
evaluated exactly and rounded. Registering the exact function again removes the floating-point version.

## Calls

One to three arguments have their own `Invoke` overloads and delegates (`ToFunc1`, `ToFunc2`, `ToFunc3`). No call
allocates, and a compiled function may be used from several threads. Compile once and call often: compiling inside a
loop costs far more than the calls.

## Compiled form for single calls

A function starts on an interpreter. After 64 single calls (`Invoke` or a delegate) the same instructions are turned
into a dynamic method, built once, with fully optimised code; the results are the same bit by bit as before. In a real-time
path call `Prepare()` beforehand, so that no later call pays for the compilation. `ToFunc1`, `ToFunc2` and `ToFunc3`
prepare as well.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#CompilePrepare)]

`Prepare` runs the function once with zeros for all arguments, so that everything it calls is compiled; a registered user
function is therefore called once. The interpreter stays in use under NativeAOT
(`RuntimeFeature.IsDynamicCodeCompiled` is false) and for programs of more than 2000 instructions, where the JIT
compiler gives up optimising and the compiled form is no faster. Without `Prepare` the 65th call takes as long as the
compilation and allocates; after `Prepare`, `Invoke` allocates nothing (programs that stay interpreted and need more
than 256 registers allocate once per thread).

## Recursions

`CompiledRecursion<T>` compiles a recursion with state. In state form it has inputs, parameters, states with initial
values and next-state expressions, and one or several outputs; all next states and outputs are computed from the old
states. `Start()` returns a running instance with its own state, and prepares the compiled form.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#Recursion)]

A difference equation $y_n = f(x_n, x_{n-1}, \dots, y_{n-1}, \dots)$ is written with `SampleSequence` (`x[0]` is
$x_n$, `x[k]` is $x_{n-k}$) and turned into states that hold the past samples (direct form I); past values start at zero
unless listed.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#RecursionDifference)]

| Member | Meaning |
|---|---|
| `Next(x)`, `Next(x, y)`, `Next()` | one sample, one output |
| `Next(inputs, outputs)` | one sample of several inputs and outputs |
| `Process(input, output)` | a block of one input and one output, also in place |
| `ProcessPlanar(inputs, outputs, count, stride)` | a block of several planes |
| `Set(parameter, value)`, `Set((a, 1.0), (b, 2.0))` | publishes a new parameter snapshot, from any thread |
| `Ramp(parameter, value, samples)`, `Ramp(samples, (a, 1.0), (b, 2.0))` | the same, reached linearly over that many samples |
| `Reset()` | initial state, parameters keep their values (a ramp jumps to its end) |

Block and single calls give exactly the same values. Real-time rules: after `Start()`, `Next` and `Process` allocate
nothing and take no locks (a program that stays interpreted and needs more than 256 registers allocates once per
thread). `Set` allocates on the calling side; the processing thread reads the snapshot once per `Next` or `Process`
call, so values set together are never seen mixed. An instance belongs to one processing thread. A state below the
smallest normal number of the type is set to zero, so that feedback never runs on slow subnormal numbers; an infinite or
NaN state stays until `Reset()`. With `AxiomSharp.Streaming`, `AsBlockProcessor()` gives an `IBlockProcessor<T>`.

A step in a gain or a coefficient is heard as a click. `Ramp` moves the value in equal steps instead: the last of the
given samples uses exactly the new value, and the positions are counted in samples, so the block size does not change
them. The ramp starts from the value in use when the processing thread picks the change up. A later `Set` or `Ramp` of
the same parameter replaces it; other parameters are not disturbed. The values must be finite (`Set` accepts any). The
steps are linear in each parameter, which does not guarantee that a recursive filter stays stable on the way or free of
transients. Like `Set`, `Ramp` allocates on the calling side only.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#RecursionRamp)]

### Latency

Measured on 2026-12-29 with `dotnet run -c Release -f net10.0 -- latency` in `benchmarks/AxiomSharp.Benchmarks`
(AMD Threadripper 7960X workstation, WSL2 limited to 20 threads, .NET 10.0.15, `DOTNET_TieredCompilation=0`, one million
calls in `double`, two runs). The machine was busy with other work (load average above 20). Each time includes reading the
timer, which alone costs 20 ns.

| Call | p50 | p99 | max |
|---|---|---|---|
| one-pole low-pass, one sample | 30 ns | 40–41 ns | 0.06–0.25 ms |
| one-pole low-pass, block of 64 | 0.51–0.52 µs | 1.4–1.9 µs | 6.9–8.7 ms |
| Chebyshev low-pass of order 8, one sample | 40 ns | 60 ns | 0.08–1.2 ms |
| Chebyshev low-pass of order 8, block of 64 | 1.0 µs | 2.5 µs | 2.6–5.8 ms |

No garbage collection occurred during the measured calls. The maxima are preemptions by the operating system (the bare timer
reaches 0.2 ms too): an ordinary desktop system gives no real-time guarantee, so size audio or control buffers for them.

## C# source

`ToCSharp(className, namespaceName)` on a `CompiledFunction<T>` or a `CompiledRecursion<T>` writes the bound program as
one C# file (C# 13 or lower) without any reference to AxiomSharp: constants are written as values, one statement per
instruction, and only the helper methods that are used. Add the file to a project, for example to publish with NativeAOT,
where the library itself stays on the interpreter. The same program gives the same text.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#CompileToCSharp)]

| Compiled | Generated |
|---|---|
| function with one output | `public static class` with `T Evaluate(T x, ...)` |
| function with several outputs | `static void Evaluate(ReadOnlySpan<T> arguments, Span<T> results)` |
| recursion | `public sealed partial class`: `Next`, `Process` (at most one input and one output), `Reset`, one property per parameter |

The generated code gives the same bits as `Invoke`, `InvokeInto`, `Next` and `Process` of the compiled object on the same
operating system, architecture and runtime, apart from the sign and payload of a NaN. It is not compared with
`InvokeBlock`, whose vectorised functions may differ in the last bits. The elementary functions come from the runtime
and the operating system, so another platform may round them differently. Options such as `NumericCompileOptions.Fast`
are part of the program and therefore of the text.

A parameter property is set between calls, on the thread that runs the recursion; there are no thread-safe snapshots and
no ramps. Subnormal states are set to zero as in `RunningRecursion<T>`. Names become C# identifiers: `y[n-1]` is
`y_n_1`, subscript digits become digits, keywords are written with `@`, and clashes get a number.

`ToCSharp` throws `NotSupportedException` for `decimal`, for user functions (they are delegates; this includes
`heaviside`, `step` and `rect` of Calculus), for more than 10000 instructions, and for an odd root whose exponent rounds
to zero in the type (its result for a NaN argument would not be reproducible). The file is one method: from a few thousand
instructions on the JIT compiler needs noticeably long for it and optimises less, which does not change results.
NativeAOT compiles it at publish time.

## Blocks

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/EvaluationExamples.cs#CompileBlock)]

`InvokeBlock` works in chunks of 256 values with vector instructions and allocates nothing after the first call. The
input and the result are the same memory or do not overlap. What depends only on the fixed parameters is computed once
per block. `InvokePlanar` takes several varying parameters and writes several outputs: parameter `k` and output `k`
start at `k * stride`. Vectorised elementary functions may differ from the single call in the last few bits, and
early in a process, while the runtime is still recompiling them, from one call to the next.

Calling `Invoke` for every value is right when each value is needed at once or depends on the previous result
(feedback, control loops, sensors); when the whole block is already there, `InvokeBlock` is the better call.

## Measured times

Nanoseconds per value, measured on 2026-12-28 with .NET 10.0.15 on an AMD Ryzen Threadripper 7960X under WSL2 (AVX2,
four `double` per vector), tiered compilation off, best of many runs on a machine that was busy with other work: read
them as orders of magnitude. "Single" is one `Invoke` per value, "block" is `InvokeBlock` with 4096 values. The last
columns are handwritten code: a scalar method, and a block loop with `TensorPrimitives`.

| Function, type | single | block | block, `Fast` | by hand, single | by hand, vectorised |
|---|---:|---:|---:|---:|---:|
| $2x^3-3x^2+\frac x2+1$, `double` | 21 | 0.96 | 0.82 | 2.5 | 0.70 |
| the same, `float` | 19 | 0.80 | 0.63 | 2.5 | 0.39 |
| $\sin(3x)\,e^{-x/4}(x^2+1)$, `double` | 34 | 6.5 | 6.3 | 12 | 5.6 |
| the same, `float` | 27 | 2.4 | 2.1 | 12 | 3.1 |

The "single" column is that of the interpreter. Exact evaluation of the second function takes about 8 µs for one value.

The compiled form for single calls, measured on 2026-12-29 on the same machine (same settings and benchmark program):

| Function, type | interpreted | `Invoke` | `ToFunc1` | by hand |
|---|---:|---:|---:|---:|
| $2x^3-3x^2+\frac x2+1$, `double` | 21 | 7.1 | 2.5 | 2.5 |
| the same, `float` | 19 | 8.9 | 2.5 | 2.5 |
| $\sin(3x)\,e^{-x/4}(x^2+1)$, `double` | 34 | 15 | 12 | 12 |
| the same, `float` | 27 | 12 | 9.0 | 6.7 |

`Compile<double>` of these two functions took 7 and 10 µs, together with `Prepare` 75 and 164 µs. A sum of products
with about 100 instructions is built in 0.3 ms, one with 1000 in 3 ms and one with 2000 in 6 ms; per call it is then
about 2.7 times faster than interpreted. Timed one by one after warm-up (including the timer itself), single calls had a
median of 20 to 50 ns and a 99th percentile of 30 to 60 ns; the largest values, several milliseconds, come from the
operating system and runtime and appear for handwritten code as well.

## Common mistakes

* `Compile` inside a loop: compile once, keep the function.
* `Invoke` for every element of an array that is already there: use `InvokeBlock`.
* Converting to `double` before the exact work (differentiation, simplification, solving) is finished: do that on the
  expression and compile the result.
