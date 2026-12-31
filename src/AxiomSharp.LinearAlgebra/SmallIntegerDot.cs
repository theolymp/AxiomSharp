using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;

namespace AxiomSharp.LinearAlgebra;

/// <summary>
/// The exact dot product of integers of magnitude below $2^{31}$. Every product $x_ty_t$ then lies below $2^{62}$ and is
/// split as $x_ty_t = 2^{32}h_t + l_t$ with $0 \le l_t &lt; 2^{32}$: the sums of the $l_t$ and of the $h_t$ stay within
/// 64 bits for fewer than $2^{31}$ terms, so vector lanes add them without any overflow and
/// $\sum x_ty_t = 2^{32}\sum h_t + \sum l_t$.
/// </summary>
internal static class SmallIntegerDot
{
    // shorter vectors gain less than the setup costs
    internal const int MinimumLength = 16;

    /// <summary>$\sum_t x_t y_t$; every <paramref name="x"/> and <paramref name="y"/> entry must have magnitude below
    /// $2^{31}$ and the spans equal length.</summary>
    internal static Int128 Sum(ReadOnlySpan<long> x, ReadOnlySpan<long> y)
    {
        y = y[..x.Length];
        long low = 0, high = 0;
        int i = 0;
        if (x.Length >= MinimumLength)
        {
            ref long left = ref MemoryMarshal.GetReference(x);
            ref long right = ref MemoryMarshal.GetReference(y);
            // the 32x32 to 64-bit multiplication has no portable vector form, so the vector paths are x86 only
            if (Vector512.IsHardwareAccelerated && Avx512F.IsSupported)
            {
                Vector512<long> l = default, h = default, mask = Vector512.Create(0xFFFFFFFFL);
                for (; i <= x.Length - Vector512<long>.Count; i += Vector512<long>.Count)
                {
                    var p = Avx512F.Multiply(Vector512.LoadUnsafe(ref left, (nuint)i).AsInt32(),
                        Vector512.LoadUnsafe(ref right, (nuint)i).AsInt32());
                    l += p & mask;
                    h += p >> 32;
                }

                low = Vector512.Sum(l);
                high = Vector512.Sum(h);
            }
            else if (Vector256.IsHardwareAccelerated && Avx2.IsSupported)
            {
                Vector256<long> l = default, h = default, mask = Vector256.Create(0xFFFFFFFFL);
                for (; i <= x.Length - Vector256<long>.Count; i += Vector256<long>.Count)
                {
                    var p = Avx2.Multiply(Vector256.LoadUnsafe(ref left, (nuint)i).AsInt32(),
                        Vector256.LoadUnsafe(ref right, (nuint)i).AsInt32());
                    l += p & mask;
                    h += p >> 32;
                }

                low = Vector256.Sum(l);
                high = Vector256.Sum(h);
            }
            else if (Vector128.IsHardwareAccelerated && Sse41.IsSupported)
            {
                Vector128<long> l = default, h = default, mask = Vector128.Create(0xFFFFFFFFL);
                for (; i <= x.Length - Vector128<long>.Count; i += Vector128<long>.Count)
                {
                    var p = Sse41.Multiply(Vector128.LoadUnsafe(ref left, (nuint)i).AsInt32(),
                        Vector128.LoadUnsafe(ref right, (nuint)i).AsInt32());
                    l += p & mask;
                    h += p >> 32;
                }

                low = Vector128.Sum(l);
                high = Vector128.Sum(h);
            }
        }

        Int128 sum = Join(high, low);
        for (; i < x.Length; i++)
        {
            sum += x[i] * y[i];
        }

        return sum;
    }

    // 2^32 high + low (tools/prove)
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Int128 Join(long high, long low) => ((Int128)high << 32) + low;
}
