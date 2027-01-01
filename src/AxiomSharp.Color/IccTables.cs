using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Runtime.InteropServices;

namespace AxiomSharp.Colors;

/// <summary>
/// The colour table (CLUT) of a profile: a grid with <see cref="GridPoints"/>[i] points along input <c>i</c>, equally spaced
/// on $[0,1]$, and <see cref="Outputs"/> numbers in every node. The first input varies slowest.
/// </summary>
public sealed partial class IccColorTable : IEquatable<IccColorTable>
{
    /// <summary>The largest number of channels of a table.</summary>
    public const int MaxChannels = 15;

    /// <summary>Creates a table from 16-bit codes, 65535 standing for 1.</summary>
    /// <param name="gridPoints">Points along each input, 2 to 255.</param>
    /// <param name="outputs">Numbers per node, 1 to 15.</param>
    /// <param name="values">All nodes, the first input varying slowest, the outputs of a node next to each other.</param>
    /// <param name="precision">Bytes per value in a file, 1 or 2; with 1 every value must be a multiple of 257.</param>
    public IccColorTable(ImmutableArray<int> gridPoints, int outputs, ImmutableArray<ushort> values, int precision = 2)
    {
        if (gridPoints.IsDefault || gridPoints.Length is < 1 or > MaxChannels || gridPoints.Any(g => g is < 2 or > 255))
        {
            throw new ArgumentException("A table has 1 to 15 inputs with 2 to 255 grid points each.", nameof(gridPoints));
        }

        if (outputs is < 1 or > MaxChannels)
        {
            throw new ArgumentOutOfRangeException(nameof(outputs), outputs, "A table has 1 to 15 outputs.");
        }

        if (precision is not (1 or 2))
        {
            throw new ArgumentOutOfRangeException(nameof(precision), precision, "The precision is 1 or 2 bytes.");
        }

        var count = Count(gridPoints, outputs, IccProfile.MaxSize);
        if (values.IsDefault || values.Length != count)
        {
            throw new ArgumentException($"The grid needs {(count < 0 ? "too many" : count)} values.", nameof(values));
        }

        if (precision == 1 && values.Any(v => v % 257 != 0))
        {
            throw new ArgumentException("An 8-bit table holds multiples of 257 only.", nameof(values));
        }

        (GridPoints, Outputs, Values, Precision) = (gridPoints, outputs, values, precision);
    }

    /// <summary>Number of inputs.</summary>
    public int Inputs => GridPoints.Length;

    /// <summary>Number of outputs.</summary>
    public int Outputs { get; }

    /// <summary>Grid points along each input.</summary>
    public ImmutableArray<int> GridPoints { get; }

    /// <summary>The codes of all nodes, 65535 standing for 1.</summary>
    public ImmutableArray<ushort> Values { get; }

    /// <summary>Bytes per value in a file: 1 or 2.</summary>
    public int Precision { get; }

    /// <inheritdoc/>
    public bool Equals(IccColorTable? other)
        => other is not null && Outputs == other.Outputs && Precision == other.Precision
            && GridPoints.AsSpan().SequenceEqual(other.GridPoints.AsSpan()) && Values.AsSpan().SequenceEqual(other.Values.AsSpan());

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as IccColorTable);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Outputs, Inputs, Values.Length);

    // number of values, or -1 if above the limit
    internal static int Count(ImmutableArray<int> grid, int outputs, int limit)
    {
        long count = outputs;
        foreach (var g in grid)
        {
            count *= g;
            if (count > limit)
            {
                return -1;
            }
        }

        return count > limit ? -1 : (int)count;
    }
}

/// <summary>The matrix step of a table: $v' = M v + o$, clipped to $[0,1]$. The numbers are s15Fixed16.</summary>
public sealed record IccTableMatrix
{
    /// <summary>Creates the step; without an offset it is zero.</summary>
    public IccTableMatrix(ColorMatrix linear, (Rational X, Rational Y, Rational Z) offset = default)
    {
        ArgumentNullException.ThrowIfNull(linear);
        (Linear, Offset) = (linear, offset);
    }

    /// <summary>The matrix $M$.</summary>
    public ColorMatrix Linear { get; }

    /// <summary>The offset $o$.</summary>
    public (Rational X, Rational Y, Rational Z) Offset { get; }

    /// <summary>The unit matrix without offset.</summary>
    public static IccTableMatrix Identity { get; } = new(ColorMatrix.FromRows(1, 0, 0, 0, 1, 0, 0, 0, 1));

    internal bool IsIdentity => Linear.Equals(Identity.Linear) && Offset.X == 0 && Offset.Y == 0 && Offset.Z == 0;
}

/// <summary>
/// The data of a table tag (<c>A2B0</c>..<c>A2B2</c>, <c>B2A0</c>..<c>B2A2</c>, <c>gamt</c>): curves, matrix and colour table in
/// the order of its type. A block that was read is written back byte for byte, and two objects are equal if their blocks are.
/// </summary>
public abstract partial record IccLutData : IccTagData
{
    private protected IccLutData(ImmutableArray<byte> block, int inputs, int outputs, IccColorTable? table)
        => (Block, Inputs, Outputs, Table) = (block, inputs, outputs, table);

    /// <summary>Number of input channels.</summary>
    public int Inputs { get; }

    /// <summary>Number of output channels.</summary>
    public int Outputs { get; }

    /// <summary>The colour table, or <c>null</c> (only <c>mAB</c> and <c>mBA</c> can do without).</summary>
    public IccColorTable? Table { get; }

    internal ImmutableArray<byte> Block { get; private protected init; }

    private protected bool SameBlock(IccLutData? other) => other is not null && Block.AsSpan().SequenceEqual(other.Block.AsSpan());

    private protected int BlockHash() => HashCode.Combine(Block.Length, Inputs, Outputs);
}

/// <summary>
/// The types <c>mft1</c> (lut8Type) and <c>mft2</c> (lut16Type): matrix (only for XYZ input), one table curve per input, the
/// colour table, one table curve per output.
/// </summary>
public abstract partial record IccLegacyLutData : IccLutData
{
    private protected IccLegacyLutData(
        ImmutableArray<byte> block, ImmutableArray<IccTableCurve> input, IccColorTable table, ImmutableArray<IccTableCurve> output,
        IccTableMatrix matrix)
        : base(block, table.Inputs, table.Outputs, table)
        => (InputCurves, OutputCurves, Matrix) = (input, output, matrix);

    /// <summary>The curves in front of the table, one per input.</summary>
    public ImmutableArray<IccTableCurve> InputCurves { get; }

    /// <summary>The curves behind the table, one per output.</summary>
    public ImmutableArray<IccTableCurve> OutputCurves { get; }

    /// <summary>The matrix in front of the input curves; the unit matrix unless the input is XYZ. It has no offset.</summary>
    public IccTableMatrix Matrix { get; }

    private static protected void Check(
        ImmutableArray<IccTableCurve> input, IccColorTable table, ImmutableArray<IccTableCurve> output, IccTableMatrix matrix)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(matrix);
        if (table.GridPoints.Any(g => g != table.GridPoints[0]))
        {
            throw new ArgumentException("This type has the same number of grid points along every input.", nameof(table));
        }

        if (input.IsDefault || input.Length != table.Inputs || input.Any(c => c is null))
        {
            throw new ArgumentException($"The table needs {table.Inputs} input curves.", nameof(input));
        }

        if (output.IsDefault || output.Length != table.Outputs || output.Any(c => c is null))
        {
            throw new ArgumentException($"The table needs {table.Outputs} output curves.", nameof(output));
        }

        if (matrix.Offset.X != 0 || matrix.Offset.Y != 0 || matrix.Offset.Z != 0)
        {
            throw new ArgumentException("This type has no matrix offset.", nameof(matrix));
        }

        if (table.Inputs != 3 && !matrix.IsIdentity)
        {
            throw new ArgumentException("A matrix needs three inputs.", nameof(matrix));
        }
    }
}

/// <summary>The type <c>mft1</c>: curves of 256 entries and a table of 8-bit codes.</summary>
public sealed partial record IccLut8Data : IccLegacyLutData
{
    /// <summary>Creates the data; curves have 256 entries, curves and table hold multiples of 257.</summary>
    public IccLut8Data(
        ImmutableArray<IccTableCurve> inputCurves, IccColorTable table, ImmutableArray<IccTableCurve> outputCurves,
        IccTableMatrix? matrix = null)
        : base([], inputCurves, table, outputCurves, matrix ?? IccTableMatrix.Identity)
    {
        Check(inputCurves, table, outputCurves, Matrix);
        if (table.Precision != 1)
        {
            throw new ArgumentException("An mft1 table has precision 1.", nameof(table));
        }

        if (inputCurves.Concat(outputCurves).Any(c => c.Entries.Length != 256 || c.Entries.Any(v => v % 257 != 0)))
        {
            throw new ArgumentException("The curves of mft1 have 256 entries that are multiples of 257.", nameof(inputCurves));
        }

        Block = IccLutCodec.WriteLegacy(this, 1);
    }

    internal IccLut8Data(
        ImmutableArray<byte> block, ImmutableArray<IccTableCurve> input, IccColorTable table, ImmutableArray<IccTableCurve> output,
        IccTableMatrix matrix)
        : base(block, input, table, output, matrix)
    {
    }

    /// <inheritdoc/>
    public override string TypeSignature => "mft1";

    /// <inheritdoc/>
    public bool Equals(IccLut8Data? other) => SameBlock(other);

    /// <inheritdoc/>
    public override int GetHashCode() => BlockHash();
}

/// <summary>
/// The type <c>mft2</c>: curves of 2 to 4096 entries (all inputs the same number, all outputs too) and a table of 16-bit codes.
/// Lab values use <see cref="IccPcsEncoding.LabLegacy"/>.
/// </summary>
public sealed partial record IccLut16Data : IccLegacyLutData
{
    /// <summary>The largest number of curve entries.</summary>
    public const int MaxEntries = 4096;

    /// <summary>Creates the data.</summary>
    public IccLut16Data(
        ImmutableArray<IccTableCurve> inputCurves, IccColorTable table, ImmutableArray<IccTableCurve> outputCurves,
        IccTableMatrix? matrix = null)
        : base([], inputCurves, table, outputCurves, matrix ?? IccTableMatrix.Identity)
    {
        Check(inputCurves, table, outputCurves, Matrix);
        foreach (var curves in new[] { inputCurves, outputCurves })
        {
            if (curves.Any(c => c.Entries.Length > MaxEntries || c.Entries.Length != curves[0].Entries.Length))
            {
                throw new ArgumentException("The curves of mft2 have the same number of entries, at most 4096.", nameof(inputCurves));
            }
        }

        if (table.Precision != 2)
        {
            throw new ArgumentException("An mft2 table has precision 2.", nameof(table));
        }

        Block = IccLutCodec.WriteLegacy(this, 2);
    }

    internal IccLut16Data(
        ImmutableArray<byte> block, ImmutableArray<IccTableCurve> input, IccColorTable table, ImmutableArray<IccTableCurve> output,
        IccTableMatrix matrix)
        : base(block, input, table, output, matrix)
    {
    }

    /// <inheritdoc/>
    public override string TypeSignature => "mft2";

    /// <inheritdoc/>
    public bool Equals(IccLut16Data? other) => SameBlock(other);

    /// <inheritdoc/>
    public override int GetHashCode() => BlockHash();
}

/// <summary>
/// The types <c>mAB </c> and <c>mBA </c> of version 4: up to three sets of curves, a matrix with offset and a colour table. The B
/// curves are always there; M curves come with the matrix, A curves with the table. The connection space side is that of the B
/// curves.
/// </summary>
public abstract partial record IccStagedLutData : IccLutData
{
    private protected IccStagedLutData(
        ImmutableArray<byte> block, int inputs, int outputs, ImmutableArray<IccCurve> a, IccColorTable? table,
        ImmutableArray<IccCurve> m, IccTableMatrix? matrix, ImmutableArray<IccCurve> b)
        : base(block, inputs, outputs, table)
        => (ACurves, MCurves, Matrix, BCurves) = (a, m, matrix, b);

    private static protected int Length(ImmutableArray<IccCurve> curves)
        => curves.IsDefault ? throw new ArgumentException("The B curves are needed.", nameof(curves)) : curves.Length;

    /// <summary>Curves on the device side of the table; empty without a table.</summary>
    public ImmutableArray<IccCurve> ACurves { get; }

    /// <summary>Curves between table and matrix; empty without a matrix.</summary>
    public ImmutableArray<IccCurve> MCurves { get; }

    /// <summary>The matrix with offset, or <c>null</c>.</summary>
    public IccTableMatrix? Matrix { get; }

    /// <summary>Curves on the connection space side.</summary>
    public ImmutableArray<IccCurve> BCurves { get; }

    private static protected void Check(
        int inputs, int outputs, int pcs, int device, ImmutableArray<IccCurve> a, IccColorTable? table, ImmutableArray<IccCurve> m,
        IccTableMatrix? matrix, ImmutableArray<IccCurve> b)
    {
        if (inputs is < 1 or > IccColorTable.MaxChannels || outputs is < 1 or > IccColorTable.MaxChannels)
        {
            throw new ArgumentException("A table tag has 1 to 15 channels on each side.", nameof(b));
        }

        if (b.Length != pcs || b.Any(c => c is null))
        {
            throw new ArgumentException($"There are {pcs} B curves.", nameof(b));
        }

        if (matrix is null ? m.Length != 0 : m.Length != pcs || pcs != 3 || m.Any(c => c is null))
        {
            throw new ArgumentException("A matrix comes with three M curves and three channels on its side.", nameof(m));
        }

        if (table is null ? a.Length != 0 || inputs != outputs
            : a.Length != device || a.Any(c => c is null) || table.Inputs != inputs || table.Outputs != outputs)
        {
            throw new ArgumentException(
                $"A table comes with {device} A curves and {inputs} inputs, {outputs} outputs; without it both sides have equally many channels.",
                nameof(table));
        }

        foreach (var curve in a.Concat(m).Concat(b))
        {
            curve.Validate(inverse: false);
        }
    }
}

/// <summary>The type <c>mAB </c> (device to connection space): A curves, table, M curves, matrix, B curves.</summary>
public sealed partial record IccLutAToBData : IccStagedLutData
{
    /// <summary>Creates the data. Curves are given as far as the stages exist, see <see cref="IccStagedLutData"/>.</summary>
    public IccLutAToBData(
        ImmutableArray<IccCurve> bCurves, IccColorTable? table = null, ImmutableArray<IccCurve> aCurves = default,
        IccTableMatrix? matrix = null, ImmutableArray<IccCurve> mCurves = default)
        : base(
            [], table?.Inputs ?? Length(bCurves), Length(bCurves), aCurves.IsDefault ? [] : aCurves, table,
            mCurves.IsDefault ? [] : mCurves, matrix, bCurves)
    {
        Check(Inputs, Outputs, Outputs, Inputs, ACurves, table, MCurves, matrix, bCurves);
        Block = IccLutCodec.WriteStaged(this, "mAB ");
    }

    internal IccLutAToBData(
        ImmutableArray<byte> block, int inputs, int outputs, ImmutableArray<IccCurve> a, IccColorTable? table,
        ImmutableArray<IccCurve> m, IccTableMatrix? matrix, ImmutableArray<IccCurve> b)
        : base(block, inputs, outputs, a, table, m, matrix, b)
    {
    }

    /// <inheritdoc/>
    public override string TypeSignature => "mAB ";

    internal override void Run<T>(ReadOnlySpan<T> input, Span<T> output, IccInterpolation method, bool matrix, int digits)
        => RunStages(input, output, method, digits, toConnection: true);

    /// <inheritdoc/>
    public bool Equals(IccLutAToBData? other) => SameBlock(other);

    /// <inheritdoc/>
    public override int GetHashCode() => BlockHash();
}

/// <summary>The type <c>mBA </c> (connection space to device): B curves, matrix, M curves, table, A curves.</summary>
public sealed partial record IccLutBToAData : IccStagedLutData
{
    /// <summary>Creates the data. Curves are given as far as the stages exist, see <see cref="IccStagedLutData"/>.</summary>
    public IccLutBToAData(
        ImmutableArray<IccCurve> bCurves, IccColorTable? table = null, ImmutableArray<IccCurve> aCurves = default,
        IccTableMatrix? matrix = null, ImmutableArray<IccCurve> mCurves = default)
        : base(
            [], Length(bCurves), table?.Outputs ?? Length(bCurves), aCurves.IsDefault ? [] : aCurves, table,
            mCurves.IsDefault ? [] : mCurves, matrix, bCurves)
    {
        Check(Inputs, Outputs, Inputs, Outputs, ACurves, table, MCurves, matrix, bCurves);
        Block = IccLutCodec.WriteStaged(this, "mBA ");
    }

    internal IccLutBToAData(
        ImmutableArray<byte> block, int inputs, int outputs, ImmutableArray<IccCurve> a, IccColorTable? table,
        ImmutableArray<IccCurve> m, IccTableMatrix? matrix, ImmutableArray<IccCurve> b)
        : base(block, inputs, outputs, a, table, m, matrix, b)
    {
    }

    /// <inheritdoc/>
    public override string TypeSignature => "mBA ";

    internal override void Run<T>(ReadOnlySpan<T> input, Span<T> output, IccInterpolation method, bool matrix, int digits)
        => RunStages(input, output, method, digits, toConnection: false);

    /// <inheritdoc/>
    public bool Equals(IccLutBToAData? other) => SameBlock(other);

    /// <inheritdoc/>
    public override int GetHashCode() => BlockHash();
}
