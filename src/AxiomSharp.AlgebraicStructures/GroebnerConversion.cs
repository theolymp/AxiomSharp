using AxiomSharp.Core.Solving;
using AxiomSharp.Core.Algebra;

namespace AxiomSharp.AlgebraicStructures;

// change of monomial order for zero-dimensional ideals (FGLM)
public static partial class Groebner
{
    /// <summary>
    /// Computes the graded reverse lexicographic basis and converts it to the order of <paramref name="ring"/>. False if the
    /// order is graded, there are fewer non-zero generators than variables, the generators are already a Gröbner basis by the
    /// product criterion, or the ideal has positive
    /// dimension (then there is no finite quotient to convert in).
    /// </summary>
    private static bool TryBasisByConversion<T>(MultivariatePolynomialRing<T> ring, List<MultivariatePolynomial<T>> input,
        GroebnerAlgorithm algorithm, out IReadOnlyList<MultivariatePolynomial<T>> basis)
    {
        basis = [];
        if (ring.Order == MonomialOrder.GradedReverseLex || ring.Order == MonomialOrder.GradedLex || ring.Variables.Count < 2
            || input.Count(p => !p.IsZero) < ring.Variables.Count   // never zero-dimensional (Krull), unless 1 lies in the ideal
            || HasCoprimeLeadingMonomials(input))
        {
            return false;
        }

        var graded = ring.WithOrder(MonomialOrder.GradedReverseLex);
        var generators = input.Select(graded.Embed).ToList();
        IReadOnlyList<MultivariatePolynomial<T>> source;
        Derivation? trial = null;
        if (Steps.IsRecording)
        {
            // recorded separately: the steps are only kept if this computation is the one that answers
            var solution = Steps.Capture(() => DirectBasis(graded, generators, algorithm));
            (source, trial) = (solution.Value, solution.Steps);
        }
        else
        {
            source = DirectBasis(graded, generators, algorithm);
        }

        bool wholeRing = source is [{ IsConstant: true, IsZero: false }];
        if (!wholeRing && !Enumerable.Range(0, ring.Variables.Count).All(i =>
                source.Any(g => g.LeadingMonomial[i] > 0 && g.LeadingMonomial[i] == g.LeadingMonomial.TotalDegree)))
        {
            return false;
        }

        foreach (var step in trial ?? Enumerable.Empty<DerivationStep>())
        {
            Steps.Add(step);
        }

        basis = wholeRing ? [ring.One] : Convert(source, ring);
        return true;
    }

    // every two non-zero generators have coprime leading monomials: all S-polynomials reduce to 0
    private static bool HasCoprimeLeadingMonomials<T>(List<MultivariatePolynomial<T>> input)
    {
        var leading = input.Where(p => !p.IsZero).Select(p => p.LeadingMonomial).ToList();
        for (int i = 0; i < leading.Count; i++)
        {
            for (int j = i + 1; j < leading.Count; j++)
            {
                if (!leading[i].IsCoprimeTo(leading[j]))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// FGLM: walks the monomials in increasing target order and takes the normal form of each modulo <paramref name="source"/>,
    /// a reduced Gröbner basis of a proper zero-dimensional ideal. A monomial $m$ whose normal form is independent of the
    /// previous ones is a standard monomial $s_k$ of the target order; a dependency $\operatorname{NF}(m) = \sum_k a_k
    /// \operatorname{NF}(s_k)$ gives the basis element $m - \sum_k a_k s_k$, whose leading monomial is $m$.
    /// </summary>
    private static List<MultivariatePolynomial<T>> Convert<T>(IReadOnlyList<MultivariatePolynomial<T>> source,
        MultivariatePolynomialRing<T> target)
    {
        var graded = source[0].Ring;
        var d = target.Domain;
        int n = target.Variables.Count;
        var variables = Enumerable.Range(0, n).Select(i => new Monomial([.. Enumerable.Range(0, n).Select(j => i == j ? 1 : 0)])).ToArray();
        var one = new Monomial(new int[n]);

        // coordinates: the standard monomials of the source basis
        var index = new Dictionary<Monomial, int> { [one] = 0 };
        var standard = new List<Monomial> { one };
        for (int k = 0; k < standard.Count; k++)
        {
            foreach (var x in variables)
            {
                var m = standard[k].Multiply(x);
                if (!index.ContainsKey(m) && !source.Any(g => g.LeadingMonomial.Divides(m)))
                {
                    index[m] = standard.Count;
                    standard.Add(m);
                }
            }
        }

        int dimension = standard.Count;
        var products = new Dictionary<(int Variable, int Standard), (int Column, T Value)[]>();

        // NF(x_i s_k), computed once
        (int Column, T Value)[] Product(int i, int k)
        {
            if (!products.TryGetValue((i, k), out var row))
            {
                var m = standard[k].Multiply(variables[i]);
                row = index.TryGetValue(m, out int column)
                    ? [(column, d.One)]
                    : [.. Reduce(graded.FromSorted([(m, d.One)]), source).Terms.Select(t => (index[t.Monomial], t.Coefficient))];
                products[(i, k)] = row;
            }

            return row;
        }

        T[] Zeros()
        {
            var v = new T[dimension];
            Array.Fill(v, d.Zero);
            return v;
        }

        var found = new List<Monomial>();                        // the standard monomials s_k of the target order
        var forms = new List<T[]>();                             // NF(s_k)
        var echelon = new List<(int Pivot, T[] Row, T[] Combination)>(); // Row = sum_k Combination[k] NF(s_k), Row[Pivot] = 1
        var result = new List<MultivariatePolynomial<T>>();
        var leading = new List<Monomial>();
        var open = new SortedDictionary<Monomial, (int Variable, int From)>(Comparer<Monomial>.Create(target.Order.Compare))
        {
            [one] = (-1, -1),
        };
        while (open.Count > 0)
        {
            WorkBudget.Current?.Charge(SearchStage.Elimination, (long)dimension * (echelon.Count + 1));
            var (m, origin) = open.First();
            open.Remove(m);
            if (leading.Any(l => l.Divides(m)))
            {
                continue;
            }

            var form = Zeros();
            if (origin.From < 0)
            {
                form[0] = d.One;
            }
            else
            {
                var previous = forms[origin.From];
                for (int k = 0; k < dimension; k++)
                {
                    if (d.IsZero(previous[k]))
                    {
                        continue;
                    }

                    foreach (var (column, value) in Product(origin.Variable, k))
                    {
                        form[column] = d.Add(form[column], d.Multiply(previous[k], value));
                    }
                }
            }

            var rest = (T[])form.Clone();
            var combination = Zeros();                           // rest = NF(m) + sum_k combination[k] NF(s_k)
            foreach (var (pivot, row, rowCombination) in echelon)
            {
                var a = rest[pivot];
                if (d.IsZero(a))
                {
                    continue;
                }

                for (int k = 0; k < dimension; k++)
                {
                    if (!d.IsZero(row[k]))
                    {
                        rest[k] = d.Subtract(rest[k], d.Multiply(a, row[k]));
                    }

                    if (!d.IsZero(rowCombination[k]))
                    {
                        combination[k] = d.Subtract(combination[k], d.Multiply(a, rowCombination[k]));
                    }
                }
            }

            int lead = Array.FindIndex(rest, c => !d.IsZero(c));
            if (lead < 0)
            {
                var terms = new Dictionary<Monomial, T> { [m] = d.One };
                for (int k = 0; k < found.Count; k++)
                {
                    if (!d.IsZero(combination[k]))
                    {
                        terms[found[k]] = combination[k];
                    }
                }

                result.Add(target.FromDictionary(terms));
                leading.Add(m);
                continue;
            }

            int position = found.Count;
            found.Add(m);
            forms.Add(form);
            combination[position] = d.One;
            var inverse = Inverse(d, rest[lead]);
            for (int k = 0; k < dimension; k++)
            {
                rest[k] = d.Multiply(rest[k], inverse);
                combination[k] = d.Multiply(combination[k], inverse);
            }

            echelon.Add((lead, rest, combination));
            for (int i = 0; i < n; i++)
            {
                open.TryAdd(m.Multiply(variables[i]), (i, position));
            }
        }

        if (Steps.IsRecording)
        {
            Steps.AddFormula($"Reduced Gröbner basis ({target.Order}), converted from {graded.Order} by linear algebra in the quotient of dimension {dimension} (FGLM)",
                @"G = \left\{ " + string.Join(", ", result.Select(p => p.ToLatex())) + @" \right\}", "reduced Gröbner basis");
        }

        return result;
    }
}
