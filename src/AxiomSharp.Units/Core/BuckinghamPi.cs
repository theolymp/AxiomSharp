using System.Numerics;
using System.Text;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.Units.Core;

/// <summary>A variable of a dimensional analysis: its name and dimension.</summary>
/// <param name="Name">Name used in the π groups (<c>"v"</c>, <c>"rho"</c>).</param>
/// <param name="Dimensions">Dimension of the variable.</param>
public readonly record struct DimensionalVariable(string Name, Dimensions Dimensions)
{
    /// <summary>Converts a <c>(name, dimension)</c> tuple.</summary>
    public static implicit operator DimensionalVariable((string Name, Dimensions Dimensions) t) => new(t.Name, t.Dimensions);

    /// <summary>A variable and its dimensions: <c>(v, Dimensions.SpeedDimension)</c>.</summary>
    public static implicit operator DimensionalVariable((VariableExpression Variable, Dimensions Dimensions) t) =>
        new(t.Variable.Name, t.Dimensions);
}

/// <summary>
/// A dimensionless product $\pi = \prod_j q_j^{a_j}$ of the variables of a dimensional analysis, with integer exponents.
/// </summary>
/// <param name="Exponents">Exponent of every variable, in the order the variables were given (zero for absent ones).</param>
/// <param name="Names">Names of the variables in the same order.</param>
public sealed record PiGroup(IReadOnlyList<int> Exponents, IReadOnlyList<string> Names) : IMathFormattable
{
    /// <summary>The exponent of the variable <paramref name="name"/>.</summary>
    public int ExponentOf(string name)
    {
        for (int i = 0; i < Names.Count; i++)
        {
            if (Names[i] == name)
            {
                return Exponents[i];
            }
        }

        throw new ArgumentException($"No variable '{name}'.", nameof(name));
    }

    /// <summary>The exponent of a variable in the group.</summary>
    /// <exception cref="ArgumentException">The group has no variable of that name.</exception>
    public int ExponentOf(VariableExpression variable)
    {
        ArgumentNullException.ThrowIfNull(variable);
        return ExponentOf(variable.Name);
    }

    /// <summary>The exponent of a described variable, such as a <c>PhysicalVariable</c>.</summary>
    /// <exception cref="ArgumentException">The group has no variable of that name.</exception>
    public int ExponentOf(DimensionalVariable variable) => ExponentOf(variable.Name);

    /// <summary>The group as LaTeX: positive exponents in the numerator, negative ones in the denominator.</summary>
    public string ToLatex()
    {
        string Part(bool positive)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < Names.Count; i++)
            {
                int e = Exponents[i];
                if (e == 0 || (e > 0) != positive)
                {
                    continue;
                }

                if (sb.Length > 0)
                {
                    sb.Append(@"\,");
                }

                sb.Append(Names[i]);
                if (Math.Abs(e) != 1)
                {
                    sb.Append($"^{{{Math.Abs(e)}}}");
                }
            }
            return sb.Length == 0 ? "1" : sb.ToString();
        }
        var num = Part(true); var den = Part(false);
        return den == "1" ? num : $@"\frac{{{num}}}{{{den}}}";
    }

    /// <summary>The group as text, for example <c>rho^1 v^1 L^1 mu^-1</c>.</summary>
    public override string ToString()
        => string.Join(" ", Names.Select((n, i) => (n, e: Exponents[i])).Where(t => t.e != 0).Select(t => $"{t.n}^{t.e}"));
}

/// <summary>Result of <see cref="DimensionalAnalysis.BuckinghamPi(IReadOnlyList{DimensionalVariable})"/>.</summary>
/// <param name="Rank">Rank $r$ of the dimension matrix.</param>
/// <param name="RepeatingVariables">The variables that carry the pivots (the first $r$ linearly independent columns).</param>
/// <param name="Groups">The $n - r$ independent dimensionless groups.</param>
public sealed partial record BuckinghamPiResult(int Rank, IReadOnlyList<string> RepeatingVariables, IReadOnlyList<PiGroup> Groups);

public static partial class DimensionalAnalysis
{
    /// <summary>
    /// The dimension matrix $D \in \mathbb{Z}^{7\times n}$: column $j$ holds the exponents (L, M, T, I, Θ, N, J) of variable $j$.
    /// </summary>
    public static Rational[,] DimensionMatrix(IReadOnlyList<DimensionalVariable> variables)
    {
        var d = new Rational[7, variables.Count];
        for (int j = 0; j < variables.Count; j++)
        {
            var e = variables[j].Dimensions.ToArray();
            for (int i = 0; i < 7; i++)
            {
                d[i, j] = e[i];
            }
        }
        return d;
    }

    /// <summary>Buckingham π analysis of the given variables (see <see cref="BuckinghamPi(IReadOnlyList{DimensionalVariable})"/>).</summary>
    public static BuckinghamPiResult BuckinghamPi(params DimensionalVariable[] variables) => BuckinghamPi((IReadOnlyList<DimensionalVariable>)variables);

    /// <summary>
    /// Buckingham π theorem: a physically meaningful relation $f(q_1, \dots, q_n) = 0$ between $n$ quantities whose
    /// dimension matrix $D$ has rank $r$ is equivalent to a relation $F(\pi_1, \dots, \pi_{n-r}) = 0$ between $n - r$
    /// independent dimensionless products $\pi_k = \prod_j q_j^{a_{kj}}$. The exponent vectors $a_k$ form a basis of the
    /// null space $D a = 0$.
    /// </summary>
    /// <remarks>
    /// The null space is computed exactly by Gauss-Jordan elimination over $\mathbb{Q}$. The pivot columns are the first
    /// linearly independent variables in the given order (the <em>repeating variables</em>); every other variable appears in
    /// exactly one group with exponent $+1$ before scaling. Each basis vector is scaled to coprime integers with a positive
    /// exponent of its non-repeating variable. List the repeating variables first to obtain the customary groups.
    /// Records the dimension matrix, the rank and every group through <see cref="Steps"/>.
    /// </remarks>
    public static BuckinghamPiResult BuckinghamPi(IReadOnlyList<DimensionalVariable> variables)
    {
        ArgumentNullException.ThrowIfNull(variables);
        int n = variables.Count;
        if (n == 0)
        {
            throw new ArgumentException("At least one variable is required.", nameof(variables));
        }

        var names = variables.Select(v => v.Name).ToArray();
        var a = DimensionMatrix(variables);

        if (Steps.IsRecording)
        {
            var rows = Enumerable.Range(0, 7).Where(i => Enumerable.Range(0, n).Any(j => !a[i, j].IsZero)).ToList();
            var body = string.Join(@" \\ ", rows.Select(i => Dimensions.BaseSymbols[i] + " & " +
                string.Join(" & ", Enumerable.Range(0, n).Select(j => a[i, j].ToString()))));
            Steps.AddFormula("Dimension matrix (rows: base dimensions, columns: " + string.Join(", ", names) + ")",
                $@"\begin{{array}}{{c|{new string('r', n)}}} & {string.Join(" & ", names.Select(Escape))} \\ \hline {body} \end{{array}}",
                rule: "dimension matrix");
        }

        // Gauss-Jordan elimination to reduced row echelon form
        var pivots = new List<int>();
        int row = 0;
        for (int col = 0; col < n && row < 7; col++)
        {
            int p = -1;
            for (int i = row; i < 7; i++)
            {
                if (!a[i, col].IsZero) { p = i; break; }
            }

            if (p < 0)
            {
                continue;
            }

            if (p != row)
            {
                for (int j = 0; j < n; j++)
                {
                    (a[row, j], a[p, j]) = (a[p, j], a[row, j]);
                }
            }

            var inv = Rational.One / a[row, col];
            for (int j = 0; j < n; j++)
            {
                a[row, j] *= inv;
            }

            for (int i = 0; i < 7; i++)
            {
                if (i == row || a[i, col].IsZero)
                {
                    continue;
                }

                var f = a[i, col];
                for (int j = 0; j < n; j++)
                {
                    a[i, j] -= f * a[row, j];
                }
            }
            pivots.Add(col);
            row++;
        }
        int rank = pivots.Count;
        Steps.Add($"Rank of the dimension matrix r = {rank}; number of dimensionless groups n - r = {n} - {rank} = {n - rank}",
            rule: "Buckingham π theorem");

        var groups = new List<PiGroup>();
        for (int free = 0; free < n; free++)
        {
            if (pivots.Contains(free))
            {
                continue;
            }

            var x = new Rational[n];
            Array.Fill(x, Rational.Zero);
            x[free] = Rational.One;
            for (int k = 0; k < rank; k++)
            {
                x[pivots[k]] = -a[k, free];
            }
            // scale to coprime integers
            BigInteger lcm = BigInteger.One;
            foreach (var v in x)
            {
                lcm = lcm / BigInteger.GreatestCommonDivisor(lcm, v.Denominator) * v.Denominator;
            }

            var ints = x.Select(v => (v * new Rational(lcm, BigInteger.One)).Numerator).ToArray();
            BigInteger g = BigInteger.Zero;
            foreach (var v in ints)
            {
                g = BigInteger.GreatestCommonDivisor(g, v);
            }

            var exps = ints.Select(v => (int)(v / g)).ToArray();
            var group = new PiGroup(exps, names);
            groups.Add(group);
            Steps.AddFormula($"Dimensionless group {groups.Count} (null space vector for {names[free]})",
                $@"\pi_{{{groups.Count}}} = {group.ToLatex()}", rule: "null space of the dimension matrix");
        }

        return new BuckinghamPiResult(rank, pivots.Select(p => names[p]).ToList(), groups);
    }

    /// <summary>Dimension of the product $\prod_j q_j^{a_j}$ (dimensionless for a correct π group).</summary>
    public static Dimensions DimensionOf(PiGroup group, IReadOnlyList<DimensionalVariable> variables)
    {
        var d = Dimensions.Dimensionless;
        for (int j = 0; j < variables.Count; j++)
        {
            d *= variables[j].Dimensions.Power(group.Exponents[j]);
        }

        return d;
    }

    private static string Escape(string s) => s.Replace("_", @"\_");
}
