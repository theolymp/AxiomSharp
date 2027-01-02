using AxiomSharp.Physics;
using AxiomSharp.Statistics;

namespace AxiomSharp.Biology;

/// <summary>The sex, as far as it matters for a gene on the X chromosome.</summary>
public enum Sex
{
    /// <summary>Two X chromosomes.</summary>
    Female = 1,

    /// <summary>One X chromosome.</summary>
    Male = 2,
}

/// <summary>Where a gene of a pedigree lies.</summary>
public enum Linkage
{
    /// <summary>On an autosome: everybody has two alleles.</summary>
    Autosomal,

    /// <summary>On the X chromosome: males have one allele, from the mother.</summary>
    XLinked,
}

/// <summary>A kind of child of an X-linked cross. A son has only <paramref name="First"/>.</summary>
/// <param name="Sex">The sex of the child.</param>
/// <param name="First">The allele from the mother.</param>
/// <param name="Second">The allele from the father, <c>null</c> for a son.</param>
/// <param name="Probability">Among all children.</param>
public sealed record XLinkedChild(Sex Sex, Allele First, Allele? Second, Expression Probability)
{
    /// <summary>What the child shows.</summary>
    public Trait Trait => Second is null ? new Trait(First, null, Dominance.Complete) : GenePair.Of(First, Second).Trait;
}

/// <summary>A cross for a gene on the X chromosome: each sex has probability 1/2.</summary>
public sealed record XLinkedCross(ImmutableArray<XLinkedChild> Children)
{
    /// <inheritdoc />
    public override string ToString() => string.Join("; ", Children);

    /// <summary>Mother with two alleles, father with one.</summary>
    public static XLinkedCross Of(GenePair mother, Allele father)
    {
        ArgumentNullException.ThrowIfNull(mother);
        ArgumentNullException.ThrowIfNull(father);
        _ = GenePair.Of(mother.First, father);
        var quarter = new Rational(1, 4);
        var list = new List<XLinkedChild>();
        foreach (var allele in new[] { mother.First, mother.Second })
        {
            list.Add(new(Sex.Female, allele, father, Expression.Constant(quarter)));
            list.Add(new(Sex.Male, allele, null, Expression.Constant(quarter)));
        }

        return new([.. list.GroupBy(c => (c.Sex, c.First, c.Second)).Select(g => g.First() with
        {
            Probability = Expression.Constant(quarter * g.Count()),
        })]);
    }

    /// <summary>The probability of a child of this sex showing what <paramref name="like"/> shows.</summary>
    public Expression Phenotype(Sex sex, Trait like)
        => Children.Where(c => c.Sex == sex && c.Trait == like).Aggregate((Expression)Expression.Constant(Rational.Zero), (s, c) => s + c.Probability).Simplify();
}

/// <summary>
/// The probabilities of genotypes in a pedigree given what is observed, for one gene in Hardy-Weinberg equilibrium: a
/// person without recorded parents is drawn from the population, and so is the allele of a single missing parent.
/// </summary>
public sealed class PedigreeAnalysis
{
    private const long MaximumStates = 2_000_000;

    private readonly ImmutableArray<(Allele Allele, Rational Frequency)> _alleles;
    private readonly Dictionary<Person, Trait> _traits = [];
    private readonly Dictionary<Person, (int, int)> _genotypes = [];
    private readonly Dictionary<Person, Sex> _sexes = [];

    /// <summary>An analysis for a gene whose alleles have the given population frequencies, which add up to 1.</summary>
    public PedigreeAnalysis(Linkage linkage, params ReadOnlySpan<(Allele Allele, Rational Frequency)> frequencies)
    {
        Linkage = linkage;
        _alleles = [.. frequencies];
        if (_alleles.IsEmpty || _alleles.Any(a => a.Allele is null || a.Frequency < Rational.Zero)
            || _alleles.Aggregate(Rational.Zero, (s, a) => s + a.Frequency) != Rational.One
            || _alleles.Select(a => a.Allele).Distinct().Count() != _alleles.Length
            || _alleles.Select(a => a.Allele.Gene).Distinct().Count() != 1)
        {
            throw new ArgumentException("Give distinct alleles of one gene with frequencies that add up to 1.", nameof(frequencies));
        }
    }

    /// <summary>Where the gene lies.</summary>
    public Linkage Linkage { get; }

    /// <summary>States the sex of a person; needed for an X-linked gene unless the person is somebody's recorded parent.</summary>
    public PedigreeAnalysis IsOfSex(Person person, Sex sex)
    {
        ArgumentNullException.ThrowIfNull(person);
        _sexes[person] = Enum.IsDefined(sex) ? sex : throw new ArgumentOutOfRangeException(nameof(sex));
        return this;
    }

    /// <summary>The person shows this trait.</summary>
    public PedigreeAnalysis Observe(Person person, Trait trait)
    {
        ArgumentNullException.ThrowIfNull(person);
        _traits[person] = trait ?? throw new ArgumentNullException(nameof(trait));
        return this;
    }

    /// <summary>The genotype of the person is known.</summary>
    public PedigreeAnalysis Observe(Person person, GenePair genotype)
    {
        ArgumentNullException.ThrowIfNull(person);
        ArgumentNullException.ThrowIfNull(genotype);
        _genotypes[person] = Sorted(Index(genotype.First), Index(genotype.Second));
        return this;
    }

    /// <summary>The probability that the person has this pair, given all observations.</summary>
    public Rational Probability(Person person, GenePair genotype)
    {
        ArgumentNullException.ThrowIfNull(genotype);
        var wanted = Sorted(Index(genotype.First), Index(genotype.Second));
        return Conditional(person, g => g == wanted);
    }

    /// <summary>The probability that the person shows this trait, given all observations.</summary>
    public Rational Probability(Person person, Trait trait)
    {
        ArgumentNullException.ThrowIfNull(trait);
        return Conditional(person, g => TraitOf(g) == trait);
    }

    private int Index(Allele allele)
    {
        for (var i = 0; i < _alleles.Length; i++)
        {
            if (_alleles[i].Allele == allele)
            {
                return i;
            }
        }

        throw new ArgumentException($"The allele {allele} has no frequency in this analysis.", nameof(allele));
    }

    private static (int, int) Sorted(int a, int b) => a <= b ? (a, b) : (b, a);

    // a male X-linked genotype is stored as the same allele twice
    private Trait TraitOf((int First, int Second) g) => GenePair.Of(_alleles[g.First].Allele, _alleles[g.Second].Allele).Trait;

    private Rational Conditional(Person person, Func<(int, int), bool> query)
    {
        ArgumentNullException.ThrowIfNull(person);
        var people = new List<Person>();
        var roles = new Dictionary<Person, Sex>(_sexes);

        void Visit(Person p)
        {
            if (p.Pedigree != person.Pedigree)
            {
                throw new ArgumentException($"{p} belongs to another pedigree.");
            }

            if (people.Contains(p))
            {
                return;
            }

            foreach (var (parent, sex) in new[] { (p.Mother, Sex.Female), (p.Father, Sex.Male) })
            {
                if (parent is not null)
                {
                    if (roles.TryGetValue(parent, out var known) && known != sex)
                    {
                        throw new InvalidOperationException($"{parent} is stated as {known} but recorded as a {(sex == Sex.Female ? "mother" : "father")}.");
                    }

                    roles[parent] = sex;
                    Visit(parent);
                }
            }

            people.Add(p);
        }

        Visit(person);
        foreach (var observed in _traits.Keys.Concat(_genotypes.Keys))
        {
            Visit(observed);
        }

        var n = _alleles.Length;
        var states = 1L;
        foreach (var p in people)
        {
            if (Linkage == Linkage.XLinked && !roles.ContainsKey(p))
            {
                throw new InvalidOperationException($"The sex of {p} is needed for an X-linked gene.");
            }

            states *= Male(p) ? n : n * (n + 1) / 2;
            if (states > MaximumStates)
            {
                throw new InvalidOperationException("The pedigree is too large for exact enumeration.");
            }
        }

        var chosen = new Dictionary<Person, (int, int)>();
        var (all, hit) = (Rational.Zero, Rational.Zero);

        bool Male(Person p) => Linkage == Linkage.XLinked && roles[p] == Sex.Male;

        Rational Gamete(Person? parent, int allele)
        {
            if (parent is null)
            {
                return _alleles[allele].Frequency;
            }

            var (a, b) = chosen[parent];
            return new Rational((a == allele ? 1 : 0) + (b == allele ? 1 : 0), 2);
        }

        void Walk(int k, Rational weight)
        {
            if (k == people.Count)
            {
                all += weight;
                if (query(chosen[person]))
                {
                    hit += weight;
                }

                return;
            }

            var p = people[k];
            for (var i = 0; i < n; i++)
            {
                for (var j = i; j < n; j++)
                {
                    if (Male(p) && j != i)
                    {
                        continue;
                    }

                    var g = (i, j);
                    if ((_genotypes.TryGetValue(p, out var known) && known != g) || (_traits.TryGetValue(p, out var trait) && TraitOf(g) != trait))
                    {
                        continue;
                    }

                    var share = Male(p) ? Gamete(p.Mother, i)
                        : i == j ? Gamete(p.Mother, i) * Gamete(p.Father, i)
                        : Gamete(p.Mother, i) * Gamete(p.Father, j) + Gamete(p.Mother, j) * Gamete(p.Father, i);
                    if (!share.IsZero)
                    {
                        chosen[p] = g;
                        Walk(k + 1, weight * share);
                    }
                }
            }
        }

        Walk(0, Rational.One);
        if (all.IsZero)
        {
            throw new InvalidOperationException("The observations are impossible together.");
        }

        var result = hit / all;
        Steps.Add("pedigree: sum over all genotypes compatible with the observations, divided by their total", Expression.Constant(result), "conditional probability");
        return result;
    }

    /// <inheritdoc />
    public override string ToString() => $"{Linkage} pedigree analysis; {string.Join(", ", _alleles.Select(a => $"{a.Allele} = {a.Frequency}"))}";
}

public sealed partial record Cross
{
    /// <summary>
    /// The chi-square test of counted offspring against this cross. Each entry names a phenotype by an individual that shows
    /// it; phenotypes not listed count $0$. Every expected count has to be at least 5.
    /// </summary>
    public AdvancedHypothesisTesting.NonparametricTestResult ChiSquare(params ReadOnlySpan<(ImmutableArray<GenePair> Like, int Count)> observed)
    {
        var counts = new Dictionary<Loci<Trait>, int>();
        foreach (var (like, count) in observed)
        {
            var key = new Loci<Trait>(InOrder([.. like]).Select(p => p.Trait));
            ArgumentOutOfRangeException.ThrowIfNegative(count, nameof(observed));
            if (!Phenotypes.ContainsKey(key))
            {
                throw new ArgumentException($"The phenotype {key} cannot occur in this cross.", nameof(observed));
            }

            if (!counts.TryAdd(key, count))
            {
                throw new ArgumentException($"The phenotype {key} is counted twice.", nameof(observed));
            }
        }

        var keys = Phenotypes.Keys.OrderBy(k => k.ToString(), StringComparer.Ordinal).ToList();
        return AdvancedHypothesisTesting.ChiSquareGoodnessOfFit(
            keys.Select(k => counts.GetValueOrDefault(k)).ToList(),
            keys.Select(k => Phenotypes[k] is ConstantExpression { Value: var p } ? p
                : throw new InvalidOperationException("The cross has letters: give a numeric recombination fraction.")).ToList());
    }

    /// <summary>The Punnett square of two parents as SVG: gametes on the edges, offspring in the cells.</summary>
    public static string PunnettSvg(Parent mother, Parent father)
    {
        _ = Of(mother, father);
        var (rows, columns) = (mother.Gametes.Length, father.Gametes.Length);
        if (rows > 16 || columns > 16)
        {
            throw new ArgumentException("A square with more than 16 gametes on a side is not drawn.", nameof(mother));
        }

        var svg = new SvgCanvas(0, columns + 1, 0, rows + 1, 90 * (columns + 1) + 80, 44 * (rows + 1) + 80);
        for (var i = 0; i <= rows + 1; i++)
        {
            svg.Line(0, i, columns + 1, i);
        }

        for (var j = 0; j <= columns + 1; j++)
        {
            svg.Line(j, 0, j, rows + 1);
        }

        static string Gamete((Loci<Allele> Alleles, Expression Probability) g) => $"{string.Concat(g.Alleles.Values.Select(a => a.Symbol))} ({g.Probability})";
        for (var j = 0; j < columns; j++)
        {
            svg.Text(j + 1.5, rows + 0.3, Gamete(father.Gametes[j]), "#1f77b4", "middle");
        }

        for (var i = 0; i < rows; i++)
        {
            var y = rows - i - 0.7;
            svg.Text(0.5, y, Gamete(mother.Gametes[i]), "#d62728", "middle");
            for (var j = 0; j < columns; j++)
            {
                var pairs = mother.Gametes[i].Alleles.Values.Select(a => GenePair.Of(a,
                    father.Gametes[j].Alleles.Values.First(f => f.Gene == a.Gene)));
                svg.Text(j + 1.5, y, string.Join(" ", pairs), anchor: "middle");
            }
        }

        return svg.ToString();
    }
}
