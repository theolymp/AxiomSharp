#nullable enable

using System.Globalization;
using System.Runtime.InteropServices;

namespace AxiomSharp.Core.Compilation;

/// <summary>Executes one compiled function; implemented per family of number types.</summary>
internal abstract class NumericEngine<T>
    where T : INumber<T>
{
    /// <summary>
    /// A block: parameter <c>k</c> and output <c>k</c> start at <c>k * stride</c>. With <paramref name="fixedArguments"/>
    /// only the first parameter varies and the others are taken from there.
    /// </summary>
    public abstract void RunBlock(ReadOnlySpan<T> inputs, ReadOnlySpan<T> fixedArguments, Span<T> outputs, int count, int stride);

    /// <summary>One call: <paramref name="arguments"/> in parameter order, one result per output.</summary>
    public abstract void Run(ReadOnlySpan<T> arguments, Span<T> results);

    public abstract T Run(T first);

    public abstract T Run(T first, T second);

    public abstract T Run(T first, T second, T third);

    /// <summary>Builds the fastest form of the program now and runs it once with zeros, so it is compiled.</summary>
    public abstract void Prepare();

    /// <summary>The delegate of a one-result program; the built form itself if there is one.</summary>
    public virtual Delegate Delegate(int arguments)
        => arguments switch { 1 => (Func<T, T>)Run, 2 => (Func<T, T, T>)Run, _ => (Func<T, T, T, T>)Run };

    /// <summary>True once single calls run compiled code.</summary>
    public abstract bool IsCompiled { get; }

    /// <summary>Switches the automatic compilation off.</summary>
    public abstract void KeepInterpreted();

    /// <summary>The program of single calls for <see cref="CSharpExport"/>.</summary>
    public virtual ExportedProgram Export()
        => throw new NotSupportedException("A decimal function cannot be written as C# source: use double, float or Half.");

    /// <summary>A value of the type as a C# expression.</summary>
    public virtual string Literal(T value) => throw new NotSupportedException();

    /// <summary>The smallest normal number as a C# expression.</summary>
    public virtual string SmallestNormalLiteral => throw new NotSupportedException();

    /// <summary>Sets values below the smallest normal magnitude to zero.</summary>
    public abstract void FlushSubnormals(Span<T> values);
}

/// <summary>Kernels for the IEEE binary types; no exceptions, special values follow IEEE 754.</summary>
internal sealed partial class IeeeEngine<T> : NumericEngine<T>
    where T : unmanaged, IFloatingPointIeee754<T>
{
    private const int MaxStackRegisters = 256;

    [ThreadStatic]
    private static T[]? _registers;

    private readonly ScalarProgram<T> _scalar;
    private readonly NumericKernel<T>[] _functions;
    private readonly NumericTape _tape;
    private readonly NumericCompileOptions _options;

    public IeeeEngine(NumericTape tape, NumericKernel<T>[] functions, NumericCompileOptions options)
    {
        _options = options;
        _functions = functions;
        _tape = tape;
        _scalar = NumericBinder<T>.Scalar(tape, options);
    }

    public override ExportedProgram Export()
    {
        foreach (var i in _scalar.Code)
        {
            if (i.Op == Op.Call)
            {
                throw new NotSupportedException(
                    $"The user function '{_tape.Functions[i.B]}' is a delegate and cannot be written as C# source.");
            }

            // copysign(1, x) is all that is left, and it would show the sign of a NaN argument, which is not specified
            if (i.Op == Op.RootPow && i.C != 0 && _scalar.Constants[i.B] == T.Zero)
            {
                throw new NotSupportedException(
                    "An odd root whose exponent rounds to 0 in this type has no reproducible result for a NaN argument.");
            }
        }

        var type = typeof(T) == typeof(double) ? "double" : typeof(T) == typeof(float) ? "float" : "global::System.Half";
        return new(type, _scalar.Code, [.. _scalar.Constants.Select(Literal)], _scalar.Parameters, _scalar.Outputs)
        {
            Zero = Literal(T.Zero),
            One = Literal(T.One),
            MinusOne = Literal(T.NegativeOne),
            HalfPi = Literal(T.Pi / (T.One + T.One)),
        };
    }

    public override string Literal(T value)
    {
        if (value is Half half)
        {
            return $"global::System.BitConverter.UInt16BitsToHalf(0x{BitConverter.HalfToUInt16Bits(half):X4})";
        }

        var (type, suffix) = value is float ? ("float", "f") : ("double", "d");
        if (T.IsNaN(value))
        {
            return $"{type}.NaN";
        }

        if (T.IsInfinity(value))
        {
            return T.IsNegative(value) ? $"{type}.NegativeInfinity" : $"{type}.PositiveInfinity";
        }

        // the shortest text that reads back as the same value, also for -0
        var text = value.ToString("R", CultureInfo.InvariantCulture) + suffix;
        return T.IsNegative(value) ? $"({text})" : text;
    }

    public override string SmallestNormalLiteral => Literal(SmallestNormal);

    public override void Run(ReadOnlySpan<T> arguments, Span<T> results)
    {
        if (_general is { } general)
        {
            general(ref MemoryMarshal.GetReference(arguments), ref MemoryMarshal.GetReference(results));
            return;
        }

        if (_one is { } one)
        {
            results[0] = one(arguments[0]);
            return;
        }

        if (_two is { } two)
        {
            results[0] = two(arguments[0], arguments[1]);
            return;
        }

        if (_three is { } three)
        {
            results[0] = three(arguments[0], arguments[1], arguments[2]);
            return;
        }

        CountCall();
        Interpret(arguments, results);
    }

    private void Interpret(ReadOnlySpan<T> arguments, Span<T> results)
    {
        int count = _scalar.Registers;
        T[]? rented = null;
        Span<T> r = count <= MaxStackRegisters ? stackalloc T[count] : (rented = Rent(count));
        _scalar.Constants.CopyTo(r);
        arguments.CopyTo(r[_scalar.Constants.Length..]);
        Execute(_scalar.Code, r);
        var outputs = _scalar.Outputs;
        for (int i = 0; i < outputs.Length; i++)
        {
            results[i] = r[outputs[i]];
        }

        if (rented is not null)
        {
            _registers = rented;
        }
    }

    public override T Run(T first) => _one is { } f ? f(first) : Single(1, first, default, default);

    public override T Run(T first, T second) => _two is { } f ? f(first, second) : Single(2, first, second, default);

    public override T Run(T first, T second, T third) => _three is { } f ? f(first, second, third) : Single(3, first, second, third);

    // one result and up to three arguments, without the spans of the general call
    [MethodImpl(MethodImplOptions.NoInlining)] // the stackalloc would slow down the compiled path
    private T Single(int arguments, T first, T second, T third)
    {
        CountCall();
        var program = _scalar;
        int count = program.Registers;
        T[]? rented = null;
        Span<T> r = count <= MaxStackRegisters ? stackalloc T[count] : (rented = Rent(count));
        var constants = program.Constants;
        constants.CopyTo(r);
        r[constants.Length] = first;
        if (arguments > 1)
        {
            r[constants.Length + 1] = second;
        }

        if (arguments > 2)
        {
            r[constants.Length + 2] = third;
        }

        Execute(program.Code, r);
        T result = r[program.Outputs[0]];
        if (rented is not null)
        {
            _registers = rented;
        }

        return result;
    }

    // Taken for the duration of the call, so a function that calls back into compiled code gets its own array.
    private static T[] Rent(int count)
    {
        var cached = _registers;
        _registers = null;
        return cached is not null && cached.Length >= count ? cached : new T[count];
    }

    private void Execute(Instruction[] code, Span<T> r)
    {
        // every register number of a program lies inside its register file
        ref T registers = ref MemoryMarshal.GetReference(r);
        foreach (ref readonly var i in code.AsSpan())
        {

            Unsafe.Add(ref registers, i.D) = i.Op switch
            {
                Op.Add => Unsafe.Add(ref registers, i.A) + Unsafe.Add(ref registers, i.B),
                Op.Sub => Unsafe.Add(ref registers, i.A) - Unsafe.Add(ref registers, i.B),
                Op.Mul => Unsafe.Add(ref registers, i.A) * Unsafe.Add(ref registers, i.B),
                Op.Div => Unsafe.Add(ref registers, i.A) / Unsafe.Add(ref registers, i.B),
                Op.MulAdd => (Unsafe.Add(ref registers, i.A) * Unsafe.Add(ref registers, i.B)) + Unsafe.Add(ref registers, i.C),
                Op.MulSub => (Unsafe.Add(ref registers, i.A) * Unsafe.Add(ref registers, i.B)) - Unsafe.Add(ref registers, i.C),
                Op.NegMulAdd => Unsafe.Add(ref registers, i.C) - (Unsafe.Add(ref registers, i.A) * Unsafe.Add(ref registers, i.B)),
                Op.Fma => T.FusedMultiplyAdd(Unsafe.Add(ref registers, i.A), Unsafe.Add(ref registers, i.B), Unsafe.Add(ref registers, i.C)),
                Op.Fms => T.FusedMultiplyAdd(Unsafe.Add(ref registers, i.A), Unsafe.Add(ref registers, i.B), -Unsafe.Add(ref registers, i.C)),
                Op.Fnma => T.FusedMultiplyAdd(-Unsafe.Add(ref registers, i.A), Unsafe.Add(ref registers, i.B), Unsafe.Add(ref registers, i.C)),
                Op.Neg => -Unsafe.Add(ref registers, i.A),
                Op.Square => Unsafe.Add(ref registers, i.A) * Unsafe.Add(ref registers, i.A),
                Op.Cube => Unsafe.Add(ref registers, i.A) * Unsafe.Add(ref registers, i.A) * Unsafe.Add(ref registers, i.A),
                Op.Reciprocal => T.One / Unsafe.Add(ref registers, i.A),
                Op.Sqrt => T.Sqrt(Unsafe.Add(ref registers, i.A)),
                Op.Pow => T.Pow(Unsafe.Add(ref registers, i.A), Unsafe.Add(ref registers, i.B)),
                Op.RootPow => RootPow(Unsafe.Add(ref registers, i.A), Unsafe.Add(ref registers, i.B), i.C != 0),
                Op.EvenPow => EvenPow(Unsafe.Add(ref registers, i.A), Unsafe.Add(ref registers, i.B)),
                Op.Call => _functions[i.B].Scalar(Unsafe.Add(ref registers, i.A)),
                _ => Unary(i.Op, Unsafe.Add(ref registers, i.A)),
            };
        }
    }

    internal static T RootPow(T x, T exponent, bool odd)
    {
        var magnitude = T.Pow(T.Abs(x), exponent);
        return odd ? T.CopySign(magnitude, x) : magnitude;
    }

    internal static T EvenPow(T x, T exponent) => x < T.Zero ? T.NaN : T.Pow(x, exponent);

    internal static T Sign(T x) => T.IsNaN(x) ? x : x > T.Zero ? T.One : x < T.Zero ? T.NegativeOne : T.Zero;

    internal static T Kronecker(T x) => T.IsNaN(x) ? x : x == T.Zero ? T.One : T.Zero;

    internal static T ArcCot(T x)
    {
        var half = T.Pi / (T.One + T.One);
        return x == T.Zero ? half : T.Atan(T.One / x) + (x < T.Zero ? T.Pi : T.Zero);
    }

    private static T Unary(Op op, T x) => op switch
    {
        Op.Cbrt => T.Cbrt(x),
        Op.Abs => T.Abs(x),
        Op.Sign => Sign(x),
        Op.Floor => T.Floor(x),
        Op.Ceiling => T.Ceiling(x),
        Op.Kronecker => Kronecker(x),
        Op.Exp => T.Exp(x),
        Op.Log => T.Log(x),
        Op.Log10 => T.Log10(x),
        Op.Log2 => T.Log2(x),
        Op.Sin => T.Sin(x),
        Op.Cos => T.Cos(x),
        Op.Tan => T.Tan(x),
        Op.Cot => T.One / T.Tan(x),
        Op.Sec => T.One / T.Cos(x),
        Op.Csc => T.One / T.Sin(x),
        Op.Asin => T.Asin(x),
        Op.Acos => T.Acos(x),
        Op.Atan => T.Atan(x),
        Op.Acot => ArcCot(x),
        Op.Sinh => T.Sinh(x),
        Op.Cosh => T.Cosh(x),
        Op.Tanh => T.Tanh(x),
        Op.Coth => T.One / T.Tanh(x),
        Op.Sech => T.One / T.Cosh(x),
        Op.Csch => T.One / T.Sinh(x),
        Op.Asinh => T.Asinh(x),
        Op.Acosh => T.Acosh(x),
        Op.Atanh => T.Atanh(x),
        _ => throw new InvalidOperationException($"Unknown operation {op}."),
    };
}
