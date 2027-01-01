using AxiomSharp.Core.Expressions;
using AxiomSharp.LinearAlgebra;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Biology;

/// <summary>
/// A model of the substitution of one base by another as a Markov process with equal base frequencies: Jukes and Cantor (one
/// rate) or Kimura (transitions and transversions). The probabilities $P(t) = e^{Qt}$ are exact, with letters.
/// </summary>
public sealed class SubstitutionModel
{
    private SubstitutionModel(Expression transition, Expression transversion)
        => (TransitionRate, TransversionRate) = (transition, transversion);

    /// <summary>Every substitution at the same rate $\alpha$.</summary>
    /// <param name="rate">$\alpha$ in 1/s: the rate from a base to one particular other base.</param>
    public static SubstitutionModel JukesCantor(Si<Frequency> rate)
    {
        var a = BiologyMath.Positive(rate.Value, nameof(rate), "The substitution rate");
        return new(a, a);
    }

    /// <summary>A rate $\alpha$ for the transition (A and G, C and T) and $\beta$ for each of the two transversions.</summary>
    public static SubstitutionModel Kimura(Si<Frequency> transition, Si<Frequency> transversion)
        => new(BiologyMath.Positive(transition.Value, nameof(transition), "The transition rate"),
            BiologyMath.Positive(transversion.Value, nameof(transversion), "The transversion rate"));

    /// <summary>$\alpha$ in 1/s.</summary>
    public Expression TransitionRate { get; }

    /// <summary>$\beta$ in 1/s.</summary>
    public Expression TransversionRate { get; }

    /// <summary>$Q$ in the order A, C, G, T; every row sums to 0.</summary>
    public Matrix RateMatrix => Table((from, to) => from == to
        ? BiologyMath.Normal(-(TransitionRate + 2 * TransversionRate))
        : IsTransition(from, to) ? TransitionRate : TransversionRate);

    /// <summary>The probability that a site with one base shows another after a time.</summary>
    public Expression Probability(DnaBase from, DnaBase to, Si<Duration> time)
    {
        Known(from, nameof(from));
        Known(to, nameof(to));
        var t = BiologyMath.NotNegative(time.Value, nameof(time), "The time");
        var same = BiologyMath.IsZero(TransitionRate - TransversionRate);
        var slow = Expression.Exp(BiologyMath.Normal(-4 * TransversionRate * t));
        var fast = same ? slow : Expression.Exp(BiologyMath.Normal(-2 * (TransitionRate + TransversionRate) * t));
        var quarter = (Expression)new Rational(1, 4);
        if (from == to)
        {
            return same ? quarter + new Rational(3, 4) * slow : quarter + quarter * slow + fast / 2;
        }

        return same || !IsTransition(from, to) ? quarter - quarter * slow : quarter + quarter * slow - fast / 2;
    }

    /// <summary>$P(t) = e^{Qt}$ in the order A, C, G, T.</summary>
    public Matrix TransitionMatrix(Si<Duration> time) => Table((from, to) => Probability(from, to, time));

    /// <summary>The expected number of substitutions per site after a time, $(\alpha + 2\beta)t$.</summary>
    public Expression SubstitutionsPerSite(Si<Duration> time)
        => BiologyMath.Normal((TransitionRate + 2 * TransversionRate) * BiologyMath.NotNegative(time.Value, nameof(time), "The time"));

    /// <summary>The distance in substitutions per site from the share of differing sites, $-\tfrac34\ln(1 - \tfrac43 p)$.</summary>
    public static EvolutionaryDistance JukesCantorDistance(Rational differences)
    {
        Share(differences, nameof(differences));
        var rest = 1 - new Rational(4, 3) * differences;
        return rest <= Rational.Zero
            ? EvolutionaryDistance.Saturated
            : new(rest == Rational.One ? 0 : new Rational(-3, 4) * Fn.Ln(rest));
    }

    /// <summary>The Jukes-Cantor distance of two aligned sequences.</summary>
    public static EvolutionaryDistance JukesCantorDistance(Dna first, Dna second)
    {
        var (p, q) = Differences(first, second);
        return JukesCantorDistance(p + q);
    }

    /// <summary>The share of differing sites that a Jukes-Cantor distance predicts, $\tfrac34(1 - e^{-4d/3})$.</summary>
    public static Expression JukesCantorDifferences(Expression distance)
    {
        var d = BiologyMath.NotNegative(distance, nameof(distance), "The distance");
        return BiologyMath.IsZero(d) ? 0 : new Rational(3, 4) * (1 - Expression.Exp(BiologyMath.Normal(new Rational(-4, 3) * d)));
    }

    /// <summary>
    /// Kimura's distance from the shares $P$ of transitions and $Q$ of transversions,
    /// $-\tfrac12\ln(1 - 2P - Q) - \tfrac14\ln(1 - 2Q)$.
    /// </summary>
    public static EvolutionaryDistance KimuraDistance(Rational transitions, Rational transversions)
    {
        Share(transitions, nameof(transitions));
        Share(transversions, nameof(transversions));
        Share(transitions + transversions, nameof(transversions));
        var a = 1 - 2 * transitions - transversions;
        var b = 1 - 2 * transversions;
        if (a <= Rational.Zero || b <= Rational.Zero)
        {
            return EvolutionaryDistance.Saturated;
        }

        Expression first = a == Rational.One ? 0 : new Rational(-1, 2) * Fn.Ln(a);
        Expression second = b == Rational.One ? 0 : new Rational(-1, 4) * Fn.Ln(b);
        return new((first + second).Simplify());
    }

    /// <summary>Kimura's distance of two aligned sequences.</summary>
    public static EvolutionaryDistance KimuraDistance(Dna first, Dna second)
    {
        var (p, q) = Differences(first, second);
        return KimuraDistance(p, q);
    }

    // the shares of sites with a transition and with a transversion
    private static (Rational Transitions, Rational Transversions) Differences(Dna first, Dna second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        if (first.Count != second.Count || first.Count == 0)
        {
            throw new ArgumentException($"The sequences have {first.Count} and {second.Count} bases: align them first.", nameof(second));
        }

        var (p, q) = (0, 0);
        for (var i = 0; i < first.Count; i++)
        {
            if (first[i] != second[i])
            {
                _ = IsTransition(first[i], second[i]) ? p++ : q++;
            }
        }

        return (new Rational(p, first.Count), new Rational(q, first.Count));
    }

    private static bool IsTransition(DnaBase a, DnaBase b)
        => (a, b) is (DnaBase.A, DnaBase.G) or (DnaBase.G, DnaBase.A) or (DnaBase.C, DnaBase.T) or (DnaBase.T, DnaBase.C);

    private static void Known(DnaBase value, string name)
    {
        if (!Enum.IsDefined(value))
        {
            throw new ArgumentOutOfRangeException(name, "No such base.");
        }
    }

    private static void Share(Rational value, string name)
    {
        if (value < Rational.Zero || value > Rational.One)
        {
            throw new ArgumentOutOfRangeException(name, $"A share of sites lies between 0 and 1, not {value}.");
        }
    }

    private static Matrix Table(Func<DnaBase, DnaBase, Expression> entry)
    {
        var values = new Expression[4, 4];
        for (var i = 0; i < 4; i++)
        {
            for (var j = 0; j < 4; j++)
            {
                values[i, j] = entry((DnaBase)i, (DnaBase)j);
            }
        }

        return new Matrix(values);
    }
}

/// <summary>Whether a distance exists.</summary>
public enum DistanceStatus
{
    /// <summary>Not set.</summary>
    Unknown = 0,

    /// <summary>There is a distance.</summary>
    Finite,

    /// <summary>The sequences differ as much as unrelated ones or more: no number of substitutions explains it.</summary>
    Saturated,
}

/// <summary>A distance in substitutions per site, or the answer that the sequences are saturated.</summary>
public sealed class EvolutionaryDistance
{
    private readonly Expression? _value;

    internal EvolutionaryDistance(Expression value) => (Status, _value) = (DistanceStatus.Finite, value);

    private EvolutionaryDistance() => Status = DistanceStatus.Saturated;

    internal static EvolutionaryDistance Saturated { get; } = new();

    /// <summary>Whether there is a distance.</summary>
    public DistanceStatus Status { get; }

    /// <summary>The exact distance.</summary>
    /// <exception cref="InvalidOperationException">The status is <see cref="DistanceStatus.Saturated"/>.</exception>
    public Expression Value => _value
        ?? throw new InvalidOperationException("The sequences are saturated: there is no finite distance. Ask Status first.");

    /// <summary>The distance with an error below $10^{-\mathrm{digits}}$, for a <see cref="DistanceMatrix"/>.</summary>
    public Rational Approximate(int digits = RationalMath.DefaultDigits) => BiologyMath.Approximate(Value, digits);

    /// <inheritdoc/>
    public override string ToString() => _value?.ToString() ?? "saturated";
}
