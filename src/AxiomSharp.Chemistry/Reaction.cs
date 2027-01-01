using System.Globalization;
using System.Numerics;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Chemistry;

/// <summary>A species with its stoichiometric coefficient.</summary>
public readonly record struct ReactionTerm(int Coefficient, ChemicalFormula Species);

/// <summary>The species of one side of a reaction.</summary>
public sealed class ReactionSide
{
    internal ReactionSide(ImmutableArray<ReactionTerm> terms) => Terms = terms;

    /// <summary>The terms in the order written, equal species merged.</summary>
    public ImmutableArray<ReactionTerm> Terms { get; }

    /// <summary>One species with coefficient 1.</summary>
    public static implicit operator ReactionSide(ChemicalFormula formula) => new([new ReactionTerm(1, formula)]);

    /// <summary>One term.</summary>
    public static implicit operator ReactionSide(ReactionTerm term) => new(Merge([term]));

    /// <summary>Joins terms.</summary>
    public static ReactionSide operator +(ReactionSide left, ReactionSide right) => new(Merge([.. left.Terms, .. right.Terms]));

    /// <summary>A reaction.</summary>
    public static Reaction operator >>(ReactionSide left, ReactionSide right) => new(left, right);

    internal static ImmutableArray<ReactionTerm> Merge(IReadOnlyList<ReactionTerm> terms)
    {
        ArgumentNullException.ThrowIfNull(terms);
        var merged = new List<ReactionTerm>();
        foreach (var term in terms)
        {
            ArgumentNullException.ThrowIfNull(term.Species, nameof(terms));
            ArgumentOutOfRangeException.ThrowIfLessThan(term.Coefficient, 1, nameof(terms));
            var at = merged.FindIndex(t => t.Species.Equals(term.Species));
            if (at < 0)
            {
                merged.Add(term);
            }
            else
            {
                merged[at] = merged[at] with { Coefficient = checked(merged[at].Coefficient + term.Coefficient) };
            }
        }

        return [.. merged];
    }

    /// <inheritdoc/>
    public override string ToString() => string.Join(" + ", Terms.Select(t => (t.Coefficient == 1 ? "" : t.Coefficient.ToString(CultureInfo.InvariantCulture) + " ") + t.Species));

    internal string ToLatex() => string.Join(" + ", Terms.Select(t => (t.Coefficient == 1 ? "" : t.Coefficient.ToString(CultureInfo.InvariantCulture) + @"\,") + t.Species.ToLatex()));
}

/// <summary>How a reaction can be balanced.</summary>
public enum BalanceStatus
{
    /// <summary>One solution up to a common factor.</summary>
    Unique,

    /// <summary>Several independent reactions: the species do not fix the proportions.</summary>
    Several,

    /// <summary>No balancing with these species on these sides.</summary>
    Impossible,
}

/// <summary>The result of balancing.</summary>
/// <param name="Status">Unique, several independent solutions, or impossible.</param>
/// <param name="Reaction">The balanced reaction with the smallest whole coefficients if unique, otherwise <c>null</c>.</param>
/// <param name="Independent">
/// For several solutions a basis of the null space, each written as a reaction; every balancing is a combination of them.
/// </param>
/// <param name="Reason">Why there is no unique balancing, otherwise <c>null</c>.</param>
public sealed partial record Balancing(BalanceStatus Status, Reaction? Reaction, ImmutableArray<Reaction> Independent, string? Reason);

/// <summary>A reaction <c>reactants -&gt; products</c>.</summary>
public sealed class Reaction : IEquatable<Reaction>
{
    /// <summary>A reaction from its two sides.</summary>
    public Reaction(ReactionSide reactants, ReactionSide products)
    {
        ArgumentNullException.ThrowIfNull(reactants);
        ArgumentNullException.ThrowIfNull(products);
        (Reactants, Products) = (reactants.Terms, products.Terms);
        if (Reactants.IsEmpty || Products.IsEmpty)
        {
            throw new ArgumentException("A reaction needs reactants and products.", nameof(reactants));
        }
    }

    /// <summary>The left side.</summary>
    public ImmutableArray<ReactionTerm> Reactants { get; }

    /// <summary>The right side.</summary>
    public ImmutableArray<ReactionTerm> Products { get; }

    // species with their stoichiometric number: negative for reactants
    internal IEnumerable<(ChemicalFormula Species, int Nu)> Signed =>
        Reactants.Select(t => (t.Species, -t.Coefficient)).Concat(Products.Select(t => (t.Species, t.Coefficient)));

    /// <summary>The stoichiometric number $\nu$ of a species: negative for reactants, 0 if it does not occur.</summary>
    public int Nu(ChemicalFormula species) => Signed.Where(s => s.Species.Equals(species)).Sum(s => s.Nu);

    /// <summary>Parses <c>a + b -&gt; c + d</c>; <c>=</c>, <c>&lt;=&gt;</c> and arrows are accepted as well.</summary>
    public static implicit operator Reaction(string text) => Parse(text);

    /// <summary>Parses a reaction; coefficients may be written and are kept.</summary>
    /// <exception cref="FormatException">The text is not a reaction.</exception>
    public static Reaction Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var sides = text.Split(["<=>", "->", "→", "⇌", "="], StringSplitOptions.TrimEntries);
        return sides.Length != 2
            ? throw new FormatException($"'{text}' needs exactly one arrow.")
            : new(Side(sides[0], text), Side(sides[1], text));
    }

    private static ReactionSide Side(string side, string text)
    {
        var pieces = new List<string>();
        var start = 0;
        for (var i = 0; i < side.Length; i++)
        {
            if (side[i] != '+')
            {
                continue;
            }

            // a plus is a charge if nothing, another plus or a state symbol follows
            var rest = side[(i + 1)..].TrimStart();
            var state = new[] { "(aq)", "(s)", "(g)", "(l)" }.Any(s => rest.StartsWith(s, StringComparison.Ordinal));
            if (rest.Length > 0 && rest[0] != '+' && !state)
            {
                pieces.Add(side[start..i]);
                start = i + 1;
            }
        }

        pieces.Add(side[start..]);
        return new(ReactionSide.Merge([.. pieces.Select(p => Term(p.Trim(), text))]));
    }

    private static ReactionTerm Term(string piece, string text)
    {
        var at = 0;
        while (at < piece.Length && char.IsAsciiDigit(piece[at]))
        {
            at++;
        }

        var coefficient = 1;
        if (at > 0 && !int.TryParse(piece[..at], CultureInfo.InvariantCulture, out coefficient) || coefficient < 1)
        {
            throw new FormatException($"'{text}': '{piece}' has no valid coefficient.");
        }

        return new(coefficient, ChemicalFormula.Parse(piece[at..]));
    }

    /// <summary>Whether atoms of every element and the charge agree on both sides.</summary>
    public bool IsBalanced
    {
        get
        {
            var (matrix, _, _) = Conservation();
            var nu = Signed.ToArray();
            return Enumerable.Range(0, matrix.GetLength(0)).All(r =>
                Enumerable.Range(0, nu.Length).Aggregate(Rational.Zero, (s, c) => s + matrix[r, c] * Math.Abs(nu[c].Nu)).IsZero);
        }
    }

    // one row per element and one for the charge, one column per term; products count negatively
    private (Rational[,] Matrix, ImmutableArray<ChemicalFormula> Species, ImmutableArray<int> Elements) Conservation()
    {
        ImmutableArray<ChemicalFormula> species = [.. Reactants.Concat(Products).Select(t => t.Species)];
        ImmutableArray<int> elements = [.. species.SelectMany(s => s.Counts.Keys).Distinct().Order()];
        var matrix = new Rational[elements.Length + 1, species.Length];
        for (var c = 0; c < species.Length; c++)
        {
            var sign = c < Reactants.Length ? 1 : -1;
            for (var r = 0; r < elements.Length; r++)
            {
                matrix[r, c] = sign * species[c].Counts.GetValueOrDefault(elements[r]);
            }

            matrix[elements.Length, c] = sign * species[c].Charge;
        }

        return (matrix, species, elements);
    }

    // smallest whole numbers proportional to the vector
    private static BigInteger[] Whole(Rational[] v)
    {
        var lcm = v.Aggregate(BigInteger.One, (m, r) => m / BigInteger.GreatestCommonDivisor(m, r.Denominator) * r.Denominator);
        var whole = v.Select(r => r.Numerator * (lcm / r.Denominator)).ToArray();
        var gcd = whole.Aggregate(BigInteger.Zero, BigInteger.GreatestCommonDivisor);
        return gcd > 1 ? [.. whole.Select(n => n / gcd)] : whole;
    }

    internal static List<BigInteger[]> Solutions(Rational[,] matrix)
    {
        var a = new Expression[matrix.GetLength(0), matrix.GetLength(1)];
        for (var r = 0; r < a.GetLength(0); r++)
        {
            for (var c = 0; c < a.GetLength(1); c++)
            {
                a[r, c] = Expression.Constant(matrix[r, c]);
            }
        }

        return [.. LinearSystems.NullSpace(new Matrix(a)).Select(v =>
            Whole([.. Enumerable.Range(0, v.Dimension).Select(i => ((ConstantExpression)v[i].Tidy()).Value)]))];
    }

    // each species goes to the side its sign says, relative to the side it was written on
    private Reaction Rebuild(ImmutableArray<ChemicalFormula> species, BigInteger[] v)
    {
        var left = new List<ReactionTerm>();
        var right = new List<ReactionTerm>();
        for (var c = 0; c < v.Length; c++)
        {
            if (v[c].IsZero)
            {
                continue;
            }

            var onLeft = (c < Reactants.Length) == (v[c] > 0);
            (onLeft ? left : right).Add(new((int)BigInteger.Abs(v[c]), species[c]));
        }

        return new(new ReactionSide([.. left]), new ReactionSide([.. right]));
    }

    /// <summary>
    /// Balances exactly: the coefficients are the null space of the matrix of atom numbers and charges. Written
    /// coefficients are ignored.
    /// </summary>
    public Balancing Balance()
    {
        var (matrix, species, elements) = Conservation();
        Balancing Refuse(string reason) => new(BalanceStatus.Impossible, null, [], reason);

        foreach (var z in elements)
        {
            var left = Reactants.Any(t => t.Species.Counts.ContainsKey(z));
            if (!left || !Products.Any(t => t.Species.Counts.ContainsKey(z)))
            {
                return Refuse($"{Element.Of(z).Name} occurs only among the {(left ? "reactants" : "products")}.");
            }
        }

        if (species.Distinct().Count() != species.Length)
        {
            return Refuse("A species stands on both sides; cancel it first.");
        }

        var basis = Solutions(matrix);
        if (basis.Count == 0)
        {
            return Refuse("Only all coefficients zero conserves atoms and charge.");
        }

        if (basis.Count > 1)
        {
            // Balance splits a basis of the null space; a positive combination is not searched for
            return new(BalanceStatus.Several, null, [.. basis.Select(v => Rebuild(species, v.Sum(x => x.Sign) < 0 ? [.. v.Select(x => -x)] : v))],
                $"{basis.Count} independent reactions: the proportions between them are not determined.");
        }

        var solution = basis[0];
        if (solution.Sum(x => x.Sign) < 0)
        {
            solution = [.. solution.Select(x => -x)];
        }

        for (var c = 0; c < solution.Length; c++)
        {
            if (solution[c].Sign <= 0)
            {
                return Refuse(solution[c].IsZero
                    ? $"{species[c]} cannot take part: its coefficient is 0 in every balancing."
                    : $"Atoms and charge are conserved only with {species[c]} on the other side.");
            }
        }

        var balanced = Rebuild(species, solution);
        Steps.AddFormula("Null space of the atom and charge matrix", balanced.ToLatex(), "balancing");
        return new(BalanceStatus.Unique, balanced, [balanced], null);
    }

    /// <summary>The balanced reaction.</summary>
    /// <exception cref="InvalidOperationException">No unique balancing; the message says why.</exception>
    public Reaction Balanced() => Balance() is { Reaction: { } r } ? r : throw new InvalidOperationException($"{this}: {Balance().Reason}");

    /// <summary>For example <c>2 H2 + O2 -&gt; 2 H2O</c>.</summary>
    public override string ToString() => $"{new ReactionSide(Reactants)} -> {new ReactionSide(Products)}";

    /// <summary>LaTeX with a reaction arrow.</summary>
    public string ToLatex() => $@"{new ReactionSide(Reactants).ToLatex()} \longrightarrow {new ReactionSide(Products).ToLatex()}";

    /// <inheritdoc/>
    public bool Equals(Reaction? other) =>
        other is not null && Signed.Count() == other.Signed.Count() && Signed.All(s => other.Signed.Contains(s));

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Reaction r && Equals(r);

    /// <inheritdoc/>
    public override int GetHashCode() => Signed.Aggregate(0, (h, s) => h ^ s.GetHashCode());
}
