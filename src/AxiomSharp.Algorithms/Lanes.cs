#nullable enable

using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.Arm;
using System.Runtime.Intrinsics.X86;

namespace AxiomSharp.Algorithms;

/// <summary>Two-source permutations for <c>Clean</c> and <c>Zip</c>: index i &lt; W means the first vector, otherwise the second.</summary>
internal static class Plan
{
    /// <summary>The permutations before every comparison, as (low, high), and the last one that puts the elements back in order.</summary>
    public static int[][] Clean(int w)
    {
        var at = Enumerable.Range(0, 2 * w).ToArray();
        var plan = new List<int[]>();
        for (int d = w / 2; d > 0; d /= 2)
        {
            var low = Enumerable.Range(0, 2 * w).Where(i => (i & d) == 0).ToArray();
            plan.Add([.. low.Select(i => at[i])]);
            plan.Add([.. low.Select(i => at[i + d])]);
            for (int k = 0; k < w; k++)
            {
                (at[low[k]], at[low[k] + d]) = (k, w + k);
            }
        }
        plan.Add(at[..w]);
        plan.Add(at[w..]);
        return [.. plan];
    }

    public static int[][] Zip(int w) =>
        [[.. Enumerable.Range(0, w).Select(i => i / 2 + i % 2 * w)], [.. Enumerable.Range(0, w).Select(i => w / 2 + i / 2 + i % 2 * w)]];
}

internal readonly struct Int32x16 : ILanes<int, Vector512<int>>
{
    private static Vector512<int> P(int[][] plan, int i) => Vector512.Create(plan[i]);
    private static readonly int[][] C = Plan.Clean(16), Z = Plan.Zip(16);
    private static readonly Vector512<int> C0 = P(C, 0), C1 = P(C, 1), C2 = P(C, 2), C3 = P(C, 3), C4 = P(C, 4), C5 = P(C, 5), C6 = P(C, 6), C7 = P(C, 7),
        C8 = P(C, 8), C9 = P(C, 9), Z0 = P(Z, 0), Z1 = P(Z, 1), R = Vector512.Create(15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1, 0);

    public static int Count => 16;
    public static int Largest => int.MaxValue;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector512<int> Load(ref int x, nint i) => Vector512.LoadUnsafe(ref x, (nuint)i);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static void Store(Vector512<int> v, ref int x, nint i) => v.StoreUnsafe(ref x, (nuint)i);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector512<int> Min(Vector512<int> a, Vector512<int> b) => Vector512.Min(a, b);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector512<int> Max(Vector512<int> a, Vector512<int> b) => Vector512.Max(a, b);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector512<int> Reverse(Vector512<int> v) => Avx512F.PermuteVar16x32(v, R);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Zip(ref Vector512<int> a, ref Vector512<int> b)
        => (a, b) = (Avx512F.PermuteVar16x32x2(a, Z0, b), Avx512F.PermuteVar16x32x2(a, Z1, b));
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Clean(ref Vector512<int> a, ref Vector512<int> b)
    {
        Step(ref a, ref b, C0, C1); Step(ref a, ref b, C2, C3); Step(ref a, ref b, C4, C5); Step(ref a, ref b, C6, C7);
        (a, b) = (Avx512F.PermuteVar16x32x2(a, C8, b), Avx512F.PermuteVar16x32x2(a, C9, b));
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Step(ref Vector512<int> a, ref Vector512<int> b, Vector512<int> low, Vector512<int> high)
    {
        var l = Avx512F.PermuteVar16x32x2(a, low, b);
        var h = Avx512F.PermuteVar16x32x2(a, high, b);
        a = Vector512.Min(l, h);
        b = Vector512.Max(l, h);
    }
}

internal readonly struct Int64x8 : ILanes<long, Vector512<long>>
{
    private static Vector512<long> P(int[][] plan, int i) => Vector512.Create(Array.ConvertAll(plan[i], k => (long)k));
    private static readonly int[][] C = Plan.Clean(8), Z = Plan.Zip(8);
    private static readonly Vector512<long> C0 = P(C, 0), C1 = P(C, 1), C2 = P(C, 2), C3 = P(C, 3), C4 = P(C, 4), C5 = P(C, 5), C6 = P(C, 6), C7 = P(C, 7),
        Z0 = P(Z, 0), Z1 = P(Z, 1), R = Vector512.Create(7L, 6, 5, 4, 3, 2, 1, 0);

    public static int Count => 8;
    public static long Largest => long.MaxValue;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector512<long> Load(ref long x, nint i) => Vector512.LoadUnsafe(ref x, (nuint)i);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static void Store(Vector512<long> v, ref long x, nint i) => v.StoreUnsafe(ref x, (nuint)i);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector512<long> Min(Vector512<long> a, Vector512<long> b) => Vector512.Min(a, b);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector512<long> Max(Vector512<long> a, Vector512<long> b) => Vector512.Max(a, b);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector512<long> Reverse(Vector512<long> v) => Avx512F.PermuteVar8x64(v, R);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Zip(ref Vector512<long> a, ref Vector512<long> b)
        => (a, b) = (Avx512F.PermuteVar8x64x2(a, Z0, b), Avx512F.PermuteVar8x64x2(a, Z1, b));
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Clean(ref Vector512<long> a, ref Vector512<long> b)
    {
        Step(ref a, ref b, C0, C1); Step(ref a, ref b, C2, C3); Step(ref a, ref b, C4, C5);
        (a, b) = (Avx512F.PermuteVar8x64x2(a, C6, b), Avx512F.PermuteVar8x64x2(a, C7, b));
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Step(ref Vector512<long> a, ref Vector512<long> b, Vector512<long> low, Vector512<long> high)
    {
        var l = Avx512F.PermuteVar8x64x2(a, low, b);
        var h = Avx512F.PermuteVar8x64x2(a, high, b);
        a = Vector512.Min(l, h);
        b = Vector512.Max(l, h);
    }
}

internal readonly struct Int32x8 : ILanes<int, Vector256<int>>
{
    public static int Count => 8;
    public static int Largest => int.MaxValue;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector256<int> Load(ref int x, nint i) => Vector256.LoadUnsafe(ref x, (nuint)i);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static void Store(Vector256<int> v, ref int x, nint i) => v.StoreUnsafe(ref x, (nuint)i);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector256<int> Min(Vector256<int> a, Vector256<int> b) => Vector256.Min(a, b);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector256<int> Max(Vector256<int> a, Vector256<int> b) => Vector256.Max(a, b);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector256<int> Reverse(Vector256<int> v) => Vector256.Shuffle(v, Vector256.Create(7, 6, 5, 4, 3, 2, 1, 0));
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Zip(ref Vector256<int> a, ref Vector256<int> b)
    {
        var (l, h) = (Avx2.UnpackLow(a, b), Avx2.UnpackHigh(a, b));
        (a, b) = (Avx2.Permute2x128(l, h, 0x20), Avx2.Permute2x128(l, h, 0x31));
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Clean(ref Vector256<int> a, ref Vector256<int> b)
    {
        (a, b) = (Avx2.Permute2x128(a, b, 0x20), Avx2.Permute2x128(a, b, 0x31));
        (a, b) = (Vector256.Min(a, b), Vector256.Max(a, b));
        (a, b) = (Avx2.UnpackLow(a.AsInt64(), b.AsInt64()).AsInt32(), Avx2.UnpackHigh(a.AsInt64(), b.AsInt64()).AsInt32());
        (a, b) = (Vector256.Min(a, b), Vector256.Max(a, b));
        (a, b) = (Avx.Shuffle(a.AsSingle(), b.AsSingle(), 0x88).AsInt32(), Avx.Shuffle(a.AsSingle(), b.AsSingle(), 0xDD).AsInt32());
        (a, b) = (Vector256.Min(a, b), Vector256.Max(a, b));
        (a, b) = (Avx2.UnpackLow(a, b), Avx2.UnpackHigh(a, b));
        (a, b) = (Avx2.UnpackLow(a.AsInt64(), b.AsInt64()).AsInt32(), Avx2.UnpackHigh(a.AsInt64(), b.AsInt64()).AsInt32());
        (a, b) = (Avx2.Permute2x128(a, b, 0x20), Avx2.Permute2x128(a, b, 0x31));
    }
}

internal readonly struct Int64x4 : ILanes<long, Vector256<long>>
{
    public static int Count => 4;
    public static long Largest => long.MaxValue;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector256<long> Load(ref long x, nint i) => Vector256.LoadUnsafe(ref x, (nuint)i);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static void Store(Vector256<long> v, ref long x, nint i) => v.StoreUnsafe(ref x, (nuint)i);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector256<long> Min(Vector256<long> a, Vector256<long> b) => Vector256.Min(a, b);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector256<long> Max(Vector256<long> a, Vector256<long> b) => Vector256.Max(a, b);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector256<long> Reverse(Vector256<long> v) => Avx2.Permute4x64(v, 0x1B);
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Zip(ref Vector256<long> a, ref Vector256<long> b)
    {
        var (l, h) = (Avx2.UnpackLow(a, b), Avx2.UnpackHigh(a, b));
        (a, b) = (Avx2.Permute2x128(l, h, 0x20), Avx2.Permute2x128(l, h, 0x31));
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Clean(ref Vector256<long> a, ref Vector256<long> b)
    {
        (a, b) = (Avx2.Permute2x128(a, b, 0x20), Avx2.Permute2x128(a, b, 0x31));
        (a, b) = (Vector256.Min(a, b), Vector256.Max(a, b));
        (a, b) = (Avx2.UnpackLow(a, b), Avx2.UnpackHigh(a, b));
        (a, b) = (Vector256.Min(a, b), Vector256.Max(a, b));
        (a, b) = (Avx2.UnpackLow(a, b), Avx2.UnpackHigh(a, b));
        (a, b) = (Avx2.Permute2x128(a, b, 0x20), Avx2.Permute2x128(a, b, 0x31));
    }
}

// 128 bits without instructions of a certain processor: ARM, older x64, WebAssembly, and short inputs everywhere
internal readonly struct Int32x4 : ILanes<int, Vector128<int>>
{
    public static int Count => 4;
    public static int Largest => int.MaxValue;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector128<int> Load(ref int x, nint i) => Vector128.LoadUnsafe(ref x, (nuint)i);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static void Store(Vector128<int> v, ref int x, nint i) => v.StoreUnsafe(ref x, (nuint)i);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector128<int> Min(Vector128<int> a, Vector128<int> b) => Vector128.Min(a, b);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector128<int> Max(Vector128<int> a, Vector128<int> b) => Vector128.Max(a, b);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector128<int> Reverse(Vector128<int> v) => Vector128.Shuffle(v, Vector128.Create(3, 2, 1, 0));
    private static Vector128<int> Low
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => Vector128.Create(-1, -1, 0, 0);
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Zip(ref Vector128<int> a, ref Vector128<int> b)
    {
        if (Sse2.IsSupported) { (a, b) = (Sse2.UnpackLow(a, b), Sse2.UnpackHigh(a, b)); return; }
        if (AdvSimd.Arm64.IsSupported) { (a, b) = (AdvSimd.Arm64.ZipLow(a, b), AdvSimd.Arm64.ZipHigh(a, b)); return; }
        Vector128<int> l = Vector128.Shuffle(a, Vector128.Create(0, 0, 1, 1)), h = Vector128.Shuffle(a, Vector128.Create(2, 2, 3, 3)), odd = Vector128.Create(0, -1, 0, -1);
        (a, b) = (Vector128.ConditionalSelect(odd, Vector128.Shuffle(b, Vector128.Create(0, 0, 1, 1)), l), Vector128.ConditionalSelect(odd, Vector128.Shuffle(b, Vector128.Create(2, 2, 3, 3)), h));
    }
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Clean(ref Vector128<int> a, ref Vector128<int> b) => (a, b) = (Clean(a), Clean(b));
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<int> Clean(Vector128<int> v)
    {
        var s = Vector128.Shuffle(v, Vector128.Create(2, 3, 0, 1));
        v = Vector128.ConditionalSelect(Low, Vector128.Min(v, s), Vector128.Max(v, s));
        s = Vector128.Shuffle(v, Vector128.Create(1, 0, 3, 2));
        return Vector128.ConditionalSelect(Vector128.Create(-1, 0, -1, 0), Vector128.Min(v, s), Vector128.Max(v, s));
    }
}

internal readonly struct Int64x2 : ILanes<long, Vector128<long>>
{
    public static int Count => 2;
    public static long Largest => long.MaxValue;
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector128<long> Load(ref long x, nint i) => Vector128.LoadUnsafe(ref x, (nuint)i);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static void Store(Vector128<long> v, ref long x, nint i) => v.StoreUnsafe(ref x, (nuint)i);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector128<long> Min(Vector128<long> a, Vector128<long> b) => Vector128.Min(a, b);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector128<long> Max(Vector128<long> a, Vector128<long> b) => Vector128.Max(a, b);
    [MethodImpl(MethodImplOptions.AggressiveInlining)] public static Vector128<long> Reverse(Vector128<long> v) => Vector128.Shuffle(v, Vector128.Create(1L, 0));
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Zip(ref Vector128<long> a, ref Vector128<long> b)
        => (a, b) = Sse2.IsSupported ? (Sse2.UnpackLow(a, b), Sse2.UnpackHigh(a, b))
            : AdvSimd.Arm64.IsSupported ? (AdvSimd.Arm64.ZipLow(a, b), AdvSimd.Arm64.ZipHigh(a, b))
            : (Vector128.Create(a.GetLower(), b.GetLower()), Vector128.Create(a.GetUpper(), b.GetUpper()));
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Clean(ref Vector128<long> a, ref Vector128<long> b)
    {
        Zip(ref a, ref b);
        (a, b) = (Vector128.Min(a, b), Vector128.Max(a, b));
        Zip(ref a, ref b);
    }
}
