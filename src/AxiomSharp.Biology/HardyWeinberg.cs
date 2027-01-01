namespace AxiomSharp.Biology;

/// <summary>Allele and genotype frequencies of a large population mating at random without selection, mutation or migration.</summary>
public static class HardyWeinberg
{
    private const int TableLimit = 1_000_000;

    /// <summary>
    /// Genotype frequencies from the allele frequencies: entry $(i,i)$ is $p_i^2$, entry $(i,j)$ with $i\lt j$ is $2p_ip_j$
    /// and entry $(j,i)$ is $0$.
    /// </summary>
    public static Expression[,] Genotypes(params Expression[] alleles)
    {
        ArgumentNullException.ThrowIfNull(alleles);
        var result = new Expression[alleles.Length, alleles.Length];
        for (var i = 0; i < alleles.Length; i++)
        {
            for (var j = 0; j < alleles.Length; j++)
            {
                result[i, j] = (i == j ? alleles[i] * alleles[i] : i < j ? 2 * alleles[i] * alleles[j] : Expression.Constant(Rational.Zero)).Simplify();
            }
        }

        return result;
    }

    /// <summary>
    /// Allele frequencies counted in a sample: <paramref name="genotypes"/>[i, j] individuals carry the alleles $i$ and $j$
    /// (either order, both entries add up). This needs no equilibrium.
    /// </summary>
    public static ImmutableArray<Rational> AlleleFrequencies(int[,] genotypes)
    {
        var (counts, _, n) = Count(genotypes);
        return [.. counts.Select(c => new Rational(c, 2 * n))];
    }

    /// <summary>The frequency $q=\sqrt{Q}$ of a recessive allele from the share $Q$ of the recessive phenotype, in equilibrium.</summary>
    public static Expression RecessiveAllele(Expression recessivePhenotype) => Fn.Sqrt(recessivePhenotype).Simplify();

    /// <summary>
    /// The two frequencies $p=(1\pm\sqrt{1-2H})/2$ of an allele of two that give the share $H\le\tfrac12$ of heterozygotes; the data
    /// do not tell which of the two it is.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A numeric share outside $[0,\tfrac12]$.</exception>
    public static (Expression Smaller, Expression Larger) FromHeterozygotes(Expression heterozygotes)
    {
        ArgumentNullException.ThrowIfNull(heterozygotes);
        if (heterozygotes.Simplify() is ConstantExpression { Value: var h } && (h < Rational.Zero || h > new Rational(1, 2)))
        {
            throw new ArgumentOutOfRangeException(nameof(heterozygotes), $"The share {h} of heterozygotes is not in [0, 1/2].");
        }

        var root = Fn.Sqrt(1 - (2 * heterozygotes));
        return (((1 - root) / 2).Simplify(), ((1 + root) / 2).Simplify());
    }

    /// <summary>
    /// The exact test (two-sided): the probability, given the allele counts $n_a$ of $n$ individuals, of all genotype tables that
    /// are at most as probable as the observed one, with
    /// $P=\dfrac{n!\,\prod_a n_a!\;2^{h}}{(2n)!\,\prod_{a\le b}n_{ab}!}$ and $h$ the number of heterozygotes.
    /// </summary>
    /// <exception cref="ArgumentException">More than a million tables would have to be visited.</exception>
    public static Rational ExactTest(int[,] genotypes)
    {
        var (counts, observed, n) = Count(genotypes);
        var k = counts.Length;
        var factorial = new BigInteger[(2 * n) + 1];
        factorial[0] = 1;
        for (var i = 1; i < factorial.Length; i++)
        {
            factorial[i] = factorial[i - 1] * i;
        }

        var fixedPart = counts.Aggregate(factorial[n], (p, c) => p * factorial[c]);
        Rational Probability(int[,] table)
        {
            var below = factorial[2 * n];
            var heterozygotes = 0;
            for (var i = 0; i < k; i++)
            {
                for (var j = i; j < k; j++)
                {
                    below *= factorial[table[i, j]];
                    heterozygotes += i == j ? 0 : table[i, j];
                }
            }

            return new Rational(fixedPart << heterozygotes, below);
        }

        var limit = Probability(observed);
        var total = Rational.Zero;
        var visited = 0;
        var current = new int[k, k];
        var left = (int[])counts.Clone();

        // fill the upper triangle cell by cell; the last cell of a row is the homozygote, fixed by the copies left
        void Visit(int row, int column)
        {
            if (row == k)
            {
                if (++visited > TableLimit)
                {
                    throw new ArgumentException("The sample has too many genotype tables for the exact test.", nameof(genotypes));
                }

                var p = Probability(current);
                if (p <= limit)
                {
                    total += p;
                }

                return;
            }

            if (column == k)
            {
                if (left[row] % 2 == 0)
                {
                    current[row, row] = left[row] / 2;
                    Visit(row + 1, row + 2);
                }

                return;
            }

            var most = Math.Min(left[row], left[column]);
            for (var x = 0; x <= most; x++)
            {
                current[row, column] = x;
                left[row] -= x;
                left[column] -= x;
                Visit(row, column + 1);
                left[row] += x;
                left[column] += x;
            }
        }

        Visit(0, 1);
        Steps.Add("sum of the probabilities of all genotype tables with the same allele counts that are no more probable than the observed one", Expression.Constant(total), "exact test");
        return total;
    }

    private static (int[] Alleles, int[,] Upper, int Individuals) Count(int[,] genotypes)
    {
        ArgumentNullException.ThrowIfNull(genotypes);
        var k = genotypes.GetLength(0);
        if (k < 2 || genotypes.GetLength(1) != k)
        {
            throw new ArgumentException("The table needs one row and column per allele, at least two.", nameof(genotypes));
        }

        var alleles = new int[k];
        var upper = new int[k, k];
        var n = 0;
        for (var i = 0; i < k; i++)
        {
            for (var j = 0; j < k; j++)
            {
                var x = genotypes[i, j];
                ArgumentOutOfRangeException.ThrowIfNegative(x, nameof(genotypes));
                upper[Math.Min(i, j), Math.Max(i, j)] += x;
                alleles[i] += x;
                alleles[j] += x;
                n += x;
            }
        }

        if (n == 0)
        {
            throw new ArgumentException("The sample is empty.", nameof(genotypes));
        }

        return (alleles, upper, n);
    }
}
