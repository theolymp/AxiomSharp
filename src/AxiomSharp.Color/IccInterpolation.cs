using System.Runtime.CompilerServices;

namespace AxiomSharp.Colors;

/// <summary>How values between the grid points of an <see cref="IccColorTable"/> are formed.</summary>
public enum IccInterpolation
{
    /// <summary>
    /// <see cref="Tetrahedral"/> for three and four inputs, <see cref="Multilinear"/> for any other number. Tetrahedral is
    /// the default because it takes the neutral axis of a three-dimensional table from the two ends of the cell's diagonal
    /// only, so grays are not tinted by the coloured corners; it is also the usual choice of colour management engines for
    /// three inputs.
    /// </summary>
    Automatic,

    /// <summary>Linear in every input: the weighted mean of the $2^n$ corners of the cell.</summary>
    Multilinear,

    /// <summary>
    /// Three inputs: the cell is cut into six tetrahedra along its diagonal and the four corners of one of them are used. Four
    /// inputs: tetrahedral in the first three at the two neighbouring grid planes of the fourth (K), linear between them.
    /// </summary>
    Tetrahedral,
}

public sealed partial class IccColorTable
{
    private double[]? doubles;

    /// <summary>
    /// The value of the table at a point: <paramref name="input"/> holds <see cref="Inputs"/> numbers, clamped to $[0,1]$, and
    /// <paramref name="output"/> receives <see cref="Outputs"/> numbers. With rational numbers the result is exact.
    /// </summary>
    public void Interpolate<T>(ReadOnlySpan<T> input, Span<T> output, IccInterpolation method = IccInterpolation.Automatic)
        where T : struct, INumber<T>
    {
        if (input.Length != Inputs || output.Length != Outputs)
        {
            throw new ArgumentException($"The table takes {Inputs} numbers and gives {Outputs}.", nameof(input));
        }

        Check(method, Inputs);
        foreach (var value in input)
        {
            ColorMath<T>.Require(value);
        }

        var exact = default(IccChannels<Rational>);
        var fast = default(IccChannels<double>);
        var outExact = default(IccChannels<Rational>);
        var outFast = default(IccChannels<double>);
        for (var i = 0; i < input.Length; i++)
        {
            if (ColorMath<T>.IsIeee)
            {
                fast[i] = double.CreateChecked(input[i]);
            }
            else
            {
                exact[i] = ColorMath<T>.Exact(input[i]);
            }
        }

        if (ColorMath<T>.IsIeee)
        {
            Sample<double>(((Span<double>)fast)[..Inputs], ((Span<double>)outFast)[..Outputs], method);
        }
        else
        {
            Sample<Rational>(((Span<Rational>)exact)[..Inputs], ((Span<Rational>)outExact)[..Outputs], method);
        }

        for (var i = 0; i < output.Length; i++)
        {
            output[i] = ColorMath<T>.IsIeee ? T.CreateChecked(outFast[i]) : ColorMath<T>.From(outExact[i]);
        }
    }

    internal static void Check(IccInterpolation method, int inputs)
    {
        if (method is < IccInterpolation.Automatic or > IccInterpolation.Tetrahedral)
        {
            throw new ArgumentOutOfRangeException(nameof(method), method, "Name one of the methods.");
        }

        if (method == IccInterpolation.Tetrahedral && inputs is not (3 or 4))
        {
            throw new NotSupportedException($"Tetrahedral interpolation needs three or four inputs, this table has {inputs}.");
        }
    }

    // T is double or Rational; the caller has checked the lengths and the method
    internal void Sample<T>(ReadOnlySpan<T> input, Span<T> output, IccInterpolation method)
        where T : struct, INumber<T>
    {
        var n = Inputs;
        var strides = default(IccChannels<int>);
        var fractions = default(IccChannels<T>);
        var stride = Outputs;
        var origin = 0;
        for (var d = n - 1; d >= 0; d--)
        {
            var last = GridPoints[d] - 1;
            var p = T.Clamp(input[d], T.Zero, T.One) * T.CreateTruncating(last);
            var cell = Math.Min(Floor(p), last - 1);
            fractions[d] = p - T.CreateTruncating(cell);
            strides[d] = stride;
            origin += cell * stride;
            stride *= GridPoints[d];
        }

        if (method == IccInterpolation.Tetrahedral || (method == IccInterpolation.Automatic && n is 3 or 4))
        {
            for (var o = 0; o < output.Length; o++)
            {
                var value = Tetrahedron(origin + o, fractions[0], fractions[1], fractions[2], strides[0], strides[1], strides[2]);
                if (n == 4 && fractions[3] != T.Zero)
                {
                    var next = Tetrahedron(
                        origin + o + strides[3], fractions[0], fractions[1], fractions[2], strides[0], strides[1], strides[2]);
                    value += fractions[3] * (next - value);
                }

                output[o] = value;
            }

            return;
        }

        output.Clear();
        for (var corner = 0; corner < 1 << n; corner++)
        {
            var weight = T.One;
            var at = origin;
            for (var d = 0; d < n; d++)
            {
                if ((corner & (1 << d)) != 0)
                {
                    weight *= fractions[d];
                    at += strides[d];
                }
                else
                {
                    weight *= T.One - fractions[d];
                }
            }

            if (weight == T.Zero)
            {
                continue;
            }

            for (var o = 0; o < output.Length; o++)
            {
                output[o] += weight * Node<T>(at + o);
            }
        }
    }

    // walks from the lower corner to the upper one, along the axes in the order of falling fractions
    private T Tetrahedron<T>(int at, T f1, T f2, T f3, int s1, int s2, int s3)
        where T : struct, INumber<T>
    {
        if (f1 < f2)
        {
            (f1, f2, s1, s2) = (f2, f1, s2, s1);
        }

        if (f2 < f3)
        {
            (f2, f3, s2, s3) = (f3, f2, s3, s2);
        }

        if (f1 < f2)
        {
            (f1, f2, s1, s2) = (f2, f1, s2, s1);
        }

        var v0 = Node<T>(at);
        var v1 = Node<T>(at + s1);
        var v2 = Node<T>(at + s1 + s2);
        var v3 = Node<T>(at + s1 + s2 + s3);
        return v0 + (f1 * (v1 - v0)) + (f2 * (v2 - v1)) + (f3 * (v3 - v2));
    }

    private T Node<T>(int index)
        where T : struct, INumber<T>
    {
        if (typeof(T) == typeof(double))
        {
            var table = doubles ??= [.. Values.Select(v => v / 65535.0)];
            return Unsafe.BitCast<double, T>(table[index]);
        }

        var exact = new Rational(Values[index], 65535);
        return Unsafe.As<Rational, T>(ref exact);
    }

    private static int Floor<T>(T value)
        where T : struct, INumber<T>
        => typeof(T) == typeof(double)
            ? (int)Unsafe.BitCast<T, double>(value)
            : (int)Rational.Floor(Unsafe.As<T, Rational>(ref value)).Numerator;
}

// room for the values of all channels without an allocation
[InlineArray(IccColorTable.MaxChannels)]
internal struct IccChannels<T>
{
    private T element;
}

public abstract partial record IccLutData
{
    /// <summary>
    /// Runs all stages of the tag on table numbers: <paramref name="input"/> holds <see cref="Inputs"/> numbers in $[0,1]$,
    /// <paramref name="output"/> receives <see cref="Outputs"/>. Connection space values are numbers of an
    /// <see cref="IccPcsEncoding"/>. Curves and interpolation are exact with rational numbers where the curve is, see
    /// <see cref="IccCurve"/>.
    /// </summary>
    public void Evaluate<T>(
        ReadOnlySpan<T> input, Span<T> output, IccInterpolation method = IccInterpolation.Automatic,
        int digits = RationalMath.DefaultDigits)
        where T : struct, INumber<T>
    {
        if (input.Length != Inputs || output.Length != Outputs)
        {
            throw new ArgumentException($"The table takes {Inputs} numbers and gives {Outputs}.", nameof(input));
        }

        ColorDigits.Check(digits);
        CheckMethod(method);
        foreach (var value in input)
        {
            ColorMath<T>.Require(value);
        }

        if (ColorMath<T>.IsIeee)
        {
            var x = default(IccChannels<double>);
            var y = default(IccChannels<double>);
            for (var i = 0; i < input.Length; i++)
            {
                x[i] = double.CreateChecked(input[i]);
            }

            Run<double>(((Span<double>)x)[..Inputs], ((Span<double>)y)[..Outputs], method, matrix: true, 0);
            for (var i = 0; i < output.Length; i++)
            {
                output[i] = T.CreateChecked(y[i]);
            }
        }
        else
        {
            var x = default(IccChannels<Rational>);
            var y = default(IccChannels<Rational>);
            for (var i = 0; i < input.Length; i++)
            {
                x[i] = ColorMath<T>.Exact(input[i]);
            }

            Run<Rational>(((Span<Rational>)x)[..Inputs], ((Span<Rational>)y)[..Outputs], method, matrix: true, IccTransform.Guard(digits));
            for (var i = 0; i < output.Length; i++)
            {
                output[i] = ColorMath<T>.From(ColorDigits.Trim(y[i], digits));
            }
        }
    }

    internal void CheckMethod(IccInterpolation method)
    {
        if (Table is { } table)
        {
            IccColorTable.Check(method, table.Inputs);
        }
        else
        {
            IccColorTable.Check(method, 3);
        }
    }

    // T is double or Rational; lengths and method are checked. matrix: apply the matrix of mft, which is for XYZ input only
    internal abstract void Run<T>(ReadOnlySpan<T> input, Span<T> output, IccInterpolation method, bool matrix, int digits)
        where T : struct, INumber<T>;

    private protected static void Apply<T>(ReadOnlySpan<IccCurve> curves, Span<T> values, int digits)
        where T : struct, INumber<T>
    {
        for (var i = 0; i < curves.Length; i++)
        {
            values[i] = Apply(curves[i], values[i], digits);
        }
    }

    private protected static T Apply<T>(IccCurve curve, T value, int digits)
        where T : struct, INumber<T>
    {
        if (typeof(T) == typeof(double))
        {
            return Unsafe.BitCast<double, T>(curve.Forward(Unsafe.BitCast<T, double>(value)));
        }

        var exact = curve.Forward(Unsafe.As<T, Rational>(ref value), digits);
        return Unsafe.As<Rational, T>(ref exact);
    }

    // M v + o on three values, clipped
    private protected static void Apply<T>(IccTableMatrix matrix, Span<T> values)
        where T : struct, INumber<T>
    {
        var (o1, o2, o3) = matrix.Offset;
        if (typeof(T) == typeof(double))
        {
            var v = Unsafe.BitCast<Span<T>, Span<double>>(values);
            var (x, y, z) = matrix.Linear.As<double>().Apply(v[0], v[1], v[2]);
            (v[0], v[1], v[2]) = (
                Math.Clamp(x + o1.ToDouble(), 0, 1), Math.Clamp(y + o2.ToDouble(), 0, 1), Math.Clamp(z + o3.ToDouble(), 0, 1));
        }
        else
        {
            ref var first = ref Unsafe.As<T, Rational>(ref values[0]);
            ref var second = ref Unsafe.As<T, Rational>(ref values[1]);
            ref var third = ref Unsafe.As<T, Rational>(ref values[2]);
            var (x, y, z) = matrix.Linear.Apply(first, second, third);
            (first, second, third) = (Unit(x + o1), Unit(y + o2), Unit(z + o3));
        }

        static Rational Unit(Rational v) => v < 0 ? Rational.Zero : v > 1 ? Rational.One : v;
    }
}

public abstract partial record IccLegacyLutData
{
    internal override void Run<T>(ReadOnlySpan<T> input, Span<T> output, IccInterpolation method, bool matrix, int digits)
    {
        var buffer = default(IccChannels<T>);
        var values = ((Span<T>)buffer)[..Inputs];
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = T.Clamp(input[i], T.Zero, T.One);
        }

        if (matrix && !Matrix.IsIdentity)
        {
            Apply(Matrix, values);
        }

        for (var i = 0; i < values.Length; i++)
        {
            values[i] = Apply(InputCurves[i], values[i], digits);
        }

        Table!.Sample<T>(values, output, method);
        for (var i = 0; i < output.Length; i++)
        {
            output[i] = Apply(OutputCurves[i], output[i], digits);
        }
    }
}

public abstract partial record IccStagedLutData
{
    private protected void RunStages<T>(ReadOnlySpan<T> input, Span<T> output, IccInterpolation method, int digits, bool toConnection)
        where T : struct, INumber<T>
    {
        var buffer = default(IccChannels<T>);
        var next = default(IccChannels<T>);
        var values = ((Span<T>)buffer)[..Inputs];
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = T.Clamp(input[i], T.Zero, T.One);
        }

        if (toConnection)
        {
            Apply(ACurves.AsSpan(), values, digits);
            if (Table is { } table)
            {
                table.Sample<T>(values, ((Span<T>)next)[..Outputs], method);
                values = ((Span<T>)next)[..Outputs];
            }

            Apply(MCurves.AsSpan(), values, digits);
            if (Matrix is { } matrix)
            {
                Apply(matrix, values);
            }

            Apply(BCurves.AsSpan(), values, digits);
        }
        else
        {
            Apply(BCurves.AsSpan(), values, digits);
            if (Matrix is { } matrix)
            {
                Apply(matrix, values);
            }

            Apply(MCurves.AsSpan(), values, digits);
            if (Table is { } table)
            {
                table.Sample<T>(values, ((Span<T>)next)[..Outputs], method);
                values = ((Span<T>)next)[..Outputs];
            }

            Apply(ACurves.AsSpan(), values, digits);
        }

        values.CopyTo(output);
    }
}
