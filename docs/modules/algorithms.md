# Algorithms

`AxiomSharp.Algorithms` holds fast general algorithms on spans. It needs no other package. It contains a **vectorised sorting network** for
numbers, about forty **comparison sorts** for any type, **radix, bucket and fractal sorts** for numbers and sorts for strings.

```csharp
using AxiomSharp.Algorithms;
```

## Sorting networks

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AlgorithmsExamples.cs#Sorting)]

A sorting network is a fixed list of *comparators*. A comparator $(i, j)$ with $i \lt j$ replaces $x_i, x_j$ by $\min(x_i, x_j), \max(x_i, x_j)$. The
list depends only on the number of elements, so there are no branches on the values, nothing for the processor to predict wrongly, and sorted, random and
adversarial input take the same time. One vector instruction executes 4 to 16 comparators.

<xref:AxiomSharp.Algorithms.NetworkSort> works in these steps, with $W$ elements in a vector:

1. Blocks of $W$ vectors are loaded as a square matrix, its columns are sorted by a small network (60 comparators for 16 rows), and the matrix is transposed:
   every vector is sorted.
2. Two sorted runs of length $m$ are merged by a *bitonic merge*: the comparators $(i,\ 2m-1-i)$ leave two halves, every element of the first being at most as
   large as every element of the second; comparators at the distances $\frac m2, \frac m4, \dots, 1$ sort each half.
3. The merges run depth first, so that small runs stay in the cache, and two distances are done in one pass.

Altogether this takes $O(n\log^2 n)$ comparisons. All comparators move the smaller element to the lower index. Therefore an input of any length behaves as if it
were filled up with $+\infty$ to a power of two, and comparators beyond the end are left out.

By the *0-1 principle* a network that sorts every sequence of zeros and ones sorts every sequence. The tests use this: all patterns up to 16 elements
and random ones beyond, for every vector width.

| Member | Result |
|---|---|
| `Sort(values)`, `SortDescending(values)` | sorted in place |
| `Sort(values, comparer)`, `SortDescending(values, comparer)` | sorted in place by an `IComparer<T>` |
| `Sort(keys, items)` | the items move along with their keys, equal keys keep their order |
| `ArgSort(values)` | the stable permutation $p$ with $x_{p_0} \le x_{p_1} \le \dots$ |
| `Smallest(values, k)`, `Largest(values, k)` | the $k$ best values in order, $O(n\log^2 k)$ comparisons; the input stays unchanged |
| `ArgSort(values, comparer)`, `Smallest(values, k, comparer)`, `Largest(values, k, comparer)` | the same with a comparer, for any type |
| `IsSupported<T>()` | whether the element type is supported |

Supported are all integer types from 8 to 64 bits, `Int128`, `UInt128`, `char`, `Half`, `float` and `double`, and `decimal` (scalar sort). Floating-point numbers follow the IEEE 754 total order: negative NaN
(`double.NaN` in .NET), $-\infty$, negative numbers, $-0$, $+0$, positive numbers, $+\infty$, positive NaN. This agrees with `Array.Sort`, except that
`Array.Sort` treats $-0$ and $+0$ as equal and puts every NaN first.

Any other type, for example `Rational`, is sorted with a comparer: `NetworkSort.Sort(values, comparer)`, `SortDescending`, `ArgSort`, `Smallest` and `Largest` take an `IComparer<T>`
(here `Comparer<Rational>.Default`). These run a scalar network, so they make $O(n\log^2 n)$ calls of the comparer and use no vector instructions. `ArgSort` with a comparer
is stable; `Sort` with a comparer is not.

### Speed

Time for random numbers on an AMD Ryzen Threadripper 7960X (AVX-512), .NET 11, one thread, best of several runs:

| Task | $n = 10^4$ | $n = 10^6$ | $n = 10^7$ |
|---|---|---|---|
| `Array.Sort`, `int` | 253 µs | 44 ms | 526 ms |
| `NetworkSort.Sort`, `int` | 32 µs | 6.0 ms | 122 ms |
| `Array.Sort`, `double` | 371 µs | 61 ms | 759 ms |
| `NetworkSort.Sort`, `double` | 72 µs | 13 ms | 195 ms |
| `Array.Sort(keys, items)`, `double` | 404 µs | 68 ms | 838 ms |
| `NetworkSort.ArgSort`, `double` | 172 µs | 34 ms | 534 ms |
| `NetworkSort.Largest`, 100 values, `double` | 45 µs | 6.3 ms | 32 ms |

`SortBenchmarks` in `benchmarks/AxiomSharp.Benchmarks` repeats the measurement. For input that is already nearly sorted `Array.Sort` can be the better choice,
because it profits from the order and the network does not.

## Comparison sorts

<xref:AxiomSharp.Algorithms.SortAlgorithm> holds the well-known sorting algorithms as objects, from bubble sort to the algorithms in the standard libraries of
Python, Java and Rust. They sort every type with an order, take an `IComparer<T>`, and know their properties:

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AlgorithmsExamples.cs#SortAlgorithms)]

A *stable* algorithm keeps the order of equal elements. *In place* means at most $O(\log n)$ additional memory. The last columns give the growth of the number of
steps. Every algorithm that only compares needs at least $\log_2 n! \approx n\log_2 n - 1.44\,n$ comparisons in the worst case.

| Algorithm | `SortAlgorithm.` | Stable | In place | Best | Average | Worst |
|---|---|---|---|---|---|---|
| Bubble sort | `Bubble` | yes | yes | $n$ | $n^2$ | $n^2$ |
| Cocktail shaker sort | `Cocktail` | yes | yes | $n$ | $n^2$ | $n^2$ |
| Odd-even sort | `OddEven` | yes | yes | $n$ | $n^2$ | $n^2$ |
| Comb sort | `Comb` | no | yes | $n \log n$ | $n^2$ | $n^2$ |
| Gnome sort | `Gnome` | yes | yes | $n$ | $n^2$ | $n^2$ |
| Insertion sort | `Insertion` | yes | yes | $n$ | $n^2$ | $n^2$ |
| Binary insertion sort | `BinaryInsertion` | yes | yes | $n \log n$ | $n^2$ | $n^2$ |
| Shellsort | `Shell` | no | yes | $n \log n$ | $n^{4/3}$ | $n^2$ |
| Library sort | `Library` | yes | no | $n \log n$ | $n \log n$ | $n^2$ |
| Selection sort | `Selection` | no | yes | $n^2$ | $n^2$ | $n^2$ |
| Cycle sort | `Cycle` | no | yes | $n^2$ | $n^2$ | $n^2$ |
| Pancake sort | `Pancake` | no | yes | $n^2$ | $n^2$ | $n^2$ |
| Merge sort | `Merge` | yes | no | $n \log n$ | $n \log n$ | $n \log n$ |
| Bottom-up merge sort | `BottomUpMerge` | yes | no | $n \log n$ | $n \log n$ | $n \log n$ |
| Natural merge sort | `NaturalMerge` | yes | no | $n$ | $n \log n$ | $n \log n$ |
| In-place merge sort | `InPlaceMerge` | yes | yes | $n \log n$ | $n \log^2 n$ | $n \log^2 n$ |
| Timsort | `Tim` | yes | no | $n$ | $n \log n$ | $n \log n$ |
| Powersort | `Power` | yes | no | $n$ | $n \log n$ | $n \log n$ |
| Driftsort | `Drift` | yes | no | $n$ | $n \log n$ | $n \log n$ |
| Strand sort | `Strand` | yes | no | $n$ | $n^2$ | $n^2$ |
| Patience sort | `Patience` | no | no | $n$ | $n \log n$ | $n \log n$ |
| Parallel merge sort | `ParallelMerge` | yes | no | $n \log n$ | $n \log n$ | $n \log n$ |
| Quicksort | `Quick` | no | yes | $n \log n$ | $n \log n$ | $n^2$ |
| Three-way quicksort | `ThreeWayQuick` | no | yes | $n$ | $n \log n$ | $n^2$ |
| Dual-pivot quicksort | `DualPivotQuick` | no | no | $n$ | $n \log n$ | $n^2$ |
| Introsort | `Intro` | no | yes | $n \log n$ | $n \log n$ | $n \log n$ |
| Pattern-defeating quicksort | `PatternDefeatingQuick` | no | yes | $n$ | $n \log n$ | $n \log n$ |
| Parallel sample sort | `Sample` | no | no | $n \log n$ | $n \log n$ | $n \log n$ |
| Heapsort | `Heap` | no | yes | $n \log n$ | $n \log n$ | $n \log n$ |
| Bottom-up heapsort | `BottomUpHeap` | no | yes | $n \log n$ | $n \log n$ | $n \log n$ |
| Smoothsort | `Smooth` | no | yes | $n$ | $n \log n$ | $n \log n$ |
| Tree sort (splay tree) | `Tree` | yes | no | $n$ | $n \log n$ | $n \log n$ |
| Tournament sort | `Tournament` | yes | no | $n \log n$ | $n \log n$ | $n \log n$ |
| Bitonic sort | `Bitonic` | no | yes | $n \log^2 n$ | $n \log^2 n$ | $n \log^2 n$ |
| Odd-even merge sort | `OddEvenMerge` | no | yes | $n \log^2 n$ | $n \log^2 n$ | $n \log^2 n$ |
| Stooge sort | `Stooge` | no | yes | $n^{2.71}$ | $n^{2.71}$ | $n^{2.71}$ |
| Bogosort | `Bogo` | no | yes | $n$ | $n \cdot n!$ | $\infty$ |

Which one to take:

* **Objects, or order must be kept:** `Tim`, `Power` or `Drift`. They find parts that are already sorted and only merge them.
* **No additional memory:** `PatternDefeatingQuick`, or `InPlaceMerge` if it has to be stable.
* **A handful of elements:** `Insertion`; the fast algorithms use it for their small parts.
* **Expensive exchanges:** `Cycle` writes every element at most once.
* **Many cores:** `Sample` for speed, `ParallelMerge` for a stable result. The comparer is then called from several threads.

`SortAlgorithm.All` lists all algorithms except bogosort, for example to compare them. `Bitonic` and `OddEvenMerge` are sorting networks for any type; for numbers
`NetworkSort` runs such a network with vector instructions.

## Sorting without comparisons

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AlgorithmsExamples.cs#DistributionSorts)]

The digits of a number already tell where it belongs. <xref:AxiomSharp.Algorithms.DistributionSort> uses this for the number types of `NetworkSort` and sorts them in the
same total order. With $n$ numbers whose range has $p$ bits:

| Method | Idea | Steps |
|---|---|---|
| `Counting` | a counter for every possible value | $n + 2^p$ |
| `Radix` | byte by byte from the lowest one, stable, also with items | $n \cdot p$ |
| `AmericanFlag` | byte by byte from the highest one, in place | $n \cdot p$ |
| `Bucket` | as many buckets as elements over the range | $n$ for evenly spread numbers |
| `Flash` | buckets in place, the numbers move along the cycles of the permutation | $n$ for evenly spread numbers |
| `Learned` | the buckets follow a distribution function learned from a sample | $n$ for most distributions |
| `Fractal` | compressed histogram: the bin replaces the leading $\log_2 n$ bits of a number | $n$, if at most $\log_2 n$ bits remain |

All methods sort `Int128` and `UInt128`. If the values span at most $2^{64}$, a method works on their offsets from the smallest one. For a wider range
`Radix` makes a stable pass over the low 64 bits and then one over the high 64 bits, the other methods use this radix sort too, and `Counting` throws.
Types without digits, such as `Rational`, have no distribution sort; use the comparer overloads of `NetworkSort`.

`Fractal` follows the idea of *FractalSort* (M. Dang'ana, [FractalSortCPU](https://arxiv.org/abs/2605.10390), 2026). The histogram is one level of a binary tree over
the leading bits of the numbers. Because the bin already says what the leading bits are, only the remaining bits are stored, for `int` usually 16 instead of 32. That halves the
memory traffic; the bins are sorted with `NetworkSort`, and the numbers are put together again. For 16-bit numbers nothing remains, and the histogram alone gives the
result. This is an independent implementation on one thread; the parallel batches of the paper are not included.

## Sorting strings

<xref:AxiomSharp.Algorithms.StringSort> reads common beginnings only once: `Multikey` is three-way quicksort on one character at a time, `BurstTrie` (*burstsort*) puts the strings into a
tree over their first characters. Both give the order of `StringComparer.Ordinal`.

## Suffix arrays

`SuffixArray.Of` sorts all suffixes of a string or of a span of comparable symbols. The symbols are numbered in their order
($O(n \log n)$) and the numbers are sorted by induced sorting in linear time. The array gives the common prefixes of
neighbouring suffixes (`CommonPrefixes`), all `Occurrences` of a pattern by binary search, the number of
`DistinctSubstrings`, the `LongestRepeated` block; `SuffixArray.LongestCommon` compares two texts and
`BurrowsWheeler.Transform` and `Invert` go to the transform and back.

[!code-csharp[](../../tests/AxiomSharp.Docs.Tests/AlgorithmsExamples.cs#SuffixArrays)]

Against `Array.Sort` of the suffixes with span comparison (.NET 10, one machine, best of 5; the plain sort includes no
numbering of symbols and no further arrays):

| Text | Induced sorting | Sorting suffixes directly |
|---|---|---|
| random, 4 letters, $10^5$ | 14 ms | 16 ms |
| random, 26 letters, $10^5$ | 17 ms | 14 ms |
| random, 4 letters, $10^6$ | 66 ms | 200 ms |
| `abab…`, $10^4$ | 0.3 ms | 17 ms |
| `abab…`, $4 \cdot 10^4$ | 1.3 ms | 346 ms |

On short random texts two suffixes differ after a few letters, and the direct sort is as fast. It becomes quadratic on
repetitive texts, which induced sorting does not.

## Speed of the algorithms

Milliseconds for $10^6$ `int` values on an AMD Ryzen Threadripper 7960X, .NET 11, best of several runs. *Few values*: only 16 different numbers. *Nearly
sorted*: every hundredth number is random.

| Algorithm | Random | Few values | Nearly sorted | Sorted |
|---|---|---|---|---|
| `Array.Sort` | 46.5 | 16.7 | 11.8 | 4.7 |
| `NetworkSort.Sort` | 6.0 | 6.0 | 6.0 | 6.0 |
| Timsort | 87.8 | 37.5 | 5.7 | 0.4 |
| Powersort | 77.5 | 37.0 | 5.8 | 0.4 |
| Driftsort | 58.1 | 18.6 | 15.7 | 0.4 |
| Merge sort | 69.2 | 30.5 | 6.6 | 1.0 |
| Parallel merge sort | 15.7 | 9.1 | 6.9 | 2.6 |
| Introsort | 56.4 | 24.0 | 21.2 | 12.0 |
| Pattern-defeating quicksort | 59.4 | 16.0 | 20.1 | 1.6 |
| Dual-pivot quicksort | 49.5 | 11.9 | 19.0 | 11.8 |
| Three-way quicksort | 65.0 | 9.8 | 26.6 | 26.0 |
| Parallel sample sort | 15.9 | 5.9 | 9.7 | 8.1 |
| Heapsort | 102.0 | 58.9 | 54.0 | 60.8 |
| Shellsort | 94.6 | 28.9 | 58.8 | 9.1 |
| Smoothsort | 130.2 | 110.3 | 45.5 | 6.1 |
| `DistributionSort.Radix` | 11.5 | 4.0 | 9.9 | 11.7 |
| `DistributionSort.AmericanFlag` | 28.6 | 8.7 | 19.4 | 12.2 |
| `DistributionSort.Bucket` | 16.2 | 8.5 | 8.4 | 7.6 |
| `DistributionSort.Flash` | 43.9 | 12.6 | 16.8 | 7.5 |
| `DistributionSort.Learned` | 46.0 | 17.4 | 19.4 | 17.7 |
| `DistributionSort.Fractal` | 12.6 | 1.5 | 3.7 | 4.7 |

## Limitations and known issues

* The network is written for speed. It has no comparisons that branch on the values, but it is **not** certified for secrets in cryptography: the .NET
  runtime gives no guarantee of constant time. `ArgSort` and `Sort(keys, items)` read memory in an order that depends on the values.
* `DistributionSort` has no comparer version: it needs digits. `NetworkSort` runs `Int128` and `UInt128`
  through two network passes over the 64-bit halves, and types without vector support (`Rational`, others) through the scalar network with comparer calls. `NetworkSort`
  sorts `Half` through the network (as 16-bit keys) and `decimal` with the scalar sort (no vector speed-up).
* `SortAlgorithm` works with one comparison at a time, not with vectors. Its algorithms are complete, but not tuned like the original libraries. `Quick`,
  `ThreeWayQuick` and `DualPivotQuick` are the plain algorithms and can take $n^2$ steps for unlucky input; `Intro` and `PatternDefeatingQuick` cannot.
* `NetworkSort` runs on one thread. Lengths that are not a multiple of the block (up to 256 elements) are sorted in a rented buffer of about the same size.
* `NetworkSort` is about half as fast as the hand-tuned C library [ttsort](https://github.com/sortforge/ttsort), which uses the same class of networks.

* **Suffix arrays** live in memory: besides the text, four arrays of `int` are kept or built. Texts are limited to fewer
  than $2^{31} - 1$ symbols. There is no compressed index and no approximate search, and `LongestRepeated` returns one
  longest block even if several have that length.

## See also

* [Performance](../articles/performance.md): exact algorithms and their measurements
* [Statistics](statistics.md): quantiles and ranks with exact numbers
