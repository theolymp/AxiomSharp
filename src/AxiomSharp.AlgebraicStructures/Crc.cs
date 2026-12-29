namespace AxiomSharp.AlgebraicStructures;

/// <summary>
/// A cyclic redundancy check of width $w \le 64$: the remainder of the message polynomial (times $x^w$) modulo the generator
/// $x^w + p(x)$ over $\mathrm{GF}(2)$, with the usual parameters for the initial register, bit reflection and final XOR.
/// </summary>
/// <remarks>
/// With $M$ the $L$ message bits read as a polynomial and $I$ the initial value, the register ends at
/// $(I x^{L} + M x^{w}) \bmod G$; it is then reflected if <see cref="ReflectOutput"/> is set and XORed with <see cref="XorOutput"/>.
/// </remarks>
public sealed class Crc
{
    private readonly ulong _mask;

    /// <summary>Creates a CRC from its parameters; the values must fit in <paramref name="width"/> bits.</summary>
    /// <param name="width">The degree $w$ of the generator, 1 to 64.</param>
    /// <param name="polynomial">The coefficients of $x^{w-1}, \dots, x^0$ (the leading $x^w$ is implied).</param>
    /// <param name="initial">The initial register, not reflected.</param>
    /// <param name="reflectInput">Feed every byte with the least significant bit first.</param>
    /// <param name="reflectOutput">Reverse the $w$ bits of the register at the end.</param>
    /// <param name="xorOutput">The value XORed to the result.</param>
    public Crc(int width, ulong polynomial, ulong initial = 0, bool reflectInput = false, bool reflectOutput = false, ulong xorOutput = 0)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(width, 64);
        _mask = ulong.MaxValue >> (64 - width);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(polynomial, _mask);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(initial, _mask);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(xorOutput, _mask);
        Width = width;
        Polynomial = polynomial;
        Initial = initial;
        ReflectInput = reflectInput;
        ReflectOutput = reflectOutput;
        XorOutput = xorOutput;
    }

    /// <summary>CRC-32 as used by Ethernet and ZIP (generator <c>0x04C11DB7</c>, reflected).</summary>
    public static Crc Crc32 { get; } = new(32, 0x04C11DB7, 0xFFFFFFFF, true, true, 0xFFFFFFFF);

    /// <summary>CRC-16 with the CCITT generator <c>0x1021</c>, initial value <c>0xFFFF</c>, not reflected.</summary>
    public static Crc Crc16Ccitt { get; } = new(16, 0x1021, 0xFFFF);

    /// <summary>CRC-8 with generator $x^8+x^2+x+1$.</summary>
    public static Crc Crc8 { get; } = new(8, 0x07);

    /// <summary>The width $w$.</summary>
    public int Width { get; }
    /// <summary>The generator without its leading term.</summary>
    public ulong Polynomial { get; }
    /// <summary>The initial register.</summary>
    public ulong Initial { get; }
    /// <summary>Whether bytes are fed least significant bit first.</summary>
    public bool ReflectInput { get; }
    /// <summary>Whether the register is reflected at the end.</summary>
    public bool ReflectOutput { get; }
    /// <summary>The final XOR value.</summary>
    public ulong XorOutput { get; }

    /// <summary>The check value of the bytes.</summary>
    public ulong Compute(ReadOnlySpan<byte> data)
    {
        ulong register = Initial;
        foreach (var value in data)
        {
            for (int i = 0; i < 8; i++)
            {
                ulong bit = (ulong)(value >> (ReflectInput ? i : 7 - i)) & 1;
                bool feedback = ((register >> (Width - 1)) ^ bit) != 0;
                register = (register << 1) & _mask;
                if (feedback)
                {
                    register ^= Polynomial;
                }
            }
        }

        if (ReflectOutput)
        {
            ulong reflected = 0;
            for (int i = 0; i < Width; i++)
            {
                reflected |= ((register >> i) & 1) << (Width - 1 - i);
            }

            register = reflected;
        }

        return register ^ XorOutput;
    }
}
