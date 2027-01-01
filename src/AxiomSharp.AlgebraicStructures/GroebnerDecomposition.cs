using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.AlgebraicStructures;

/// <summary>
/// One piece of a solution set: the points whose <see cref="FreeVariables"/> avoid the zeros of every polynomial in
/// <see cref="NonZero"/> and whose other coordinates solve <see cref="Equations"/>. For each such choice of the free variables
/// there are finitely many (and at least one) complex solutions.
/// </summary>
/// <param name="FreeVariables">The variables that take any value outside the excluded ones, a maximal independent set.</param>
/// <param name="Equations">
/// The equations, in the lexicographic ring with the dependent variables ranked first: a Gröbner basis of the dependent
/// variables for every admissible value of the free ones (triangular form).
/// </param>
/// <param name="NonZero">Irreducible polynomials in the free variables that must not vanish.</param>
/// <param name="Parametrisation">
/// Every variable as a rational function of the free ones, if each dependent variable occurs linearly (with a leading
/// coefficient in the free variables); otherwise null.
/// </param>
public sealed record PolynomialSolutionCell(
    IReadOnlyList<string> FreeVariables,
    IReadOnlyList<MultivariatePolynomial<Rational>> Equations,
    IReadOnlyList<MultivariatePolynomial<Rational>> NonZero,
    IReadOnlyDictionary<string, Expression>? Parametrisation)
{
    /// <summary>The dimension of the cell: the number of free variables.</summary>
    public int Dimension => FreeVariables.Count;

    /// <summary>True if the point (a value for every variable) lies in the cell, decided exactly.</summary>
    public bool Contains(params ReadOnlySpan<Binding> point)
    {
        foreach (var g in NonZero)
        {
            if (g.Evaluate(point).IsZero)
            {
                return false;
            }
        }

        foreach (var f in Equations)
        {
            if (!f.Evaluate(point).IsZero)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>E.g. <c>{x*y - 1 = 0; y != 0; free: y}</c>.</summary>
    public override string ToString() => "{"
        + string.Join("; ", Equations.Select(f => $"{f} = 0").Concat(NonZero.Select(g => $"{g} != 0"))
            .Append(FreeVariables.Count == 0 ? "finite" : "free: " + string.Join(", ", FreeVariables))) + "}";
}

/// <summary>
/// The solution set of a polynomial system as a union of <see cref="PolynomialSolutionCell"/>s (see
/// <see cref="PolynomialIdeal.Decompose"/>). The cells may overlap; none is empty; no cells means no solutions.
/// </summary>
/// <param name="Cells">The pieces, the generic ones first.</param>
public sealed partial record PolynomialSolutionSet(IReadOnlyList<PolynomialSolutionCell> Cells)
{
    /// <summary>The dimension of the solution set (the largest cell dimension); $-1$ if there is no solution.</summary>
    public int Dimension => Cells.Count == 0 ? -1 : Cells.Max(c => c.Dimension);

    /// <summary>True if the point (a value for every variable) solves the system.</summary>
    public bool Contains(params ReadOnlySpan<Binding> point)
    {
        foreach (var cell in Cells)
        {
            if (cell.Contains(point))
            {
                return true;
            }
        }

        return false;
    }
}

/// <content>Solution sets of any dimension.</content>
public sealed partial class PolynomialIdeal
{
    private const int MaxDecompositionVariables = 16;

    /// <summary>
    /// The complex solution set of $f_1 = \dots = f_s = 0$ of any dimension as a union of cells, exactly.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Let $U$ be a largest set of variables that contains no leading monomial of the graded reverse lexicographic Gröbner basis
    /// (so $I \cap \mathbb{Q}[U] = 0$ and $|U|$ is the dimension), $X$ the other variables and $G$ the lexicographic basis with
    /// $X$ ranked above $U$. Take elements $g_i \in G$ whose leading monomials in $X$ generate those of all of $G$, and let $h$ be
    /// the product of their leading coefficients (polynomials in $U$). Every other $g \in G$ reduces to 0 by the $g_i$ over
    /// $\mathbb{Q}(U)$ with denominators that are products of these coefficients, so for every value $u$ with $h(u) \ne 0$ the
    /// $g_i(u, X)$ are a Gröbner basis of the ideal of the specialised system. These solutions form one cell. The remaining
    /// solutions satisfy $h_j = 0$ for an irreducible factor $h_j$ of $h$ and are decomposed in the same way from
    /// $I + \langle h_j \rangle$, which is strictly larger than $I$, so the recursion ends.
    /// </para>
    /// <para>For a zero-dimensional ideal the result is one cell without free variables: the lexicographic basis.</para>
    /// </remarks>
    /// <exception cref="NotSupportedException">The ring has more than 16 variables.</exception>
    public PolynomialSolutionSet Decompose()
    {
        int n = Ring.Variables.Count;
        if (n > MaxDecompositionVariables)
        {
            throw new NotSupportedException($"Decomposition is limited to {MaxDecompositionVariables} variables.");
        }

        var graded = Ring.WithOrder(MonomialOrder.GradedReverseLex);
        var cells = new List<PolynomialSolutionCell>();
        var seen = new HashSet<string>();
        var todo = new Queue<IReadOnlyList<MultivariatePolynomial<Rational>>>();
        todo.Enqueue([.. Generators.Select(graded.Embed)]);
        while (todo.Count > 0)
        {
            var basis = Groebner.Basis(todo.Dequeue());
            if (basis is [{ IsConstant: true, IsZero: false }] || !seen.Add(string.Join(",", basis)))
            {
                continue;
            }

            var free = MaximalIndependentSet(basis, n);
            var dependent = Enumerable.Range(0, n).Where(i => !free.Contains(i)).ToArray();
            string[] names = [.. dependent.Select(i => Ring.Variables[i]), .. free.Select(i => Ring.Variables[i])];
            var lex = new MultivariatePolynomialRing(MonomialOrder.Lex, names);
            var g = Groebner.Basis(basis.Select(lex.Embed));
            var (equations, factors) = GenericFibre(g, dependent.Length);
            var cell = new PolynomialSolutionCell([.. free.Select(i => Ring.Variables[i])], equations, factors,
                Parametrise(equations, names, dependent.Length));
            cells.Add(cell);
            if (Steps.IsRecording)
            {
                Steps.Add($"Cell of dimension {cell.Dimension}: {cell}", rule: "decomposition");
            }

            foreach (var h in factors)
            {
                todo.Enqueue([.. basis, graded.Embed(h)]);
            }
        }

        return new PolynomialSolutionSet(cells);
    }

    // the largest set of variables that contains no leading monomial; among equally large ones the latest variables
    private static int[] MaximalIndependentSet(IReadOnlyList<MultivariatePolynomial<Rational>> basis, int n)
    {
        var supports = basis.Select(g => Enumerable.Range(0, n).Where(i => g.LeadingMonomial[i] > 0).Aggregate(0, (m, i) => m | (1 << i))).ToList();
        int best = 0, size = 0;
        for (int mask = 1; mask < 1 << n; mask++)
        {
            int count = System.Numerics.BitOperations.PopCount((uint)mask);
            // ascending masks: a later one of equal size contains later variables
            if (count >= size && !supports.Any(s => (s & ~mask) == 0))
            {
                (best, size) = (mask, count);
            }
        }

        return [.. Enumerable.Range(0, n).Where(i => (best & (1 << i)) != 0)];
    }

    // the elements with minimal leading monomials in the first k variables, and the irreducible factors of their leading coefficients
    private static (List<MultivariatePolynomial<Rational>> Equations, List<MultivariatePolynomial<Rational>> Factors) GenericFibre(
        IReadOnlyList<MultivariatePolynomial<Rational>> basis, int k)
    {
        var candidates = basis
            .Select(g => (G: g, Head: g.LeadingMonomial.Exponents[..k], Coefficient: LeadingCoefficientInFree(g, k)))
            .OrderBy(c => c.Head.Sum())
            .ThenBy(c => c.Coefficient.IsConstant ? 0 : 1)
            .ThenBy(c => c.Coefficient.TotalDegree)
            .ThenBy(c => c.Coefficient.Terms.Count)
            .ToList();
        var chosen = new List<(MultivariatePolynomial<Rational> G, int[] Head, MultivariatePolynomial<Rational> Coefficient)>();
        foreach (var c in candidates)
        {
            if (!chosen.Any(d => d.Head.Zip(c.Head).All(e => e.First <= e.Second)))
            {
                chosen.Add(c);
            }
        }

        var factors = new List<MultivariatePolynomial<Rational>>();
        foreach (var c in chosen.Where(c => !c.Coefficient.IsConstant))
        {
            foreach (var (f, _) in MultivariatePolynomials.Factor(c.Coefficient).Factors)
            {
                if (!factors.Contains(f))
                {
                    factors.Add(f);
                }
            }
        }

        var ring = basis.Count > 0 ? basis[0].Ring : null;
        List<MultivariatePolynomial<Rational>> equations = [.. chosen.Select(c => c.G)];
        equations.Sort((a, b) => ring!.Order.Compare(a.LeadingMonomial, b.LeadingMonomial));
        return (equations, factors);
    }

    private static MultivariatePolynomial<Rational> LeadingCoefficientInFree(MultivariatePolynomial<Rational> g, int k)
    {
        var head = g.LeadingMonomial.Exponents[..k];
        return g.Ring.Create(g.Terms.Where(t => t.Monomial.Exponents.AsSpan(0, k).SequenceEqual(head))
            .Select(t => (new Monomial([.. new int[k], .. t.Monomial.Exponents[k..]]), t.Coefficient)));
    }

    // x_i = -tail / coefficient, from the smallest dependent variable upwards; null if a variable does not occur linearly
    private static Dictionary<string, Expression>? Parametrise(List<MultivariatePolynomial<Rational>> equations, string[] names, int k)
    {
        if (equations.Count != k || equations.Any(g => g.LeadingMonomial.Exponents[..k].Sum() != 1))
        {
            return null;
        }

        var result = new Dictionary<string, Expression>();
        for (int i = k; i < names.Length; i++)
        {
            result[names[i]] = Expression.Variable(names[i]);
        }

        for (int i = k - 1; i >= 0; i--)
        {
            var g = equations.Single(e => e.LeadingMonomial[i] == 1);
            var coefficient = LeadingCoefficientInFree(g, k);
            var tail = g - coefficient * g.Ring.Variable(i);
            var value = (-tail).ToExpression();
            for (int j = i + 1; j < k; j++)
            {
                value = value.Substitute(names[j], result[names[j]]);
            }

            result[names[i]] = (value / coefficient.ToExpression()).Simplify();
        }

        return result;
    }
}
