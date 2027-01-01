using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace AxiomSharp.Colors;

// bytes of the table types; every size and offset is checked before anything is allocated
internal static class IccLutCodec
{
    private const int LegacyHeader = 48;
    private const int StagedHeader = 32;
    private const int TableHeader = 20;

    internal static IccLegacyLutData ReadLegacy(ReadOnlySpan<byte> d, int at, string tag, int width)
    {
        var head = width == 1 ? LegacyHeader : LegacyHeader + 4;
        if (d.Length < head)
        {
            throw new IccFormatException($"A table needs {head} bytes of header, not {d.Length}", at + d.Length, tag);
        }

        var (inputs, outputs, grid) = (d[8], d[9], d[10]);
        Channels(inputs, at + 8, tag);
        Channels(outputs, at + 9, tag);
        if (grid < 2)
        {
            throw new IccFormatException($"A table with {grid} grid points", at + 10, tag);
        }

        var (inputEntries, outputEntries) = width == 1
            ? (256, 256)
            : ((int)BinaryPrimitives.ReadUInt16BigEndian(d[48..]), (int)BinaryPrimitives.ReadUInt16BigEndian(d[50..]));
        if (inputEntries is < 2 or > IccLut16Data.MaxEntries || outputEntries is < 2 or > IccLut16Data.MaxEntries)
        {
            throw new IccFormatException($"Curves of {inputEntries} and {outputEntries} entries", at + 48, tag);
        }

        var points = Enumerable.Repeat((int)grid, inputs).ToImmutableArray();
        var room = d.Length - head;
        var count = IccColorTable.Count(points, outputs, room / width);
        if (count < 0 || ((long)inputs * inputEntries + count + (long)outputs * outputEntries) * width > room)
        {
            throw new IccFormatException(
                $"A grid of {grid} points in {inputs} dimensions does not fit into {d.Length} bytes", at + 10, tag);
        }

        var matrix = new IccTableMatrix(ReadMatrix(d[12..]));
        if (inputs != 3 && !matrix.IsIdentity)
        {
            matrix = IccTableMatrix.Identity; // meaningless here; the block keeps the bytes
        }

        var p = head;
        var input = Curves(d, ref p, inputs, inputEntries, width);
        var values = Values(d, ref p, count, width);
        var output = Curves(d, ref p, outputs, outputEntries, width);
        var table = new IccColorTable(points, outputs, values, width);
        var block = ImmutableArray.Create(d);
        return width == 1
            ? new IccLut8Data(block, input, table, output, matrix)
            : new IccLut16Data(block, input, table, output, matrix);
    }

    internal static ImmutableArray<byte> WriteLegacy(IccLegacyLutData lut, int width)
    {
        var table = lut.Table!;
        var head = width == 1 ? LegacyHeader : LegacyHeader + 4;
        var (n, m) = (lut.InputCurves[0].Entries.Length, lut.OutputCurves[0].Entries.Length);
        var size = head + ((((long)lut.Inputs * n) + table.Values.Length + ((long)lut.Outputs * m)) * width);
        var b = New(width == 1 ? "mft1"u8 : "mft2"u8, size);
        b[8] = (byte)lut.Inputs;
        b[9] = (byte)lut.Outputs;
        b[10] = (byte)table.GridPoints[0];
        WriteMatrix(b.AsSpan(12), lut.Matrix.Linear);
        if (width == 2)
        {
            BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(48), (ushort)n);
            BinaryPrimitives.WriteUInt16BigEndian(b.AsSpan(50), (ushort)m);
        }

        var p = head;
        foreach (var curve in lut.InputCurves)
        {
            WriteValues(b, ref p, curve.Entries, width);
        }

        WriteValues(b, ref p, table.Values, width);
        foreach (var curve in lut.OutputCurves)
        {
            WriteValues(b, ref p, curve.Entries, width);
        }

        return ImmutableCollectionsMarshal.AsImmutableArray(b);
    }

    internal static IccStagedLutData ReadStaged(ReadOnlySpan<byte> d, int at, string tag, bool toConnection)
    {
        if (d.Length < StagedHeader)
        {
            throw new IccFormatException($"A table needs {StagedHeader} bytes of header, not {d.Length}", at + d.Length, tag);
        }

        var (inputs, outputs) = (d[8], d[9]);
        Channels(inputs, at + 8, tag);
        Channels(outputs, at + 9, tag);
        var offsets = new int[5]; // B, matrix, M, table, A
        for (var i = 0; i < 5; i++)
        {
            var offset = BinaryPrimitives.ReadUInt32BigEndian(d[(12 + (4 * i))..]);
            if (offset != 0 && (offset < StagedHeader || offset >= (uint)d.Length))
            {
                throw new IccFormatException($"The offset {offset} lies outside of the tag", at + 12 + (4 * i), tag);
            }

            offsets[i] = (int)offset;
        }

        var (pcs, device) = toConnection ? ((int)outputs, (int)inputs) : (inputs, outputs);
        var (hasB, hasMatrix, hasM, hasTable, hasA) = (offsets[0] != 0, offsets[1] != 0, offsets[2] != 0, offsets[3] != 0, offsets[4] != 0);
        if (!hasB || hasMatrix != hasM || hasTable != hasA || (!hasTable && inputs != outputs) || (hasMatrix && pcs != 3))
        {
            throw new IccFormatException("This combination of curves, matrix and table is not possible", at + 12, tag);
        }

        var ranges = new List<(int Start, int End)>();
        var b = ReadCurves(d, offsets[0], pcs, at, tag, ranges);
        var m = hasM ? ReadCurves(d, offsets[2], pcs, at, tag, ranges) : [];
        var a = hasA ? ReadCurves(d, offsets[4], device, at, tag, ranges) : [];
        IccTableMatrix? matrix = null;
        if (hasMatrix)
        {
            var p = offsets[1];
            if (p > d.Length - 48)
            {
                throw new IccFormatException("The matrix does not fit into the tag", at + p, tag);
            }

            ranges.Add((p, p + 48));
            matrix = new IccTableMatrix(ReadMatrix(d[p..]), (Fixed(d[(p + 36)..]), Fixed(d[(p + 40)..]), Fixed(d[(p + 44)..])));
        }

        IccColorTable? table = null;
        if (hasTable)
        {
            var p = offsets[3];
            if (p > d.Length - TableHeader)
            {
                throw new IccFormatException("The table header does not fit into the tag", at + p, tag);
            }

            var points = ImmutableArray.CreateBuilder<int>(inputs);
            for (var i = 0; i < inputs; i++)
            {
                if (d[p + i] < 2)
                {
                    throw new IccFormatException($"A table with {d[p + i]} grid points", at + p + i, tag);
                }

                points.Add(d[p + i]);
            }

            var width = d[p + 16];
            if (width is not (1 or 2))
            {
                throw new IccFormatException($"A table precision of {width} bytes", at + p + 16, tag);
            }

            var grid = points.MoveToImmutable();
            var count = IccColorTable.Count(grid, outputs, (d.Length - p - TableHeader) / width);
            if (count < 0)
            {
                throw new IccFormatException("The grid does not fit into the tag", at + p, tag);
            }

            ranges.Add((p, p + TableHeader + (count * width)));
            var q = p + TableHeader;
            table = new IccColorTable(grid, outputs, Values(d, ref q, count, width), width);
        }

        // shared elements are equal ranges, everything else must be disjoint
        ranges.Sort();
        for (var i = 1; i < ranges.Count; i++)
        {
            if (ranges[i] != ranges[i - 1] && ranges[i].Start < ranges[i - 1].End)
            {
                throw new IccFormatException("Elements of the table tag overlap", at + ranges[i].Start, tag);
            }
        }

        foreach (var curve in a.Concat(m).Concat(b))
        {
            try
            {
                curve.Validate(inverse: false);
            }
            catch (NotSupportedException e)
            {
                throw new IccFormatException(e.Message, at, tag);
            }
        }

        var block = ImmutableArray.Create(d);
        return toConnection
            ? new IccLutAToBData(block, inputs, outputs, a, table, m, matrix, b)
            : new IccLutBToAData(block, inputs, outputs, a, table, m, matrix, b);
    }

    internal static ImmutableArray<byte> WriteStaged(IccStagedLutData lut, string type)
    {
        var bytes = new List<byte>(new byte[StagedHeader]);
        var offsets = new int[5];
        Append(0, Encode(lut.BCurves));
        if (lut.Matrix is { } matrix)
        {
            var m = new byte[48];
            WriteMatrix(m, matrix.Linear);
            IccProfile.WriteFixed(m.AsSpan(36), matrix.Offset.X);
            IccProfile.WriteFixed(m.AsSpan(40), matrix.Offset.Y);
            IccProfile.WriteFixed(m.AsSpan(44), matrix.Offset.Z);
            Append(1, m);
            Append(2, Encode(lut.MCurves));
        }

        if (lut.Table is { } table)
        {
            var t = new byte[TableHeader + ((long)table.Values.Length * table.Precision)];
            for (var i = 0; i < table.Inputs; i++)
            {
                t[i] = (byte)table.GridPoints[i];
            }

            t[16] = (byte)table.Precision;
            var p = TableHeader;
            WriteValues(t, ref p, table.Values, table.Precision);
            Append(3, t);
            Append(4, Encode(lut.ACurves));
        }

        if (bytes.Count > IccProfile.MaxSize)
        {
            throw new ArgumentException("The profile is too large.");
        }

        var result = bytes.ToArray();
        System.Text.Encoding.Latin1.GetBytes(type, result);
        result[8] = (byte)lut.Inputs;
        result[9] = (byte)lut.Outputs;
        for (var i = 0; i < 5; i++)
        {
            BinaryPrimitives.WriteUInt32BigEndian(result.AsSpan(12 + (4 * i)), (uint)offsets[i]);
        }

        return ImmutableCollectionsMarshal.AsImmutableArray(result);

        void Append(int slot, byte[] element)
        {
            offsets[slot] = bytes.Count;
            bytes.AddRange(element);
            Pad(bytes);
        }

        static byte[] Encode(ImmutableArray<IccCurve> curves)
        {
            var all = new List<byte>();
            foreach (var curve in curves)
            {
                all.AddRange(IccProfile.Encode(curve));
                Pad(all);
            }

            return [.. all];
        }

        static void Pad(List<byte> list)
        {
            while (list.Count % 4 != 0)
            {
                list.Add(0);
            }
        }
    }

    private static ImmutableArray<IccCurve> ReadCurves(
        ReadOnlySpan<byte> d, int start, int count, int at, string tag, List<(int, int)> ranges)
    {
        var curves = ImmutableArray.CreateBuilder<IccCurve>(count);
        var (p, end) = (start, start);
        for (var i = 0; i < count; i++)
        {
            if (p > d.Length - 12)
            {
                throw new IccFormatException("A curve does not fit into the tag", at + p, tag);
            }

            var c = d[p..];
            long length;
            if (c[..4].SequenceEqual("curv"u8))
            {
                length = 12 + (2L * BinaryPrimitives.ReadUInt32BigEndian(c[8..]));
            }
            else if (c[..4].SequenceEqual("para"u8))
            {
                var function = BinaryPrimitives.ReadUInt16BigEndian(c[8..]);
                if (function > 4)
                {
                    throw new IccFormatException($"Unknown parametric function {function}", at + p + 8, tag);
                }

                length = 12 + (4L * IccParametricCurve.ParameterCount(function));
            }
            else
            {
                throw new IccFormatException("A curve of type 'curv' or 'para' is expected", at + p, tag);
            }

            if (length > c.Length)
            {
                throw new IccFormatException($"A curve of {length} bytes does not fit into the tag", at + p, tag);
            }

            curves.Add(c[0] == (byte)'c'
                ? IccProfile.ParseCurve(c[..(int)length], at + p, tag)
                : IccProfile.ParseParametric(c[..(int)length], at + p, tag));
            end = p + (int)length;
            p += ((int)length + 3) & ~3;
        }

        ranges.Add((start, end));
        return curves.MoveToImmutable();
    }

    private static void Channels(int count, int offset, string tag)
    {
        if (count is < 1 or > IccColorTable.MaxChannels)
        {
            throw new IccFormatException($"A table tag of {count} channels", offset, tag);
        }
    }

    private static Rational Fixed(ReadOnlySpan<byte> d) => new(BinaryPrimitives.ReadInt32BigEndian(d), 65536);

    private static ColorMatrix ReadMatrix(ReadOnlySpan<byte> d)
        => ColorMatrix.FromRows(
            Fixed(d), Fixed(d[4..]), Fixed(d[8..]), Fixed(d[12..]), Fixed(d[16..]), Fixed(d[20..]), Fixed(d[24..]), Fixed(d[28..]),
            Fixed(d[32..]));

    private static void WriteMatrix(Span<byte> target, ColorMatrix matrix)
    {
        for (var i = 0; i < 9; i++)
        {
            IccProfile.WriteFixed(target[(4 * i)..], matrix[i / 3, i % 3]);
        }
    }

    private static byte[] New(ReadOnlySpan<byte> type, long size)
    {
        if (size > IccProfile.MaxSize)
        {
            throw new ArgumentException("The profile is too large.");
        }

        var block = new byte[size];
        type.CopyTo(block);
        return block;
    }

    // 8-bit codes v stand for v/255 = 257 v / 65535
    private static ImmutableArray<ushort> Values(ReadOnlySpan<byte> d, ref int p, int count, int width)
    {
        var values = new ushort[count];
        for (var i = 0; i < count; i++)
        {
            values[i] = width == 1 ? (ushort)(d[p + i] * 257) : BinaryPrimitives.ReadUInt16BigEndian(d[(p + (2 * i))..]);
        }

        p += count * width;
        return ImmutableCollectionsMarshal.AsImmutableArray(values);
    }

    private static void WriteValues(Span<byte> target, ref int p, ImmutableArray<ushort> values, int width)
    {
        foreach (var v in values)
        {
            if (width == 1)
            {
                target[p] = (byte)(v / 257);
            }
            else
            {
                BinaryPrimitives.WriteUInt16BigEndian(target[p..], v);
            }

            p += width;
        }
    }

    private static ImmutableArray<IccTableCurve> Curves(ReadOnlySpan<byte> d, ref int p, int count, int entries, int width)
    {
        var curves = ImmutableArray.CreateBuilder<IccTableCurve>(count);
        for (var i = 0; i < count; i++)
        {
            curves.Add(new IccTableCurve(Values(d, ref p, entries, width)));
        }

        return curves.MoveToImmutable();
    }
}
