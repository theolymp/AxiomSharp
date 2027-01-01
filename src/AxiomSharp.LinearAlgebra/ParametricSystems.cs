using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.LinearAlgebra;

/// <summary>
/// The rank of a matrix with one parameter $t$ for the parameter values with $f(t) = 0$ (<see cref="Condition"/> set) or for all
/// remaining values (<see cref="Condition"/> <c>null</c>, the generic case).
/// </summary>
/// <param name="Condition">An irreducible polynomial $f \in \mathbb{Q}[t]$ (all its roots behave alike), or <c>null</c> for "otherwise".</param>
/// <param name="Rank">The rank for these parameter values.</param>
public sealed record RankCase(FactorPower<Polynomial<Rational>>? Condition, int Rank)
{
    /// <summary>The condition as an expression in the parameter (<c>null</c> for the generic case).</summary>
    public Expression? ConditionExpression(Expression parameter) => Condition?.Factor.ToExpression(parameter);
}

/// <summary>Solvability of $Ax = b$ for the parameter values with $f(t) = 0$, or generically (<see cref="Condition"/> <c>null</c>).</summary>
/// <param name="Condition">Irreducible $f \in \mathbb{Q}[t]$, or <c>null</c> for all other values.</param>
/// <param name="RankA">$\operatorname{rank} A$.</param>
/// <param name="RankAugmented">$\operatorname{rank}(A \mid b)$.</param>
/// <param name="Kind">Unique, infinitely many or no solutions (Kronecker–Capelli).</param>
public sealed record SolveCase(FactorPower<Polynomial<Rational>>? Condition, int RankA, int RankAugmented, LinearSystemKind Kind);

/// <summary>
/// Exact case analysis of linear algebra with one parameter $t$ (entries polynomial in $t$ with rational coefficients).
/// </summary>
/// <remarks>
/// <para>Fraction-free elimination over $\mathbb{Q}[t]$ (row $r \leftarrow p\cdot r - m\cdot\text{pivot row}$, rows divided by the gcd of their
/// entries) yields pivots $p_1(t), \ldots, p_r(t) \ne 0$; $r$ is the generic rank (the rank over the field $\mathbb{Q}(t)$). For every value
/// $t_0$ at which no pivot and no removed row gcd vanishes, the same elimination is valid, so the rank is $r$. The rank can only
/// drop at the roots of these polynomials. They are factored over $\mathbb{Q}$, and for each irreducible factor $f$ the rank is
/// computed exactly over the number field $K = \mathbb{Q}[t]/(f)$ with $t \mapsto \theta$ (all roots of $f$ are conjugate and give the
/// same rank).</para>
/// </remarks>
public static class ParametricLinearSystems
{
    /// <summary>The rank of $A(t)$ for all values of the parameter: the generic case and every exceptional factor.</summary>
    /// <exception cref="ArgumentException">An entry is not a polynomial in the parameter with rational coefficients.</exception>
    public static ImmutableArray<RankCase> RankCases(Matrix a, Expression parameter)
    {
        var t = Name(parameter);
        SymbolIsolation.RequireDistinctNames(Entries(a).Prepend(parameter));
        var m = ToPolynomials(a, t);
        var (generic, candidates) = Analyse(m);
        Steps.Add($"Generic rank over Q({t}): {generic}; exceptional values are roots of {candidates.Count} irreducible factor(s)", rule: "fraction-free elimination");
        var cases = new List<RankCase>();
        foreach (var f in candidates)
        {
            var rank = RankAt(m, f);
            if (rank != generic)
            {
                cases.Add(new RankCase(f, rank));
                Steps.Add($"For {f.Factor.ToExpression(parameter)} = 0 the rank is {rank}", rule: "rank over Q(theta)");
            }
        }
        cases.Add(new RankCase(null, generic));
        return [.. cases];
    }

    /// <summary>
    /// Classifies $A(t)x = b(t)$ for all values of the parameter by the Kronecker–Capelli theorem: unique solution if
    /// $\operatorname{rank}A = \operatorname{rank}(A\mid b) = n$, infinitely many if both ranks agree and are $&lt; n$, none otherwise.
    /// </summary>
    public static ImmutableArray<SolveCase> SolveCases(Matrix a, Vector b, Expression parameter)
    {
        if (b.Dimension != a.Rows)
        {
            throw new ArgumentException("The right-hand side must have one entry per row.");
        }

        var t = Name(parameter);
        SymbolIsolation.RequireDistinctNames(Entries(a).Concat(Enumerable.Range(0, b.Dimension).Select(i => b[i])).Prepend(parameter));
        var ma = ToPolynomials(a, t);
        var aug = new Polynomial<Rational>[a.Rows, a.Columns + 1];
        for (int i = 0; i < a.Rows; i++)
        {
            for (int j = 0; j < a.Columns; j++)
            {
                aug[i, j] = ma[i, j];
            }

            aug[i, a.Columns] = ToPolynomial(b[i], t);
        }
        var (genericA, candA) = Analyse(ma);
        var (genericAug, candAug) = Analyse(aug);
        int n = a.Columns;
        SolveCase Case(FactorPower<Polynomial<Rational>>? f, int ra, int raug) =>
            new(f, ra, raug, ra != raug ? LinearSystemKind.Inconsistent : ra == n ? LinearSystemKind.Unique : LinearSystemKind.Infinite);
        var generic = Case(null, genericA, genericAug);
        var cases = new List<SolveCase>();
        foreach (var f in candA.Concat(candAug).DistinctBy(f => string.Join(",", f.Factor.Coefficients)))
        {
            var c = Case(f, RankAt(ma, f), RankAt(aug, f));
            if (c.RankA != generic.RankA || c.RankAugmented != generic.RankAugmented)
            {
                cases.Add(c);
                Steps.Add($"For {f.Factor.ToExpression(parameter)} = 0: rank A = {c.RankA}, rank (A|b) = {c.RankAugmented}: {c.Kind}", rule: "Kronecker-Capelli");
            }
        }
        cases.Add(generic);
        Steps.Add($"Otherwise: rank A = {generic.RankA}, rank (A|b) = {generic.RankAugmented}: {generic.Kind}", rule: "Kronecker-Capelli");
        return [.. cases];
    }

    private static IEnumerable<Expression> Entries(Matrix a) =>
        Enumerable.Range(0, a.Rows).SelectMany(i => Enumerable.Range(0, a.Columns).Select(j => a[i, j]));

    private static string Name(Expression parameter) =>
        parameter is VariableExpression v ? v.Name : throw new ArgumentException("The parameter must be a variable.", nameof(parameter));

    private static Polynomial<Rational> ToPolynomial(Expression e, string t)
    {
        try { return Polynomial.Of(PolynomialRoots.CoefficientsOf(e, t)); }
        catch (ArgumentException)
        {
            throw new ArgumentException($"The entry {e} is not a polynomial in {t} with rational coefficients.");
        }
    }

    private static Polynomial<Rational>[,] ToPolynomials(Matrix a, string t)
    {
        var m = new Polynomial<Rational>[a.Rows, a.Columns];
        for (int i = 0; i < a.Rows; i++)
        {
            for (int j = 0; j < a.Columns; j++)
            {
                m[i, j] = ToPolynomial(a[i, j], t);
            }
        }

        return m;
    }

    /// <summary>Generic rank and the irreducible factors of all pivots and removed row contents.</summary>
    private static (int Rank, List<FactorPower<Polynomial<Rational>>> Candidates) Analyse(Polynomial<Rational>[,] input)
    {
        var m = (Polynomial<Rational>[,])input.Clone();
        int rows = m.GetLength(0), cols = m.GetLength(1);
        var critical = new List<Polynomial<Rational>>();
        int row = 0;
        for (int col = 0; col < cols && row < rows; col++)
        {
            int p = -1;
            for (int r = row; r < rows; r++)
            {
                if (!m[r, col].IsZero) { p = r; break; }
            }

            if (p < 0)
            {
                continue;
            }

            for (int j = 0; j < cols; j++)
            {
                (m[row, j], m[p, j]) = (m[p, j], m[row, j]);
            }

            var pivot = m[row, col];
            critical.Add(pivot);
            for (int r = row + 1; r < rows; r++)
            {
                var factor = m[r, col];
                if (factor.IsZero)
                {
                    continue;
                }

                for (int j = col; j < cols; j++)
                {
                    m[r, j] = pivot * m[r, j] - factor * m[row, j];
                }
                // divide the row by the gcd of its entries (its roots become candidates as well)
                var g = Polynomial.Of();
                for (int j = col; j < cols; j++)
                {
                    if (!m[r, j].IsZero)
                    {
                        g = g.IsZero ? m[r, j].MakeMonic() : PolyMath.Gcd(g, m[r, j]);
                    }
                }

                if (!g.IsZero && !g.IsConstant)
                {
                    critical.Add(g);
                    for (int j = col; j < cols; j++)
                    {
                        m[r, j] /= g;
                    }
                }
            }
            row++;
        }
        var factors = new List<FactorPower<Polynomial<Rational>>>();
        foreach (var c in critical.Where(c => !c.IsConstant))
        {
            foreach (var f in PolynomialRoots.Factor(c.Coefficients).Factors)
            {
                if (!factors.Any(g => g.Factor.Coefficients.SequenceEqual(f.Factor.Coefficients)))
                {
                    factors.Add(f with { Multiplicity = 1 });
                }
            }
        }

        return (row, factors);
    }

    /// <summary>Exact rank at $t = \theta$, a root of $f$, over $K = \mathbb{Q}[t]/(f)$.</summary>
    private static int RankAt(Polynomial<Rational>[,] m, FactorPower<Polynomial<Rational>> f)
    {
        var k = new NumberField(f.Factor.Coefficients);
        int rows = m.GetLength(0), cols = m.GetLength(1);
        var e = new NumberFieldElement[rows, cols];
        for (int i = 0; i < rows; i++)
        {
            for (int j = 0; j < cols; j++)
            {
                var acc = k.Zero;
                for (int d = m[i, j].Degree; d >= 0; d--)
                {
                    acc = acc * k.Generator + k.FromRational(m[i, j][d]);
                }

                e[i, j] = acc;
            }
        }

        return LinearSystems.Eliminate(e, cols, Fields.Of(k), false, false, -1, "matrix", quiet: true).Rank;
    }
}
