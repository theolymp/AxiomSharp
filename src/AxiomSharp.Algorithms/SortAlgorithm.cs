#nullable enable

using System.Collections.Immutable;

namespace AxiomSharp.Algorithms;

/// <summary>
/// The comparison sorts as objects: <c>SortAlgorithm.Tim.Sort(values)</c> or short <c>values.Sort(SortAlgorithm.Tim)</c>. Each one knows whether it is
/// stable and in place, and its running times. <see cref="All"/> lists them, for example to compare them.
/// </summary>
/// <remarks>
/// <para>No comparison sort needs fewer than $\log_2 n! \approx n\log_2 n - 1.44\,n$ comparisons in the worst case. Integers and floating-point numbers can be sorted
/// without comparisons (<see cref="DistributionSort"/>) or with vector instructions (<see cref="NetworkSort"/>).</para>
/// <para>The comparer must be consistent. It is used from several threads by the parallel algorithms.</para>
/// </remarks>
public abstract partial class SortAlgorithm
{
    private protected SortAlgorithm(string name, bool stable, bool inPlace, string best, string average, string worst)
        => (Name, IsStable, IsInPlace, BestCase, AverageCase, WorstCase) = (name, stable, inPlace, best, average, worst);

    /// <summary>The name, such as <c>Merge sort</c>.</summary>
    public string Name { get; }

    /// <summary>Whether equal elements keep their order.</summary>
    public bool IsStable { get; }

    /// <summary>Whether at most $O(\log n)$ additional memory is needed.</summary>
    public bool IsInPlace { get; }

    /// <summary>Growth of the number of steps for the best input, as a LaTeX formula: <c>n \log n</c>.</summary>
    public string BestCase { get; }

    /// <summary>Growth of the number of steps for random input.</summary>
    public string AverageCase { get; }

    /// <summary>Growth of the number of steps for the worst input.</summary>
    public string WorstCase { get; }

    /// <summary>Sorts in ascending order, in place.</summary>
    /// <param name="values">The elements.</param>
    /// <param name="comparer">The order; by default that of <see cref="Comparer{T}.Default"/>.</param>
    public void Sort<T>(Span<T> values, IComparer<T>? comparer = null)
    {
        if (values.Length < 2)
        {
            return;
        }

        if (comparer is null || ReferenceEquals(comparer, Comparer<T>.Default))
        {
            Run(values, default(Natural<T>));
        }
        else
        {
            Run(values, new By<T>(comparer));
        }
    }

    /// <inheritdoc cref="Sort{T}(Span{T}, IComparer{T}?)"/>
    public void Sort<T>(T[] values, IComparer<T>? comparer = null) => Sort(values.AsSpan(), comparer);

    private protected abstract void Run<T, C>(Span<T> x, C c) where C : struct, IOrder<T>;

    /// <inheritdoc/>
    public override string ToString() => Name;

    /// <summary>The order as a type parameter, so that the compiler can inline the comparison.</summary>
    private protected interface IOrder<T>
    {
        bool Less(T a, T b);
    }

    private readonly struct Natural<T> : IOrder<T>
    {
        public bool Less(T a, T b) => Comparer<T>.Default.Compare(a, b) < 0;
    }

    private readonly struct By<T>(IComparer<T> comparer) : IOrder<T>
    {
        public bool Less(T a, T b) => comparer.Compare(a, b) < 0;
    }

    private const string Linear = "n", LogLinear = @"n \log n", Square = "n^2";

    /// <summary>Neighbours in the wrong order are exchanged until a pass finds none.</summary>
    public static SortAlgorithm Bubble { get; } = new BubbleSort();
    /// <summary>Bubble sort with passes in alternating directions.</summary>
    public static SortAlgorithm Cocktail { get; } = new CocktailSort();
    /// <summary>Compares the pairs (1,2), (3,4), ... and (2,3), (4,5), ... in turn; made for processors in a row.</summary>
    public static SortAlgorithm OddEven { get; } = new OddEvenSort();
    /// <summary>Bubble sort with a distance that shrinks by the factor 1.3.</summary>
    public static SortAlgorithm Comb { get; } = new CombSort();
    /// <summary>Moves an element back until it fits, then goes on.</summary>
    public static SortAlgorithm Gnome { get; } = new GnomeSort();
    /// <summary>Inserts each element into the sorted part before it; the best choice for a few elements.</summary>
    public static SortAlgorithm Insertion { get; } = new InsertionSort();
    /// <summary>Insertion sort that finds the place by bisection: few comparisons, many moves.</summary>
    public static SortAlgorithm BinaryInsertion { get; } = new BinaryInsertionSort();
    /// <summary>Insertion sort over decreasing distances (Ciura's sequence).</summary>
    public static SortAlgorithm Shell { get; } = new ShellSort();
    /// <summary>Insertion sort with gaps between the elements, like free places on a library shelf.</summary>
    public static SortAlgorithm Library { get; } = new LibrarySort();
    /// <summary>Puts the smallest remaining element to the front; at most $n - 1$ exchanges.</summary>
    public static SortAlgorithm Selection { get; } = new SelectionSort();
    /// <summary>Follows the cycles of the permutation: every element is written at most once.</summary>
    public static SortAlgorithm Cycle { get; } = new CycleSort();
    /// <summary>The only operation is the reversal of a prefix, as if turning pancakes.</summary>
    public static SortAlgorithm Pancake { get; } = new PancakeSort();

    /// <summary>Sorts both halves and merges them.</summary>
    public static SortAlgorithm Merge { get; } = new MergeSort();
    /// <summary>Merge sort without recursion: runs of length 1, 2, 4, ...</summary>
    public static SortAlgorithm BottomUpMerge { get; } = new BottomUpMergeSort();
    /// <summary>Merges the runs that are already in the input.</summary>
    public static SortAlgorithm NaturalMerge { get; } = new NaturalMergeSort();
    /// <summary>Stable merge sort without a buffer: blocks are exchanged by rotation (SymMerge).</summary>
    public static SortAlgorithm InPlaceMerge { get; } = new InPlaceMergeSort();
    /// <summary>Natural merge sort with minimum run length and galloping (Peters 2002); the standard in Python and Java for objects.</summary>
    public static SortAlgorithm Tim { get; } = new TimSort();
    /// <summary>Natural merge sort with a nearly optimal order of the merges (Munro and Wild 2018); used by Python since 3.11.</summary>
    public static SortAlgorithm Power { get; } = new PowerSort();
    /// <summary>Powersort over runs and stable quicksort for the parts without order, after the stable sort of Rust (Peters and Bergdoll 2024).</summary>
    public static SortAlgorithm Drift { get; } = new DriftSort();
    /// <summary>Takes ascending subsequences out of the input and merges them.</summary>
    public static SortAlgorithm Strand { get; } = new StrandSort();
    /// <summary>Lays piles as in the card game and merges them; the number of piles is the length of the longest strictly ascending subsequence.</summary>
    public static SortAlgorithm Patience { get; } = new PatienceSort();
    /// <summary>Merge sort on several threads.</summary>
    public static SortAlgorithm ParallelMerge { get; } = new ParallelMergeSort();

    /// <summary>Quicksort (Hoare 1961) with the median of three as pivot.</summary>
    public static SortAlgorithm Quick { get; } = new QuickSort();
    /// <summary>Quicksort with a middle part for elements equal to the pivot; linear if there are few different values.</summary>
    public static SortAlgorithm ThreeWayQuick { get; } = new ThreeWayQuickSort();
    /// <summary>Quicksort with two pivots (Yaroslavskiy 2009); the standard in Java for numbers.</summary>
    public static SortAlgorithm DualPivotQuick { get; } = new DualPivotQuickSort();
    /// <summary>Quicksort that changes to heapsort when the recursion gets too deep (Musser 1997); the principle of <c>Array.Sort</c>.</summary>
    public static SortAlgorithm Intro { get; } = new IntroSort();
    /// <summary>Pattern-defeating quicksort (Peters 2016): introsort that recognises sorted input and many equal elements.</summary>
    public static SortAlgorithm PatternDefeatingQuick { get; } = new PatternDefeatingQuickSort();
    /// <summary>Distributes the elements to many buckets between sorted samples and sorts the buckets on several threads.</summary>
    public static SortAlgorithm Sample { get; } = new SampleSort();

    /// <summary>Takes the largest element from a binary heap again and again.</summary>
    public static SortAlgorithm Heap { get; } = new HeapSort();
    /// <summary>Heapsort that first goes down to a leaf and then up: about half the comparisons (Wegener 1993).</summary>
    public static SortAlgorithm BottomUpHeap { get; } = new BottomUpHeapSort();
    /// <summary>Heapsort on Leonardo heaps, linear for sorted input (Dijkstra 1981).</summary>
    public static SortAlgorithm Smooth { get; } = new SmoothSort();
    /// <summary>Inserts into a splay tree, which keeps the last element at the root: fast for nearly sorted input.</summary>
    public static SortAlgorithm Tree { get; } = new TreeSort();
    /// <summary>The smallest element wins a knockout tournament; then only its matches are repeated.</summary>
    public static SortAlgorithm Tournament { get; } = new TournamentSort();

    /// <summary>Sorting network of Batcher that merges ascending and descending halves. The comparisons do not depend on the values.</summary>
    public static SortAlgorithm Bitonic { get; } = new BitonicSort();
    /// <summary>Batcher's odd-even merge sort, a network with fewer comparators than the bitonic one.</summary>
    public static SortAlgorithm OddEvenMerge { get; } = new OddEvenMergeSort();

    /// <summary>A curiosity: sorts the first two thirds, the last two thirds and the first two thirds again.</summary>
    public static SortAlgorithm Stooge { get; } = new StoogeSort();
    /// <summary>A curiosity: shuffles until the elements happen to be sorted; at most 10 elements.</summary>
    public static SortAlgorithm Bogo { get; } = new BogoSort();

    /// <summary>All algorithms of this class except <see cref="Bogo"/>.</summary>
    public static ImmutableArray<SortAlgorithm> All { get; } =
    [
        Bubble, Cocktail, OddEven, Comb, Gnome, Insertion, BinaryInsertion, Shell, Library, Selection, Cycle, Pancake,
        Merge, BottomUpMerge, NaturalMerge, InPlaceMerge, Tim, Power, Drift, Strand, Patience, ParallelMerge,
        Quick, ThreeWayQuick, DualPivotQuick, Intro, PatternDefeatingQuick, Sample,
        Heap, BottomUpHeap, Smooth, Tree, Tournament, Bitonic, OddEvenMerge, Stooge,
    ];
}

/// <summary>Short form: <c>values.Sort(SortAlgorithm.Tim)</c>.</summary>
public static class SortAlgorithmExtensions
{
    /// <summary>Sorts in ascending order, in place, with the given algorithm.</summary>
    public static void Sort<T>(this T[] values, SortAlgorithm algorithm, IComparer<T>? comparer = null) => algorithm.Sort(values.AsSpan(), comparer);

    /// <summary>Sorts in ascending order, in place, with the given algorithm.</summary>
    public static void Sort<T>(this Span<T> values, SortAlgorithm algorithm, IComparer<T>? comparer = null) => algorithm.Sort(values, comparer);
}
