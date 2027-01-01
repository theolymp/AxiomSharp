using System.Globalization;
#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Notation;

namespace AxiomSharp.Logic;

/// <summary>Value of a cell of a <see cref="KarnaughMap"/>.</summary>
public enum KarnaughCell
{
    /// <summary>The function is 0.</summary>
    Zero = 0,
    /// <summary>The function is 1.</summary>
    One = 1,
    /// <summary>Don't care: the function may be 0 or 1.</summary>
    DontCare = 2,
}

/// <summary>
/// A rectangular group of a Karnaugh map: a subcube of the Boolean cube, i.e. $2^k$ cells that agree in $n-k$ variables.
/// </summary>
/// <param name="Pattern">The term over <c>0</c>, <c>1</c>, <c>-</c> (dash = variable eliminated), first variable first.</param>
/// <param name="Term">The product (for groups of ones) or sum (for groups of zeros) of the fixed variables.</param>
/// <param name="Cells">All minterm indices in the group (ascending), including don't-care cells that the group uses.</param>
/// <param name="IsEssential">The group is the only prime group covering some required cell.</param>
/// <param name="WrapsAround">The group is split by the edge of the map (it continues on the opposite side).</param>
public sealed partial record KarnaughGroup(
    string Pattern,
    BooleanExpression Term,
    IReadOnlyList<int> Cells,
    bool IsEssential,
    bool WrapsAround)
{
    /// <summary>Number of cells, a power of two.</summary>
    public int Size => Cells.Count;
}

/// <summary>
/// Karnaugh-Veitch map of a Boolean function of 1 to 8 variables: the truth table in Gray-code order, so that
/// neighbouring cells (also across the map edges) differ in exactly one variable, with the minimal groups.
/// </summary>
/// <remarks>
/// Cell $m$ is the truth table row $m$ (variables sorted by name, the first is the most significant bit). Up to 4 variables
/// the map is one grid with $\lfloor k/2 \rfloor$ row and $k - \lfloor k/2 \rfloor$ column variables ($k = \min(n, 4)$);
/// 5 to 8 variables are 2, 4, 8 or 16 grids ("layers") of 4 variables, selected by the first $n-4$ variables in Gray order, so that
/// cells at the same place in adjacent layers (also the last and the first) are neighbours too. Rows, columns and layers are labelled in Gray code
/// $g(i) = i \oplus (i \gg 1)$.
/// A group of $2^k$ cells eliminates $k$ variables, $x\bar x$ pairs collapsing by $xp \vee \bar x p \equiv p$. The groups are
/// the prime implicants of <see cref="QuineMcCluskey"/>; the cover (fewest groups, then fewest literals) comes from
/// the same exact covering step, so the result is minimal. Groups of zeros give the minimal product of sums.
/// Constructing a map while a recording is active (<see cref="Steps.Capture{T}"/>) reports the worked solution: fill the cells,
/// find the groups, read off the terms.
/// </remarks>
public sealed class KarnaughMap : IMathFormattable
{
    /// <summary>Largest supported number of variables.</summary>
    public const int MaxVariables = 8;

    private readonly KarnaughCell[] _cells;
    private readonly Lazy<(IReadOnlyList<KarnaughGroup> Ones, BooleanExpression Dnf)> _ones;
    private readonly Lazy<(IReadOnlyList<KarnaughGroup> Zeros, BooleanExpression Cnf)> _zeros;

    private KarnaughMap(IReadOnlyList<string> variables, KarnaughCell[] cells)
    {
        Variables = variables;
        _cells = cells;
        _ones = new(() => Solve(false));
        _zeros = new(() => Solve(true));
        Steps.AddFormula("Fill the cells", $@"\sum m({string.Join(", ", Minterms)})" +
            (DontCares.Count > 0 ? $@" + d({string.Join(", ", DontCares)})" : ""), "1 = minterm, - = don't care");
        _ = _ones.Value;
    }

    // ---------- construction ----------

    /// <summary>Map of the function given by <paramref name="expression"/> (1 to 8 variables, sorted by name).</summary>
    public static KarnaughMap From(BooleanExpression expression)
    {
        var variables = expression.GetVariables().OrderBy(v => v, StringComparer.Ordinal).ToList();
        CheckCount(variables.Count);
        var cells = new KarnaughCell[1 << variables.Count];
        var assignment = new Dictionary<string, bool>();
        int n = variables.Count;
        for (int row = 0; row < cells.Length; row++)
        {
            for (int j = 0; j < n; j++)
            {
                assignment[variables[j]] = ((row >> (n - 1 - j)) & 1) == 1;
            }

            cells[row] = expression.Evaluate(assignment) ? KarnaughCell.One : KarnaughCell.Zero;
        }
        return new KarnaughMap(variables, cells);
    }

    /// <summary>Map of a truth table.</summary>
    public static KarnaughMap From(TruthTable table) => From(table.Expression);

    /// <summary>Map over <paramref name="variables"/>, the first the most significant bit, from minterm and don't-care row
    /// numbers.</summary>
    /// <exception cref="ArgumentException">An entry is not a variable or is listed twice.</exception>
    public static KarnaughMap From(IReadOnlyList<BooleanExpression> variables, IEnumerable<int> minterms, IEnumerable<int>? dontCares = null)
        => From(minterms, dontCares, BooleanExpression.NamesOf(variables));

    /// <summary>
    /// Map from minterm and don't-care row numbers. Without <paramref name="variables"/> the number of variables is the
    /// smallest $n \ge 2$ with all indices below $2^n$ and the names are <c>a</c>, <c>b</c>, <c>c</c>, …
    /// </summary>
    public static KarnaughMap From(IEnumerable<int> minterms, IEnumerable<int>? dontCares = null, IReadOnlyList<string>? variables = null)
    {
        var ones = minterms.Distinct().ToList();
        var free = (dontCares ?? []).Distinct().ToList();
        if (ones.Concat(free).Any(m => m < 0))
        {
            throw new ArgumentOutOfRangeException(nameof(minterms), "Row numbers must be non-negative.");
        }

        int max = ones.Concat(free).DefaultIfEmpty(0).Max();
        int n = variables?.Count ?? Math.Max(2, 32 - BitOperations.LeadingZeroCount((uint)max));
        CheckCount(n);
        if (max >= (1 << n))
        {
            throw new ArgumentOutOfRangeException(nameof(minterms), "A row number is outside the truth table.");
        }

        variables ??= Enumerable.Range(0, n).Select(i => ((char)('a' + i)).ToString()).ToList();
        var cells = new KarnaughCell[1 << n];
        foreach (var d in free)
        {
            cells[d] = KarnaughCell.DontCare;
        }

        foreach (var m in ones)
        {
            cells[m] = KarnaughCell.One;
        }

        return new KarnaughMap(variables, cells);
    }

    private static void CheckCount(int n)
    {
        if (n < 1 || n > MaxVariables)
        {
            throw new ArgumentException($"A Karnaugh map needs 1 to {MaxVariables} variables, got {n}.");
        }
    }

    // ---------- layout ----------

    /// <summary>The variable names, the first is the most significant bit of a cell number.</summary>
    public IReadOnlyList<string> Variables { get; }

    /// <summary>Number of variables.</summary>
    public int VariableCount => Variables.Count;

    private int GridVariables => Math.Min(VariableCount, 4);
    private int RowBits => GridVariables / 2;
    private int ColumnBits => GridVariables - RowBits;
    private int LayerBits => VariableCount - GridVariables;

    /// <summary>Variables selecting the grid (empty up to 4 variables), in the order of the layer label.</summary>
    public IReadOnlyList<string> LayerVariables => Variables.Take(LayerBits).ToList();
    /// <summary>Variables labelling the rows.</summary>
    public IReadOnlyList<string> RowVariables => Variables.Skip(LayerBits).Take(RowBits).ToList();
    /// <summary>Variables labelling the columns.</summary>
    public IReadOnlyList<string> ColumnVariables => Variables.Skip(LayerBits + RowBits).ToList();

    /// <summary>Number of grids: 1 up to 4 variables, then $2^{n-4}$ (16 for 8 variables).</summary>
    public int Layers => 1 << LayerBits;
    /// <summary>Number of rows of a grid.</summary>
    public int Rows => 1 << RowBits;
    /// <summary>Number of columns of a grid.</summary>
    public int Columns => 1 << ColumnBits;

    private static int Gray(int i) => i ^ (i >> 1);

    /// <summary>The row label (bits of the row variables) at row position <paramref name="row"/>, Gray order.</summary>
    public int RowLabel(int row) => Gray(row);
    /// <summary>The column label at column position <paramref name="column"/>, Gray order.</summary>
    public int ColumnLabel(int column) => Gray(column);

    /// <summary>The cell number (truth table row) at a position of the map.</summary>
    public int CellNumber(int layer, int row, int column)
        => (Gray(layer) << (RowBits + ColumnBits)) | (Gray(row) << ColumnBits) | Gray(column);

    private (int Layer, int Row, int Column) Position(int cell)
    {
        static int InverseGray(int g) { int i = 0; for (; g != 0; g >>= 1) { i ^= g; } return i; }
        int column = InverseGray(cell & ((1 << ColumnBits) - 1));
        int row = InverseGray((cell >> ColumnBits) & ((1 << RowBits) - 1));
        int layer = InverseGray(cell >> (RowBits + ColumnBits));
        return (layer, row, column);
    }

    // ---------- content ----------

    /// <summary>The value of cell (truth table row) <paramref name="cell"/>.</summary>
    public KarnaughCell this[int cell] => _cells[cell];

    /// <summary>The value at a position of the map.</summary>
    public KarnaughCell this[int layer, int row, int column] => _cells[CellNumber(layer, row, column)];

    /// <summary>Rows where the function is 1.</summary>
    public IReadOnlyList<int> Minterms => Enumerable.Range(0, _cells.Length).Where(i => _cells[i] == KarnaughCell.One).ToList();
    /// <summary>Rows where the function is 0.</summary>
    public IReadOnlyList<int> Maxterms => Enumerable.Range(0, _cells.Length).Where(i => _cells[i] == KarnaughCell.Zero).ToList();
    /// <summary>Don't-care rows.</summary>
    public IReadOnlyList<int> DontCares => Enumerable.Range(0, _cells.Length).Where(i => _cells[i] == KarnaughCell.DontCare).ToList();

    /// <summary>The groups of ones of a minimal cover (don't cares may be used, none is required).</summary>
    public IReadOnlyList<KarnaughGroup> Groups => _ones.Value.Ones;
    /// <summary>The groups of zeros of a minimal cover of the zeros (for the product of sums).</summary>
    public IReadOnlyList<KarnaughGroup> ZeroGroups => _zeros.Value.Zeros;
    /// <summary>The minimal sum of products read off <see cref="Groups"/>; $\bot$ without ones, $\top$ if all cells are 1 or don't care.</summary>
    public BooleanExpression MinimalDnf => _ones.Value.Dnf;
    /// <summary>The minimal product of sums read off <see cref="ZeroGroups"/>; $\top$ without zeros.</summary>
    public BooleanExpression MinimalCnf => _zeros.Value.Cnf;

    /// <summary>All minimal sums of products (equally many groups and literals); <see cref="MinimalDnf"/> is the first.</summary>
    public IReadOnlyList<BooleanExpression> MinimalDnfs => AllMinimal(zeros: false);
    /// <summary>All minimal products of sums (equally many groups and literals); <see cref="MinimalCnf"/> is the first.</summary>
    public IReadOnlyList<BooleanExpression> MinimalCnfs => AllMinimal(zeros: true);

    private IReadOnlyList<BooleanExpression> AllMinimal(bool zeros)
    {
        var required = zeros ? Maxterms : Minterms;
        if (required.Count == 0)
        {
            return [zeros ? MinimalCnf : MinimalDnf];
        }

        return [.. QuineMcCluskey.Minimize(Variables, required, DontCares).MinimalCovers.Select(cover =>
            Combine([.. cover.OrderBy(i => i.Minterms.Min()).Select(i => i.ToPattern(VariableCount))], zeros))];
    }

    private BooleanExpression Combine(IReadOnlyList<string> patterns, bool zeros)
        => patterns.Any(p => p.All(ch => ch == '-')) ? (zeros ? BooleanExpression.False : BooleanExpression.True)
            : patterns.Select(p => Literals(p, zeros)).Aggregate((a, b) => zeros ? a & b : a | b);

    private (IReadOnlyList<KarnaughGroup>, BooleanExpression) Solve(bool zeros)
    {
        var required = (zeros ? Maxterms : Minterms).ToList();
        // for the zeros the "free" cells are the don't cares as well, the ones are forbidden
        var free = DontCares;
        using var section = Steps.Section(zeros ? "Groups of zeros (product of sums)" : "Groups of ones (sum of products)");
        if (required.Count == 0)
        {
            return ([], zeros ? BooleanExpression.True : BooleanExpression.False);
        }

        var result = QuineMcCluskey.Minimize(Variables, required, free);
        var essential = result.Essential.Select(e => e.Value | (e.Mask << 20)).ToHashSet();
        int n = VariableCount;
        var groups = new List<KarnaughGroup>();
        foreach (var imp in result.Cover.OrderBy(i => i.Minterms.Min()))
        {
            var cells = Enumerable.Range(0, 1 << n).Where(m => (m & ~imp.Mask) == imp.Value).ToList();
            var pattern = imp.ToPattern(n);
            var term = Literals(pattern, zeros);
            groups.Add(new KarnaughGroup(pattern, term, cells, essential.Contains(imp.Value | (imp.Mask << 20)), Wraps(cells)));
            Steps.AddFormula($"Group {groups.Count}: {cells.Count} cells {{{string.Join(", ", cells)}}}",
                BooleanNormalForms.ToLatex(term),
                $"{n - BitOperations.Log2((uint)cells.Count)} variable(s) remain" + (groups[^1].WrapsAround ? ", wraps around the edge" : ""));
        }
        var expr = Combine([.. groups.Select(g => g.Pattern)], zeros);
        Steps.AddFormula(zeros ? "Product of the sums" : "Sum of the products", BooleanNormalForms.ToLatex(expr),
            zeros ? "minimal CNF" : "minimal DNF");
        return (groups, expr);
    }

    private BooleanExpression Literals(string pattern, bool sum)
    {
        var lits = new List<BooleanExpression>();
        for (int i = 0; i < pattern.Length; i++)
        {
            if (pattern[i] == '-')
            {
                continue;
            }

            var v = BooleanExpression.Variable(Variables[i]);
            // a product term uses the variable where the bit is 1; a sum term (zeros) the negation
            lits.Add((pattern[i] == '1') ^ sum ? v : !v);
        }
        if (lits.Count == 0)
        {
            return sum ? BooleanExpression.False : BooleanExpression.True;
        }

        return lits.Aggregate((a, b) => sum ? a | b : a & b);
    }

    private bool Wraps(IReadOnlyList<int> cells)
    {
        var positions = cells.Select(Position).ToList();
        foreach (var (select, length) in new (Func<(int Layer, int Row, int Column), int>, int)[]
                 { (p => p.Row, Rows), (p => p.Column, Columns) })
        {
            var set = positions.Select(select).Distinct().Order().ToList();
            if (set.Count < length && set[^1] - set[0] != set.Count - 1)
            {
                return true;
            }
        }
        return false;
    }

    // ---------- output ----------

    private static string Bits(int value, int count) => count == 0 ? "" : Convert.ToString(value, 2).PadLeft(count, '0');

    private static string CellText(KarnaughCell c) => c switch { KarnaughCell.One => "1", KarnaughCell.DontCare => "-", _ => "0" };

    /// <summary>Text grid (0, 1, - for don't care) per layer, followed by the minimal sum of products.</summary>
    public override string ToString()
    {
        var sb = new StringBuilder();
        string corner = string.Concat(RowVariables) + "\\" + string.Concat(ColumnVariables);
        int w = Math.Max(corner.Length, RowBits) + 1;
        for (int layer = 0; layer < Layers; layer++)
        {
            if (Layers > 1)
            {
                sb.AppendLine(string.Join(" ", LayerVariables.Select((v, i) => $"{v}={(Gray(layer) >> (LayerBits - 1 - i)) & 1}")));
            }

            sb.Append(corner.PadRight(w));
            for (int c = 0; c < Columns; c++)
            {
                sb.Append(' ').Append(Bits(Gray(c), ColumnBits).PadLeft(Math.Max(2, ColumnBits)));
            }

            sb.AppendLine();
            for (int r = 0; r < Rows; r++)
            {
                sb.Append(Bits(Gray(r), RowBits).PadRight(w));
                for (int c = 0; c < Columns; c++)
                {
                    sb.Append(' ').Append(CellText(this[layer, r, c]).PadLeft(Math.Max(2, ColumnBits)));
                }

                sb.AppendLine();
            }
            if (layer < Layers - 1)
            {
                sb.AppendLine();
            }
        }
        sb.Append("f = ").Append(MinimalDnf);
        return sb.ToString();
    }

    // A, ..., Z, AA, AB, ... (8 variables allow up to 128 groups)
    private static string GroupName(int i) => i < 26 ? ((char)('A' + i)).ToString() : GroupName(i / 26 - 1) + GroupName(i % 26);

    // the names of the groups of ones that contain the cell; beyond 26 groups they have two letters and need a separator
    private string GroupLetters(int cell) => _cells[cell] == KarnaughCell.Zero
        ? ""
        : string.Join(Groups.Count > 26 ? "," : "",
            Enumerable.Range(0, Groups.Count).Where(i => Groups[i].Cells.Contains(cell)).Select(GroupName));

    /// <summary>
    /// LaTeX <c>array</c> per layer with Gray-code labels. A cell that belongs to groups of the minimal cover of the ones
    /// carries the group letters as an index (A, B, …, Z, AA, …, in the order of <see cref="Groups"/>); the legend below lists
    /// every group with its term. MathJax and KaTeX cannot draw outlines over an array; <see cref="ToTikz"/> draws them for LaTeX documents.
    /// </summary>
    public string ToLatex()
    {
        var sb = new StringBuilder();
        for (int layer = 0; layer < Layers; layer++)
        {
            if (Layers > 1)
            {
                sb.Append(@"\text{").Append(string.Join(", ", LayerVariables.Select((v, i) => $"{v}={(Gray(layer) >> (LayerBits - 1 - i)) & 1}"))).AppendLine("}");
            }
            sb.Append(@"\begin{array}{c|").Append(new string('c', Columns)).AppendLine("}");
            sb.Append(@"\scriptstyle ").Append(string.Concat(RowVariables)).Append(@"\backslash ").Append(string.Concat(ColumnVariables));
            for (int c = 0; c < Columns; c++)
            {
                sb.Append(" & ").Append(Bits(Gray(c), ColumnBits));
            }

            sb.AppendLine(@" \\ \hline");
            for (int r = 0; r < Rows; r++)
            {
                sb.Append(Bits(Gray(r), RowBits));
                for (int c = 0; c < Columns; c++)
                {
                    int cell = CellNumber(layer, r, c);
                    string letters = GroupLetters(cell);
                    string text = _cells[cell] == KarnaughCell.DontCare ? "\\times" : CellText(_cells[cell]);
                    sb.Append(" & ").Append(letters.Length > 0 ? $"{text}_{{\\mathrm{{{letters}}}}}" : text);
                }
                sb.AppendLine(@" \\");
            }
            sb.AppendLine(@"\end{array}");
            if (layer < Layers - 1)
            {
                sb.AppendLine(@"\qquad");
            }
        }
        for (int i = 0; i < Groups.Count; i++)
        {
            sb.Append(@"\\ \mathrm{").Append(GroupName(i)).Append(@"}: ").AppendLine(BooleanNormalForms.ToLatex(Groups[i].Term));
        }

        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// Typst markup (paste into a <c>.typ</c> document) with the content of <see cref="ToLatex"/>: a <c>#table</c> per layer
    /// with Gray-code labels, the group letters as an index of every grouped cell, the groups of <see cref="Groups"/> as
    /// coloured outlines drawn over the table (as in <see cref="ToSvg"/>) and a legend of the terms. Unlike
    /// <c>ToTypst()</c> of a formula the result is not placed between <c>$ … $</c>. No packages are needed.
    /// </summary>
    public string ToTypst()
    {
        static string Math(BooleanExpression e) => LatexReader.Parse(BooleanNormalForms.ToLatex(e)).ToTypst();
        static string Names(IEnumerable<string> names) => string.Join(" ", names.Select(v => Math(BooleanExpression.Variable(v))));
        const double size = 36, label = 64; // fixed column widths and row heights, so that the outlines meet the cells
        var sb = new StringBuilder();
        for (int layer = 0; layer < Layers; layer++)
        {
            if (Layers > 1)
            {
                sb.Append('$').Append(string.Join(", ", LayerVariables.Select((v, i) => $"{Names([v])} = {(Gray(layer) >> (LayerBits - 1 - i)) & 1}"))).AppendLine("$");
            }

            sb.Append("#block(width: ").Append(F(label + Columns * size)).AppendLine("pt)[");
            sb.AppendLine("#table(");
            sb.Append("  columns: (").Append(F(label)).Append("pt").Append(string.Concat(Enumerable.Repeat($", {F(size)}pt", Columns))).AppendLine("),");
            sb.Append("  rows: ").Append(F(size)).AppendLine("pt,");
            sb.AppendLine("  align: center + horizon,");
            string corner = $"{Names(RowVariables)} backslash {Names(ColumnVariables)}".TrimStart();
            sb.Append("  table.header([$").Append(corner).Append("$]");
            for (int c = 0; c < Columns; c++)
            {
                sb.Append(", [").Append(Bits(Gray(c), ColumnBits)).Append(']');
            }

            sb.AppendLine("),");
            for (int r = 0; r < Rows; r++)
            {
                sb.Append("  [").Append(Bits(Gray(r), RowBits)).Append(']');
                for (int c = 0; c < Columns; c++)
                {
                    int cell = CellNumber(layer, r, c);
                    string letters = GroupLetters(cell);
                    string text = _cells[cell] == KarnaughCell.DontCare ? "times" : CellText(_cells[cell]);
                    sb.Append(", [$").Append(text).Append(letters.Length > 0 ? $"_\"{letters}\"" : "").Append("$]");
                }

                sb.AppendLine(",");
            }

            sb.AppendLine(")");
            for (int g = 0; g < Groups.Count; g++)
            {
                string stroke = $"(paint: rgb(\"{Color(g)}\"), thickness: 1.5pt, cap: \"round\")";
                foreach (var (x1, y1, x2, y2) in Outline(Groups[g], layer, label, size, size, 2 + 2 * (g % 5)))
                {
                    var line = y1 == y2 ? $"length: {F(x2 - x1)}pt" : $"angle: 90deg, length: {F(y2 - y1)}pt";
                    sb.AppendLine($"#place(top + left, dx: {F(x1)}pt, dy: {F(y1)}pt, line({line}, stroke: {stroke}))");
                }
            }

            sb.AppendLine("]");
        }

        for (int i = 0; i < Groups.Count; i++)
        {
            sb.Append("- #text(fill: rgb(\"").Append(Color(i)).Append("\"))[").Append(GroupName(i)).Append("]: $").Append(Math(Groups[i].Term)).AppendLine("$");
        }

        return sb.ToString().TrimEnd();
    }

    /// <summary>
    /// The picture of <see cref="ToSvg"/> as a TikZ <c>tikzpicture</c> for LaTeX documents (<c>\usepackage{tikz}</c>; no
    /// Karnaugh package): one grid per layer, the groups of <see cref="Groups"/> as coloured outlines and a legend. MathJax and
    /// KaTeX do not draw TikZ, use <see cref="ToLatex"/> there.
    /// </summary>
    public string ToTikz()
    {
        static string Math(BooleanExpression e) => BooleanNormalForms.ToLatex(e);
        static string Names(IEnumerable<string> names) => string.Join(" ", names.Select(v => Math(BooleanExpression.Variable(v))));
        const double size = 28, left = 52, top = 48, gap = 24;
        double gridWidth = left + Columns * size + gap, legendTop = top + Rows * size + 20;
        var sb = new StringBuilder();
        sb.AppendLine(@"\begin{tikzpicture}[x=1pt, y=-1pt]");
        for (int g = 0; g < System.Math.Min(Groups.Count, GroupColors.Length); g++)
        {
            sb.AppendLine($@"\definecolor{{karnaugh{g}}}{{HTML}}{{{GroupColors[g][1..]}}}");
        }

        void Node(double x, double y, string text, string anchor = "center")
            => sb.AppendLine($@"\node[anchor={anchor}, inner sep=2pt] at ({F(x)}, {F(y)}) {{${text}$}};");

        for (int layer = 0; layer < Layers; layer++)
        {
            double x0 = layer * gridWidth + left;
            if (Layers > 1)
            {
                Node(x0 + Columns * size / 2, 8, string.Join(", ", LayerVariables.Select((v, i) => $"{Names([v])} = {(Gray(layer) >> (LayerBits - 1 - i)) & 1}")));
            }

            Node(x0 + Columns * size / 2, 24, Names(ColumnVariables));
            Node(x0 - 4, top - 10, Names(RowVariables), "east");
            for (int c = 0; c < Columns; c++)
            {
                Node(x0 + (c + 0.5) * size, top - 10, Bits(Gray(c), ColumnBits));
            }

            for (int r = 0; r < Rows; r++)
            {
                Node(x0 - 4, top + (r + 0.5) * size, Bits(Gray(r), RowBits), "east");
                for (int c = 0; c < Columns; c++)
                {
                    int cell = CellNumber(layer, r, c);
                    sb.AppendLine($@"\draw[gray] ({F(x0 + c * size)}, {F(top + r * size)}) rectangle +({F(size)}, {F(size)});");
                    Node(x0 + (c + 0.5) * size, top + (r + 0.5) * size, _cells[cell] == KarnaughCell.DontCare ? @"\times" : CellText(_cells[cell]));
                }
            }

            for (int g = 0; g < Groups.Count; g++)
            {
                var segments = Outline(Groups[g], layer, x0, top, size, 2 + 2 * (g % 5))
                    .Select(l => $"({F(l.X1)}, {F(l.Y1)}) -- ({F(l.X2)}, {F(l.Y2)})").ToList();
                if (segments.Count > 0)
                {
                    sb.AppendLine($@"\draw[karnaugh{g % GroupColors.Length}, thick, line cap=round] {string.Join(" ", segments)};");
                }
            }
        }

        for (int g = 0; g < Groups.Count; g++)
        {
            double y = legendTop + g * 16;
            sb.AppendLine($@"\draw[karnaugh{g % GroupColors.Length}, thick] (0, {F(y - 4)}) rectangle +(8, 8);");
            Node(12, y, $@"\mathrm{{{GroupName(g)}}}: {Math(Groups[g].Term)}", "west");
        }

        return sb.Append(@"\end{tikzpicture}").ToString();
    }

    private static readonly string[] GroupColors =
        ["#0072B2", "#D55E00", "#009E73", "#CC79A7", "#E69F00", "#56B4E9", "#8C564B", "#7F3FBF"];

    /// <summary>
    /// The map as a standalone SVG picture: one grid per layer with Gray-code labels, the groups of <see cref="Groups"/> as coloured
    /// outlines and a legend with their terms. An outline that wraps around is open at the edge of the map and continues on the
    /// opposite side.
    /// </summary>
    public string ToSvg()
    {
        const double size = 44, left = 64, top = 64, gap = 24;
        double gridWidth = left + Columns * size + gap;
        double width = Math.Max(Layers * gridWidth, 320), legendTop = top + Rows * size + 28, height = legendTop + Groups.Count * 20 + 4;
        static string Esc(string t) => System.Security.SecurityElement.Escape(t);
        var sb = new StringBuilder();
        sb.AppendLine($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {F(width)} {F(height)}\" width=\"{F(width)}\" height=\"{F(height)}\" "
            + "font-family=\"sans-serif\" font-size=\"14\" fill=\"currentColor\">");
        void Text(double x, double y, string text, string anchor = "middle")
            => sb.AppendLine($"<text x=\"{F(x)}\" y=\"{F(y)}\" text-anchor=\"{anchor}\">{Esc(text)}</text>");

        for (int layer = 0; layer < Layers; layer++)
        {
            double x0 = layer * gridWidth + left;
            if (Layers > 1)
            {
                Text(x0 + Columns * size / 2, 16, string.Join(", ", LayerVariables.Select((v, i) => $"{v}={(Gray(layer) >> (LayerBits - 1 - i)) & 1}")));
            }

            Text(x0 + Columns * size / 2, 36, string.Join(" ", ColumnVariables));
            Text(x0 - 8, top - 8, string.Join(" ", RowVariables), "end");
            for (int c = 0; c < Columns; c++)
            {
                Text(x0 + (c + 0.5) * size, top - 8, Bits(Gray(c), ColumnBits));
            }

            for (int r = 0; r < Rows; r++)
            {
                Text(x0 - 8, top + (r + 0.5) * size + 5, Bits(Gray(r), RowBits), "end");
                for (int c = 0; c < Columns; c++)
                {
                    sb.AppendLine($"<rect x=\"{F(x0 + c * size)}\" y=\"{F(top + r * size)}\" width=\"{F(size)}\" height=\"{F(size)}\" fill=\"none\" stroke=\"#999\"/>");
                    Text(x0 + (c + 0.5) * size, top + (r + 0.5) * size + 5, CellText(this[layer, r, c]));
                }
            }
            for (int g = 0; g < Groups.Count; g++)
            {
                string path = string.Concat(Outline(Groups[g], layer, x0, top, size, 4 + 3 * (g % 5))
                    .Select(l => $"M{F(l.X1)} {F(l.Y1)}" + (l.Y1 == l.Y2 ? $"H{F(l.X2)}" : $"V{F(l.Y2)}")));
                if (path.Length > 0)
                {
                    sb.AppendLine($"<path class=\"group\" d=\"{path}\" fill=\"none\" stroke=\"{Color(g)}\" stroke-width=\"2\" stroke-linecap=\"round\"/>");
                }
            }
        }
        for (int g = 0; g < Groups.Count; g++)
        {
            double y = legendTop + g * 20;
            sb.AppendLine($"<rect x=\"12\" y=\"{F(y - 11)}\" width=\"12\" height=\"12\" fill=\"none\" stroke=\"{Color(g)}\" stroke-width=\"2\"/>");
            Text(32, y, Groups[g].Term.ToString() ?? "", "start");
        }
        return sb.Append("</svg>").ToString();
    }

    private static string F(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    private static string Color(int group) => GroupColors[group % GroupColors.Length];

    // The outline as horizontal and vertical segments (left to right, top to bottom): every cell contributes the sides where
    // the group ends; towards a neighbour in the group the lines run to the cell border.
    private IEnumerable<(double X1, double Y1, double X2, double Y2)> Outline(
        KarnaughGroup group, int layer, double x0, double y0, double size, double inset)
    {
        var cells = group.Cells.Select(Position).Where(p => p.Layer == layer).Select(p => (p.Row, p.Column)).ToHashSet();
        bool wrapRows = cells.Select(p => p.Row).Distinct().Count() < Rows, wrapColumns = cells.Select(p => p.Column).Distinct().Count() < Columns;
        bool Has(int r, int c)
            => (wrapRows || (r >= 0 && r < Rows)) && (wrapColumns || (c >= 0 && c < Columns)) && cells.Contains(((r + Rows) % Rows, (c + Columns) % Columns));
        foreach (var (r, c) in cells.Order())
        {
            bool up = Has(r - 1, c), down = Has(r + 1, c), west = Has(r, c - 1), east = Has(r, c + 1);
            double x = x0 + c * size, y = y0 + r * size;
            double xl = x + (west ? 0 : inset), xr = x + size - (east ? 0 : inset), yt = y + (up ? 0 : inset), yb = y + size - (down ? 0 : inset);
            if (!up)
            {
                yield return (xl, yt, xr, yt);
            }

            if (!down)
            {
                yield return (xl, yb, xr, yb);
            }

            if (!west)
            {
                yield return (xl, yt, xl, yb);
            }

            if (!east)
            {
                yield return (xr, yt, xr, yb);
            }
        }
    }
}
