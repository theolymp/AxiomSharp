using AxiomSharp.Calculus;
using AxiomSharp.Dynamics;
using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Biology;

/// <summary>
/// A compartment of a population model: how many individuals, or which share of them, are in one state. In
/// <c>var s = Compartment.New();</c> the name is taken from the declared variable.
/// </summary>
public sealed class Compartment
{
    private Compartment(string? name, bool infected)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A compartment needs a name: declare it as var s = Compartment.New(); or pass the name.", nameof(name));
        }

        Name = name;
        IsInfected = infected;
        Size = Expression.Variable(name);
    }

    /// <summary>A compartment without infection, such as the susceptible or the removed.</summary>
    [CapturesName]
    public static Compartment New(string? name = null) => new(name, false);

    /// <summary>A compartment of individuals who carry the infection, exposed ones included.</summary>
    [CapturesName]
    public static Compartment Infected(string? name = null) => new(name, true);

    /// <summary>The name.</summary>
    public string Name { get; }

    /// <summary>True for a compartment that carries the infection.</summary>
    public bool IsInfected { get; }

    /// <summary>The number in the compartment as a variable.</summary>
    public VariableExpression Size { get; }

    /// <summary>A compartment stands for its size in rates, trajectories and fixed points.</summary>
    public static implicit operator VariableExpression(Compartment compartment)
    {
        ArgumentNullException.ThrowIfNull(compartment);
        return compartment.Size;
    }

    /// <summary>The product of two sizes, as in the mass action rate $\beta s i$.</summary>
    public static Expression operator *(Compartment left, Compartment right) => (Expression)left.Size * right.Size;

    /// <summary>The sum of two sizes.</summary>
    public static Expression operator +(Compartment left, Compartment right) => (Expression)left.Size + right.Size;

    /// <summary>The difference of two sizes.</summary>
    public static Expression operator -(Compartment left, Compartment right) => (Expression)left.Size - right.Size;

    /// <summary>The quotient of two sizes.</summary>
    public static Expression operator /(Compartment left, Compartment right) => (Expression)left.Size / right.Size;

    /// <inheritdoc/>
    public override string ToString() => Name;
}

/// <summary>What a <see cref="Flow"/> does.</summary>
public enum FlowKind
{
    /// <summary>Not set.</summary>
    Unknown,

    /// <summary>A new infection: the only flow that counts into the matrix of new infections.</summary>
    Infection,

    /// <summary>A change of state that is no new infection, such as recovery or the end of the latent period.</summary>
    Transfer,

    /// <summary>Individuals entering the population.</summary>
    Birth,

    /// <summary>Individuals leaving the population.</summary>
    Death,
}

/// <summary>
/// A flow of individuals between compartments. The rate is the total number per time that moves, not the rate per
/// individual: recovery is $\gamma i$, not $\gamma$.
/// </summary>
public sealed class Flow
{
    private Flow(FlowKind kind, Compartment? from, Compartment? to, Expression rate)
    {
        ArgumentNullException.ThrowIfNull(rate);
        if (from is not null && ReferenceEquals(from, to))
        {
            throw new ArgumentException($"A flow from {from} into itself changes nothing.", nameof(to));
        }

        Kind = kind;
        From = from;
        To = to;
        Rate = BiologyMath.NotNegative(rate, nameof(rate), "A rate of flow");
    }

    /// <summary>What the flow does.</summary>
    public FlowKind Kind { get; }

    /// <summary>Where the individuals come from; null for a birth.</summary>
    public Compartment? From { get; }

    /// <summary>Where they go; null for a death.</summary>
    public Compartment? To { get; }

    /// <summary>Individuals per time.</summary>
    public Expression Rate { get; }

    /// <summary>New infections, from a susceptible compartment into an infected one.</summary>
    /// <exception cref="ArgumentException">The target is not an infected compartment.</exception>
    public static Flow Infection(Compartment from, Compartment to, Expression rate)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        return to.IsInfected
            ? new(FlowKind.Infection, from, to, rate)
            : throw new ArgumentException($"New infections go into an infected compartment, {to} is not one: declare it with Compartment.Infected().", nameof(to));
    }

    /// <summary>A change of state that is no new infection.</summary>
    public static Flow Transfer(Compartment from, Compartment to, Expression rate)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        return new(FlowKind.Transfer, from, to, rate);
    }

    /// <summary>Individuals entering the compartment from outside.</summary>
    public static Flow Birth(Compartment to, Expression rate)
    {
        ArgumentNullException.ThrowIfNull(to);
        return new(FlowKind.Birth, null, to, rate);
    }

    /// <summary>Individuals leaving the population from the compartment.</summary>
    public static Flow Death(Compartment from, Expression rate)
    {
        ArgumentNullException.ThrowIfNull(from);
        return new(FlowKind.Death, from, null, rate);
    }

    /// <inheritdoc/>
    public override string ToString() => $"{From?.Name ?? "birth"} -> {To?.Name ?? "death"}: {Rate}";
}

/// <summary>
/// The basic reproduction number by the next-generation matrix. With $F$ the derivatives of the rates of new infections and
/// $V$ those of all other net outflows of the infected compartments, both at the disease-free state, $R_0$ is the spectral
/// radius of $K = F V^{-1}$. The matrix is split into the strongly connected blocks of its non-zero entries.
/// </summary>
public sealed class ReproductionNumber
{
    private readonly Expression? _value;

    internal ReproductionNumber(Matrix newInfections, Matrix transfers, Matrix next,
        ImmutableArray<Expression> blocks, Expression? value, ImmutableArray<Condition> conditions, ImmutableArray<Compartment> infected)
        => (NewInfections, Transfers, NextGeneration, Blocks, _value, Conditions, Infected) = (newInfections, transfers, next, blocks, value, conditions, infected);

    /// <summary>The matrix $F$, rows and columns in the order of <see cref="Infected"/>.</summary>
    public Matrix NewInfections { get; }

    /// <summary>The matrix $V$.</summary>
    public Matrix Transfers { get; }

    /// <summary>The next-generation matrix $K = F V^{-1}$.</summary>
    public Matrix NextGeneration { get; }

    /// <summary>The infected compartments in the order of the matrices.</summary>
    public ImmutableArray<Compartment> Infected { get; }

    /// <summary>The non-zero reproduction numbers of the blocks; more than one for strains that do not feed each other.</summary>
    public ImmutableArray<Expression> Blocks { get; }

    /// <summary>What the letters must satisfy for the formula to hold.</summary>
    public ImmutableArray<Condition> Conditions { get; }

    /// <summary>$R_0$.</summary>
    /// <exception cref="InvalidOperationException">Several blocks with letters: which is the largest depends on them.</exception>
    public Expression Value => _value ?? throw new InvalidOperationException(
        $"R0 is the largest of {string.Join(", ", Blocks)}; which one depends on the letters. Use Blocks.");

    /// <summary>
    /// The share of the population that must be immune to stop the spread, $1 - 1/R_0$, and $0$ if $R_0 \le 1$. With letters
    /// the formula holds for $R_0 > 1$, listed in <see cref="HerdImmunityCondition"/>.
    /// </summary>
    public Expression HerdImmunityThreshold => BiologyMath.Sign(Value - 1) is -1 or 0 ? 0 : BiologyMath.Normal(1 - 1 / Value);

    /// <summary>The condition $R_0 > 1$ under which <see cref="HerdImmunityThreshold"/> is $1 - 1/R_0$.</summary>
    public Condition HerdImmunityCondition => Value > 1;

    /// <inheritdoc/>
    public override string ToString() => $"R0 = {_value?.ToString() ?? $"max({string.Join(", ", Blocks)})"}";
}

/// <summary>
/// A population model of compartments with flows between them. The equations are a <see cref="DynamicalSystem"/>, which
/// gives fixed points, their stability and compiled trajectories.
/// </summary>
public class CompartmentModel
{
    private readonly ImmutableArray<(Compartment Compartment, Expression Value)> _diseaseFree;

    /// <summary>The model with these flows; its compartments are those named by a flow.</summary>
    public CompartmentModel(params ReadOnlySpan<Flow> flows)
        : this(flows, [])
    {
    }

    private protected CompartmentModel(ReadOnlySpan<Flow> flows, ImmutableArray<(Compartment, Expression)> diseaseFree, params Compartment[] order)
    {
        if (flows.IsEmpty)
        {
            throw new ArgumentException("A compartment model needs at least one flow.", nameof(flows));
        }

        var compartments = new List<Compartment>(order);
        foreach (var flow in flows)
        {
            ArgumentNullException.ThrowIfNull(flow, nameof(flows));
            foreach (var c in new[] { flow.From, flow.To })
            {
                if (c is not null && !compartments.Contains(c))
                {
                    compartments.Add(c);
                }
            }
        }

        if (compartments.GroupBy(c => c.Name).FirstOrDefault(g => g.Count() > 1) is { } twice)
        {
            throw new ArgumentException($"Two compartments are named {twice.Key}.", nameof(flows));
        }

        Compartments = [.. compartments];
        Flows = [.. flows];
        _diseaseFree = diseaseFree;
        Equations = new DynamicalSystem([.. Compartments.Select(c => (c.Size, Net(c, _ => true)))]);
    }

    /// <summary>The compartments.</summary>
    public ImmutableArray<Compartment> Compartments { get; }

    /// <summary>The flows.</summary>
    public ImmutableArray<Flow> Flows { get; }

    /// <summary>The differential equations, states in the order of <see cref="Compartments"/>.</summary>
    public DynamicalSystem Equations { get; }

    // inflow minus outflow of the flows that pass the filter
    private Expression Net(Compartment c, Func<Flow, bool> filter)
    {
        Expression sum = 0;
        foreach (var flow in Flows.Where(filter))
        {
            if (ReferenceEquals(flow.To, c))
            {
                sum += flow.Rate;
            }

            if (ReferenceEquals(flow.From, c))
            {
                sum -= flow.Rate;
            }
        }

        return BiologyMath.Normal(sum);
    }

    /// <summary>
    /// The basic reproduction number at a disease-free state, in which every infected compartment is empty. Sizes that the
    /// equations do not fix must be given, such as the number of susceptibles; ready-made models know theirs.
    /// </summary>
    /// <param name="diseaseFree">Sizes of compartments without infection.</param>
    /// <exception cref="ArgumentException">A size is missing, the state is not disease-free, or $V$ is singular.</exception>
    public ReproductionNumber Reproduction(params ReadOnlySpan<(Compartment Compartment, Expression Size)> diseaseFree)
    {
        var infected = Compartments.Where(c => c.IsInfected).ToImmutableArray();
        if (infected.IsEmpty)
        {
            throw new InvalidOperationException("The model has no infected compartment.");
        }

        var state = DiseaseFree(diseaseFree);
        Expression AtState(Expression e)
        {
            foreach (var (c, value) in state)
            {
                e = e.Substitute(c.Size, value);
            }

            return BiologyMath.Normal(e);
        }

        foreach (var c in Compartments)
        {
            var rest = AtState(Net(c, _ => true));
            if (!BiologyMath.IsZero(rest))
            {
                throw new ArgumentException($"The given state is not disease-free: {c} changes with rate {rest}.", nameof(diseaseFree));
            }
        }

        var n = infected.Length;
        var f = new Expression[n, n];
        var v = new Expression[n, n];
        using (Steps.Suppress())
        {
            for (var j = 0; j < n; j++)
            {
                var gains = Flows.Where(x => x.Kind == FlowKind.Infection && ReferenceEquals(x.To, infected[j])).Aggregate((Expression)0, (s, x) => s + x.Rate);
                var others = -Net(infected[j], x => !(x.Kind == FlowKind.Infection && ReferenceEquals(x.To, infected[j])));
                for (var k = 0; k < n; k++)
                {
                    f[j, k] = AtState(gains.Differentiate(infected[k].Size));
                    v[j, k] = AtState(others.Differentiate(infected[k].Size));
                    if (BiologyMath.Sign(f[j, k]) == -1)
                    {
                        throw new ArgumentException($"More {infected[k]} give fewer new infections of {infected[j]}: no next-generation matrix.");
                    }
                }
            }
        }

        var determinant = BiologyMath.Normal(new Matrix(v).Determinant);
        if (BiologyMath.IsZero(determinant))
        {
            throw new ArgumentException("V is singular: an infected compartment has no way out, so no one leaves the infection.");
        }

        var inverse = new Matrix(v).Inverse;
        var next = new Expression[n, n];
        for (var j = 0; j < n; j++)
        {
            for (var k = 0; k < n; k++)
            {
                Expression sum = 0;
                for (var l = 0; l < n; l++)
                {
                    sum += f[j, l] * inverse[l, k];
                }

                next[j, k] = BiologyMath.Normal(sum);
            }
        }

        var blocks = Radii(next);
        var value = blocks.Length switch
        {
            0 => (Expression)0,
            1 => blocks[0],
            _ => Largest(blocks),
        };
        ImmutableArray<Condition> conditions = determinant.GetVariables().Count == 0 ? [] : [determinant.NotEqualTo(0)];
        var result = new ReproductionNumber(new(f), new(v), new(next), blocks, value, conditions, infected);
        if (value is not null)
        {
            Steps.Add("spectral radius of the next-generation matrix F V^-1", value, "next-generation matrix");
        }

        return result;
    }

    private List<(Compartment, Expression)> DiseaseFree(ReadOnlySpan<(Compartment Compartment, Expression Size)> given)
    {
        var state = new List<(Compartment, Expression)>();
        foreach (var (c, size) in given)
        {
            ArgumentNullException.ThrowIfNull(c, nameof(given));
            if (!Compartments.Contains(c))
            {
                throw new ArgumentException($"{c} is no compartment of the model.", nameof(given));
            }

            if (c.IsInfected)
            {
                throw new ArgumentException($"{c} is infected: in the disease-free state it is empty.", nameof(given));
            }

            state.Add((c, BiologyMath.NotNegative(size, nameof(given), $"The size of {c}")));
        }

        foreach (var (c, size) in _diseaseFree)
        {
            if (state.All(s => !ReferenceEquals(s.Item1, c)))
            {
                state.Add((c, size));
            }
        }

        state.AddRange(Compartments.Where(c => c.IsInfected).Select(c => (c, (Expression)0)));
        var missing = Compartments.Where(c => state.All(s => !ReferenceEquals(s.Item1, c))).ToList();
        if (missing.Count > 0)
        {
            Solve(state, missing);
        }

        return state;
    }

    // the sizes that the equations fix: linear in the missing compartments with a regular matrix
    private void Solve(List<(Compartment, Expression)> state, List<Compartment> missing)
    {
        var n = missing.Count;
        var a = new Expression[n, n];
        var b = new Expression[n];
        for (var j = 0; j < n; j++)
        {
            var rate = Net(missing[j], _ => true);
            foreach (var (c, value) in state)
            {
                rate = rate.Substitute(c.Size, value);
            }

            var constant = rate;
            using (Steps.Suppress())
            {
                for (var k = 0; k < n; k++)
                {
                    a[j, k] = BiologyMath.Normal(rate.Differentiate(missing[k].Size));
                    constant = constant.Substitute(missing[k].Size, 0);
                }
            }

            if (Enumerable.Range(0, n).Any(k => missing.Any(m => a[j, k].GetSymbols().Contains(m.Size.Symbol))))
            {
                throw Missing(missing);
            }

            b[j] = BiologyMath.Normal(-constant);
        }

        if (BiologyMath.IsZero(new Matrix(a).Determinant))
        {
            throw Missing(missing);
        }

        var inverse = new Matrix(a).Inverse;
        for (var k = 0; k < n; k++)
        {
            Expression sum = 0;
            for (var j = 0; j < n; j++)
            {
                sum += inverse[k, j] * b[j];
            }

            state.Add((missing[k], BiologyMath.Normal(sum)));
        }

        static ArgumentException Missing(List<Compartment> missing) => new(
            $"The equations do not fix the disease-free sizes of {string.Join(", ", missing)}: give them, Reproduction(({missing[0]}, n)).");
    }

    // the spectral radius of each strongly connected block of the non-negative matrix k, zeros left out
    private static ImmutableArray<Expression> Radii(Expression[,] k)
    {
        var n = k.GetLength(0);
        var reach = new bool[n, n];
        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < n; j++)
            {
                reach[i, j] = i == j || !BiologyMath.IsZero(k[i, j]);
            }
        }

        for (var m = 0; m < n; m++)
        {
            for (var i = 0; i < n; i++)
            {
                for (var j = 0; j < n; j++)
                {
                    reach[i, j] |= reach[i, m] && reach[m, j];
                }
            }
        }

        var blocks = new List<Expression>();
        var seen = new bool[n];
        for (var i = 0; i < n; i++)
        {
            if (seen[i])
            {
                continue;
            }

            var block = Enumerable.Range(0, n).Where(j => reach[i, j] && reach[j, i]).ToList();
            block.ForEach(j => seen[j] = true);
            var radius = Radius(k, block);
            if (!BiologyMath.IsZero(radius) && blocks.All(b => !BiologyMath.IsZero(b - radius)))
            {
                blocks.Add(radius);
            }
        }

        return [.. blocks];
    }

    private static Expression Radius(Expression[,] k, List<int> block)
    {
        var trace = BiologyMath.Normal(block.Aggregate((Expression)0, (s, i) => s + k[i, i]));
        var rankOne = block.All(a => block.All(b => block.All(c => block.All(d => BiologyMath.IsZero(k[a, c] * k[b, d] - k[a, d] * k[b, c])))));
        if (block.Count == 1 || rankOne)
        {
            return trace;
        }

        if (block.Count == 2)
        {
            // the larger root: the Perron root of a non-negative matrix is its largest eigenvalue
            var determinant = BiologyMath.Normal(k[block[0], block[0]] * k[block[1], block[1]] - k[block[0], block[1]] * k[block[1], block[0]]);
            return ((trace + Expression.Sqrt(BiologyMath.Normal(trace * trace - 4 * determinant))) / 2).Simplify();
        }

        throw new NotSupportedException($"A block of {block.Count} infected compartments that feed each other, with new infections of rank above 1, has no closed form here.");
    }

    private static Expression? Largest(ImmutableArray<Expression> blocks)
    {
        var best = blocks[0];
        foreach (var other in blocks.Skip(1))
        {
            switch (BiologyMath.Sign(other - best))
            {
                case 1:
                    best = other;
                    break;
                case null:
                    return null;
            }
        }

        return best;
    }

    /// <inheritdoc/>
    public override string ToString() => string.Join("; ", Flows);
}
