namespace AxiomSharp.Biology;

/// <summary>How the two alleles of a heterozygote show.</summary>
public enum Dominance
{
    /// <summary>Only the dominant allele shows.</summary>
    Complete,

    /// <summary>The heterozygote lies between the homozygotes.</summary>
    Incomplete,

    /// <summary>Both alleles show side by side.</summary>
    Codominant,
}

/// <summary>A variant of a gene.</summary>
public sealed record Allele(Gene Gene, int Rank, string Symbol)
{
    internal static string Mismatch(Gene first, Gene second) => first.Lineage == second.Lineage
        ? $"They belong to different versions of the gene {first.Name}: With(...) returns a new gene; take all alleles from that one."
        : $"They belong to different genes ({first.Name}, {second.Name}).";

    /// <summary>The symbol.</summary>
    public override string ToString() => Symbol;
}

/// <summary>
/// A gene with its alleles in the order of dominance: between two alleles the earlier one is the dominant one under
/// <see cref="Biology.Dominance.Complete"/>. Pairs may have their own dominance (the blood groups: A and B codominant, O recessive).
/// </summary>
public sealed class Gene
{
    private ImmutableDictionary<(int, int), Dominance> _pairs = ImmutableDictionary<(int, int), Dominance>.Empty;

    /// <summary>A gene with two or more alleles, named by their symbols.</summary>
    /// <exception cref="ArgumentException">Fewer than two or repeated symbols.</exception>
    public Gene(string name, Dominance dominance, params string[] symbols)
    {
        ArgumentNullException.ThrowIfNull(symbols);
        if (symbols.Length < 2 || symbols.Distinct(StringComparer.Ordinal).Count() != symbols.Length)
        {
            throw new ArgumentException("A gene needs two or more different alleles.", nameof(symbols));
        }

        Name = name;
        Dominance = dominance;
        Alleles = [.. symbols.Select((s, i) => new Allele(this, i, s))];
    }

    // shared by a gene and the genes With(...) makes of it
    internal object Lineage { get; private set; } = new();

    /// <summary>A gene with a dominant and a recessive allele.</summary>
    public static Gene Simple(string name, string dominant, string recessive) => new(name, Dominance.Complete, dominant, recessive);

    /// <summary>Name of the gene.</summary>
    public string Name { get; }

    /// <summary>Dominance of the pairs that have none of their own.</summary>
    public Dominance Dominance { get; }

    /// <summary>The alleles, the most dominant first.</summary>
    public ImmutableArray<Allele> Alleles { get; }

    /// <summary>The first allele.</summary>
    public Allele Dominant => Alleles[0];

    /// <summary>The last allele.</summary>
    public Allele Recessive => Alleles[^1];

    /// <summary>
    /// A new gene in which these two alleles have their own dominance. This gene stays as it is, and its alleles do not belong
    /// to the new one: take the alleles of crosses and pairs from the returned gene. The arguments may also come from a gene
    /// this one was made from, so that calls can be chained.
    /// </summary>
    /// <exception cref="ArgumentException">An allele of another gene.</exception>
    public Gene With(Allele first, Allele second, Dominance dominance)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        foreach (var allele in new[] { first, second })
        {
            if (allele.Gene.Lineage != Lineage)
            {
                throw new ArgumentException($"{allele} is an allele of the gene {allele.Gene.Name}, not of {Name}.");
            }
        }

        var copy = new Gene(Name, Dominance, [.. Alleles.Select(a => a.Symbol)]) { Lineage = Lineage };
        copy._pairs = _pairs.SetItem((Math.Min(first.Rank, second.Rank), Math.Max(first.Rank, second.Rank)), dominance);
        return copy;
    }

    /// <summary>The dominance between two alleles of this gene.</summary>
    public Dominance Between(Allele first, Allele second)
    {
        var pair = GenePair.Of(first, second);
        if (pair.First.Gene != this)
        {
            throw new ArgumentException($"{first} and {second} are not alleles of this gene. " + Allele.Mismatch(this, pair.First.Gene));
        }

        return _pairs.GetValueOrDefault((pair.First.Rank, pair.Second.Rank), Dominance);
    }
}

/// <summary>The two alleles an individual carries at a gene, in the order of dominance.</summary>
public sealed record GenePair
{
    private GenePair(Allele first, Allele second) => (First, Second) = (first, second);

    /// <summary>The allele of lower rank.</summary>
    public Allele First { get; }

    /// <summary>The other allele.</summary>
    public Allele Second { get; }

    /// <summary>The pair of two alleles of one gene, in either order.</summary>
    /// <exception cref="ArgumentException">The alleles belong to different genes or versions of a gene.</exception>
    public static GenePair Of(Allele first, Allele second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        if (first.Gene != second.Gene)
        {
            throw new ArgumentException($"{first} and {second} cannot form a pair. " + Allele.Mismatch(first.Gene, second.Gene));
        }

        return first.Rank <= second.Rank ? new GenePair(first, second) : new GenePair(second, first);
    }

    /// <summary>What shows: one allele, or both under incomplete dominance and codominance.</summary>
    public Trait Trait => First == Second || First.Gene.Between(First, Second) == Dominance.Complete
        ? new Trait(First, null, Dominance.Complete)
        : new Trait(First, Second, First.Gene.Between(First, Second));

    /// <summary>For example <c>Aa</c>.</summary>
    public override string ToString() => First.Symbol + Second.Symbol;
}

/// <summary>The visible form at one gene: one allele, or a mixture or the sum of two.</summary>
public sealed record Trait(Allele Shown, Allele? Also, Dominance Kind)
{
    /// <summary>The symbol, two symbols with <c>~</c> (in between) or <c>+</c> (both).</summary>
    public override string ToString() => Also is null ? Shown.Symbol : Shown.Symbol + (Kind == Dominance.Incomplete ? "~" : "+") + Also.Symbol;
}

/// <summary>Values at several genes, equal if the values are.</summary>
public readonly struct Loci<T> : IEquatable<Loci<T>>
    where T : notnull
{
    /// <summary>The values in the order of the genes.</summary>
    public Loci(IEnumerable<T> values) => Values = [.. values];

    /// <summary>The values.</summary>
    public ImmutableArray<T> Values { get; }

    /// <inheritdoc/>
    public bool Equals(Loci<T> other) => Values.SequenceEqual(other.Values);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Loci<T> other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => Values.Aggregate(0, HashCode.Combine);

    /// <summary>The values separated by spaces.</summary>
    public override string ToString() => string.Join(" ", Values);
}

/// <summary>A parent of a cross: the combinations of alleles its gametes can carry, with their probabilities.</summary>
public sealed class Parent
{
    private Parent(ImmutableArray<(Loci<Allele> Alleles, Expression Probability)> gametes) => Gametes = gametes;

    /// <summary>The gametes; equal combinations are listed once.</summary>
    public ImmutableArray<(Loci<Allele> Alleles, Expression Probability)> Gametes { get; }

    /// <summary>A parent whose genes are inherited independently of each other.</summary>
    public static Parent Of(params GenePair[] genes)
    {
        ArgumentNullException.ThrowIfNull(genes);
        if (genes.Select(g => g.First.Gene).Distinct().Count() != genes.Length)
        {
            throw new ArgumentException("Each gene may be given only once.", nameof(genes));
        }

        IEnumerable<ImmutableArray<Allele>> combinations = [ImmutableArray<Allele>.Empty];
        foreach (var gene in genes)
        {
            combinations = combinations.SelectMany(c => new[] { c.Add(gene.First), c.Add(gene.Second) }).ToList();
        }

        var share = Expression.Constant(new Rational(BigInteger.One, BigInteger.One << genes.Length));
        return Collect(combinations.Select(c => (new Loci<Allele>(c), (Expression)share)));
    }

    /// <summary>
    /// A parent heterozygous or not at two genes on one chromosome pair: <paramref name="chromosome"/> and
    /// <paramref name="other"/> hold the alleles of the first and second gene. A gamete is recombinant with probability
    /// <paramref name="recombination"/> between $0$ (complete linkage) and $\tfrac12$ (independence); letters are allowed.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A numeric recombination fraction outside $[0,\tfrac12]$.</exception>
    public static Parent Linked((Allele First, Allele Second) chromosome, (Allele First, Allele Second) other, Expression recombination)
    {
        ArgumentNullException.ThrowIfNull(recombination);
        if (recombination.Simplify() is ConstantExpression { Value: var r } && (r < Rational.Zero || r > new Rational(1, 2)))
        {
            throw new ArgumentOutOfRangeException(nameof(recombination), $"The recombination fraction {r} is not in [0, 1/2].");
        }

        var first = GenePair.Of(chromosome.First, other.First);
        var second = GenePair.Of(chromosome.Second, other.Second);
        if (first.First.Gene == second.First.Gene)
        {
            throw new ArgumentException("Linkage is between two different genes.", nameof(other));
        }

        var kept = (1 - recombination) / 2;
        var changed = recombination / 2;
        return Collect(
        [
            (new Loci<Allele>([chromosome.First, chromosome.Second]), kept),
            (new Loci<Allele>([other.First, other.Second]), kept),
            (new Loci<Allele>([chromosome.First, other.Second]), changed),
            (new Loci<Allele>([other.First, chromosome.Second]), changed),
        ]);
    }

    private static Parent Collect(IEnumerable<(Loci<Allele>, Expression)> gametes)
        => new([.. Cross.Sum(gametes).Select(g => (g.Key, g.Value))]);
}

/// <summary>The offspring of two parents: genotypes and phenotypes with exact probabilities.</summary>
public sealed partial record Cross(
    ImmutableDictionary<Loci<GenePair>, Expression> Genotypes,
    ImmutableDictionary<Loci<Trait>, Expression> Phenotypes)
{
    /// <summary>
    /// Every gamete of one parent meets every gamete of the other. The genes are matched by identity; the offspring list them
    /// in the order of the mother.
    /// </summary>
    /// <exception cref="ArgumentException">The parents are not described by the same genes.</exception>
    public static Cross Of(Parent mother, Parent father)
    {
        ArgumentNullException.ThrowIfNull(mother);
        ArgumentNullException.ThrowIfNull(father);
        var genes = mother.Gametes[0].Alleles.Values.Select(a => a.Gene).ToList();
        var order = Order(genes, [.. father.Gametes[0].Alleles.Values.Select(a => a.Gene)]);
        var genotypes = Sum(
            from m in mother.Gametes
            from f in father.Gametes
            select (new Loci<GenePair>(m.Alleles.Values.Zip(order, (a, k) => GenePair.Of(a, f.Alleles.Values[k]))), m.Probability * f.Probability));
        var phenotypes = Sum(genotypes.Select(g => (new Loci<Trait>(g.Key.Values.Select(p => p.Trait)), g.Value)));
        var cross = new Cross(genotypes, phenotypes);
        Steps.Add("each gamete of one parent meets each gamete of the other, probabilities multiply and equal offspring add up", Expression.Constant(new Rational(genotypes.Count)), "Mendelian inheritance");
        return cross;
    }

    /// <summary>The probability of the offspring with these pairs, in any order; $0$ if it cannot occur.</summary>
    /// <exception cref="ArgumentException">Not exactly one pair for every gene of the cross.</exception>
    public Expression Genotype(params GenePair[] genes)
        => Genotypes.GetValueOrDefault(new Loci<GenePair>(InOrder(genes)), Expression.Constant(Rational.Zero));

    /// <summary>The probability of the phenotype shown by an individual with these pairs, in any order.</summary>
    /// <exception cref="ArgumentException">Not exactly one pair for every gene of the cross.</exception>
    public Expression Phenotype(params GenePair[] genes)
        => Phenotypes.GetValueOrDefault(new Loci<Trait>(InOrder(genes).Select(p => p.Trait)), Expression.Constant(Rational.Zero));

    private IEnumerable<GenePair> InOrder(GenePair[] pairs)
    {
        ArgumentNullException.ThrowIfNull(pairs);
        var genes = Genotypes.Keys.First().Values.Select(p => p.First.Gene).ToList();
        var order = Order(genes, [.. pairs.Select(p => p.First.Gene)]);
        return order.Select(i => pairs[i]);
    }

    // for every wanted gene its position among the given ones
    private static int[] Order(List<Gene> wanted, List<Gene> given)
    {
        foreach (var gene in given)
        {
            if (!wanted.Contains(gene))
            {
                var version = wanted.FirstOrDefault(w => w.Lineage == gene.Lineage);
                throw new ArgumentException(version is null
                    ? $"The gene {gene.Name} is not part of this cross."
                    : $"The gene {gene.Name} is not part of this cross. " + Allele.Mismatch(version, gene));
            }
        }

        if (given.Count != wanted.Count || given.Distinct().Count() != given.Count)
        {
            throw new ArgumentException($"Each gene of the cross is needed exactly once: {string.Join(", ", wanted.Select(g => g.Name))}.");
        }

        return [.. wanted.Select(w => given.IndexOf(w))];
    }

    internal static ImmutableDictionary<TKey, Expression> Sum<TKey>(IEnumerable<(TKey, Expression)> items)
        where TKey : notnull
        => items.GroupBy(x => x.Item1).ToImmutableDictionary(
            g => g.Key,
            g => g.Select(x => x.Item2).Aggregate((a, b) => a + b).Simplify());
}
