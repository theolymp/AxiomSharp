namespace AxiomSharp.Biology;

/// <summary>A person or animal of a pedigree; unknown parents count as unrelated founders.</summary>
public sealed class Person
{
    internal Person(Pedigree pedigree, string name) => (Pedigree, Name) = (pedigree, name);

    internal Pedigree Pedigree { get; }

    /// <summary>A label.</summary>
    public string Name { get; }

    /// <summary>The mother, <c>null</c> if unknown.</summary>
    public Person? Mother { get; internal set; }

    /// <summary>The father, <c>null</c> if unknown.</summary>
    public Person? Father { get; internal set; }

    /// <summary>The label.</summary>
    public override string ToString() => Name;
}

/// <summary>Persons and their parents, with the coefficients of kinship and inbreeding.</summary>
public sealed class Pedigree
{
    /// <summary>A person with these parents.</summary>
    public Person Add(string name, Person? mother = null, Person? father = null)
    {
        var person = new Person(this, name);
        SetParents(person, mother, father);
        return person;
    }

    /// <summary>Sets or changes the parents.</summary>
    /// <exception cref="ArgumentException">A person would become an ancestor of itself, or belongs to another pedigree.</exception>
    public void SetParents(Person child, Person? mother, Person? father)
    {
        ArgumentNullException.ThrowIfNull(child);
        foreach (var person in new[] { child, mother, father })
        {
            if (person is not null && person.Pedigree != this)
            {
                throw new ArgumentException($"{person} belongs to another pedigree.");
            }
        }

        foreach (var parent in new[] { mother, father })
        {
            if (parent is not null && (parent == child || Ancestors(parent).Contains(child)))
            {
                throw new ArgumentException($"{child} would be its own ancestor through {parent}.");
            }
        }

        child.Mother = mother;
        child.Father = father;
    }

    /// <summary>
    /// The kinship coefficient: the probability that an allele drawn from each of the two is identical by descent,
    /// $\varphi(x,x)=\tfrac12(1+F_x)$ and $\varphi(x,y)=\tfrac12(\varphi(m_x,y)+\varphi(f_x,y))$ for $x$ not an ancestor of $y$.
    /// </summary>
    public Rational Kinship(Person first, Person second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        var depth = new Dictionary<Person, int>();
        var memory = new Dictionary<(Person, Person), Rational>();

        int Depth(Person p) => depth.TryGetValue(p, out var d) ? d
            : depth[p] = 1 + Math.Max(p.Mother is null ? -1 : Depth(p.Mother), p.Father is null ? -1 : Depth(p.Father));

        Rational Phi(Person? x, Person? y)
        {
            if (x is null || y is null)
            {
                return Rational.Zero;
            }

            if (memory.TryGetValue((x, y), out var known))
            {
                return known;
            }

            Rational result;
            if (x == y)
            {
                result = (Rational.One + Phi(x.Mother, x.Father)) / 2;
            }
            else
            {
                // the one of the later generation is no ancestor of the other
                var (young, old) = Depth(x) >= Depth(y) ? (x, y) : (y, x);
                result = (Phi(young.Mother, old) + Phi(young.Father, old)) / 2;
            }

            memory[(x, y)] = result;
            return result;
        }

        return Phi(first, second);
    }

    /// <summary>The inbreeding coefficient: the kinship of the parents.</summary>
    public Rational Inbreeding(Person person)
    {
        ArgumentNullException.ThrowIfNull(person);
        var result = person.Mother is null || person.Father is null ? Rational.Zero : Kinship(person.Mother, person.Father);
        Steps.Add($"inbreeding coefficient of {person}: the kinship of its parents", Expression.Constant(result), "Wright");
        return result;
    }

    private static HashSet<Person> Ancestors(Person person)
    {
        var found = new HashSet<Person>();
        var open = new Stack<Person>();
        open.Push(person);
        while (open.TryPop(out var p))
        {
            foreach (var parent in new[] { p.Mother, p.Father })
            {
                if (parent is not null && found.Add(parent))
                {
                    open.Push(parent);
                }
            }
        }

        return found;
    }
}
