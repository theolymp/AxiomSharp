using AxiomSharp.Units.Quantities;
using Dim = AxiomSharp.Units.Core.Dimensions;

namespace AxiomSharp.Biology;

/// <summary>The kind of <see cref="Si{TKind}"/> for a reaction velocity, in mol/(m³·s).</summary>
public sealed class ReactionVelocity : ISiKind
{
    private ReactionVelocity() { }

    static Dim ISiKind.Dimensions
        => Dim.AmountOfSubstanceDimension
           / (Dim.LengthDimension * Dim.LengthDimension * Dim.LengthDimension * Dim.TimeDimension);

    static string ISiKind.Name => "reaction velocity";

    static string ISiKind.Symbol => "mol/(m^3·s)";
}

/// <summary>One form of an enzyme: free, with a ligand bound, and so on.</summary>
public sealed class EnzymeState
{
    private EnzymeState(string? name)
    {
        BiologyMath.Named(name, "an enzyme state");
        Name = name;
    }

    /// <summary>A state named after the variable that receives it.</summary>
    [CapturesName]
    public static EnzymeState New(string? name = null) => new(name);

    /// <summary>The name, for messages and printing.</summary>
    public string Name { get; }

    /// <inheritdoc/>
    public override string ToString() => Name;
}

/// <summary>What a <see cref="Ligand"/> is to the enzyme.</summary>
public enum LigandRole
{
    /// <summary>Not set.</summary>
    Unknown = 0,

    /// <summary>Turned into product.</summary>
    Substrate,

    /// <summary>Binds without being turned over.</summary>
    Inhibitor,

    /// <summary>Released by a step.</summary>
    Product,
}

/// <summary>A molecule that binds to or leaves an enzyme, at a fixed concentration.</summary>
public sealed class Ligand
{
    private Ligand(LigandRole role, Si<Concentration> concentration, string? name)
    {
        BiologyMath.Named(name, "a ligand");
        Name = name;
        Role = role;
        Concentration = BiologyMath.NotNegative(concentration.Value, nameof(concentration), $"The concentration of {name}");
    }

    /// <summary>A substrate. The concentration is a quantity, a letter or a number in mol/m³.</summary>
    [CapturesName]
    public static Ligand Substrate(Si<Concentration> concentration, string? name = null) => new(LigandRole.Substrate, concentration, name);

    /// <summary>An inhibitor, concentration as for <see cref="Substrate"/>.</summary>
    [CapturesName]
    public static Ligand Inhibitor(Si<Concentration> concentration, string? name = null) => new(LigandRole.Inhibitor, concentration, name);

    /// <summary>A product, by default absent: the initial velocity.</summary>
    [CapturesName]
    public static Ligand Product(Si<Concentration>? concentration = null, string? name = null)
        => new(LigandRole.Product, concentration ?? 0, name);

    /// <summary>The name.</summary>
    public string Name { get; }

    /// <summary>The role.</summary>
    public LigandRole Role { get; }

    /// <summary>The concentration in mol/m³.</summary>
    public Expression Concentration { get; }

    /// <inheritdoc/>
    public override string ToString() => Name;
}

/// <summary>
/// An irreversible arrow between two enzyme states: either a binding, second order with the rate constant times the
/// concentration of the ligand, or a first-order step. A reversible step is two arrows.
/// </summary>
public sealed class EnzymeStep
{
    private EnzymeStep(EnzymeState from, EnzymeState to, Ligand? bound, Expression constant, Ligand? released)
    {
        From = from;
        To = to;
        Bound = bound;
        Constant = constant;
        Released = released;
    }

    /// <summary>$E + L \to EL$ with the association rate constant $k$.</summary>
    public static EnzymeStep Binding(EnzymeState from, EnzymeState to, Ligand ligand, Si<AssociationRate> constant)
    {
        ArgumentNullException.ThrowIfNull(ligand);
        Ends(from, to);
        return new(from, to, ligand, BiologyMath.NotNegative(constant.Value, nameof(constant), $"The constant of {from} -> {to}"), null);
    }

    /// <summary>A first-order step: release, catalysis or a change of shape.</summary>
    public static EnzymeStep Step(EnzymeState from, EnzymeState to, Si<Frequency> constant)
    {
        Ends(from, to);
        return new(from, to, null, BiologyMath.NotNegative(constant.Value, nameof(constant), $"The constant of {from} -> {to}"), null);
    }

    /// <summary>The same first-order step, releasing one molecule of the product.</summary>
    public EnzymeStep Releasing(Ligand product)
    {
        ArgumentNullException.ThrowIfNull(product);
        return Bound is not null
            ? throw new InvalidOperationException($"{this} is a binding: only a first-order step releases {product}.")
            : product.Role != LigandRole.Product
                ? throw new ArgumentException($"{product} is no product.", nameof(product))
                : new(From, To, null, Constant, product);
    }

    /// <summary>Where the arrow starts.</summary>
    public EnzymeState From { get; }

    /// <summary>Where it ends.</summary>
    public EnzymeState To { get; }

    /// <summary>The ligand taken up, or <c>null</c>.</summary>
    public Ligand? Bound { get; }

    /// <summary>The rate constant in SI units: m³/(mol·s) for a binding, 1/s otherwise.</summary>
    public Expression Constant { get; }

    /// <summary>The product set free, or <c>null</c>.</summary>
    public Ligand? Released { get; }

    // the first-order rate: the constant, times the concentration for a binding
    internal Expression Weight => Bound is null ? Constant : Constant * Bound.Concentration;

    /// <inheritdoc/>
    public override string ToString()
        => $"{From}{(Bound is null ? "" : " + " + Bound)} -> {To}{(Released is null ? "" : " + " + Released)}";

    private static void Ends(EnzymeState from, EnzymeState to)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        if (ReferenceEquals(from, to))
        {
            throw new ArgumentException($"A step leads from {from} to another state.", nameof(to));
        }
    }
}

/// <summary>
/// A mechanism: the graph of enzyme states with their rate constants. The steady state follows from the method of King and
/// Altman, the matrix-tree theorem: the share of state $i$ is $D_i/\sum_j D_j$, where $D_i$ is the sum over all spanning trees
/// directed towards $i$ of the product of their first-order rates.
/// </summary>
public sealed class EnzymeMechanism
{
    private const int MaxStates = 12;
    private const long MaxChoices = 200_000;

    /// <summary>The mechanism of the given steps.</summary>
    public EnzymeMechanism(params ReadOnlySpan<EnzymeStep> steps)
    {
        if (steps.IsEmpty)
        {
            throw new ArgumentException("A mechanism has at least one step.", nameof(steps));
        }

        var list = new List<EnzymeStep>();
        var states = new List<EnzymeState>();
        foreach (var step in steps)
        {
            ArgumentNullException.ThrowIfNull(step, nameof(steps));
            list.Add(step);
            foreach (var state in (EnzymeState[])[step.From, step.To])
            {
                if (!states.Contains(state))
                {
                    states.Add(state);
                }
            }
        }

        if (states.Count > MaxStates)
        {
            throw new NotSupportedException($"{states.Count} states: at most {MaxStates}.");
        }

        Steps = [.. list];
        States = [.. states];
    }

    /// <summary>The steps.</summary>
    public ImmutableArray<EnzymeStep> Steps { get; }

    /// <summary>The states, in order of appearance.</summary>
    public ImmutableArray<EnzymeState> States { get; }

    /// <summary>The steady state for a total enzyme concentration, exact, with letters.</summary>
    /// <param name="enzyme">The total concentration, a quantity, a letter or a number in mol/m³.</param>
    /// <exception cref="InvalidOperationException">The steady state is not unique, for example with two dead ends.</exception>
    public EnzymeSteadyState SteadyState(Si<Concentration> enzyme)
    {
        var total = BiologyMath.NotNegative(enzyme.Value, nameof(enzyme), "The enzyme concentration");
        var n = States.Length;
        var weight = new Expression?[n, n];
        foreach (var step in Steps)
        {
            var w = step.Weight;
            if (BiologyMath.IsZero(w))
            {
                continue;
            }

            var (a, b) = (States.IndexOf(step.From), States.IndexOf(step.To));
            weight[a, b] = weight[a, b] is { } sum ? sum + w : w;
        }

        var exits = Enumerable.Range(0, n).Select(a => Enumerable.Range(0, n).Where(b => weight[a, b] is not null).ToArray()).ToArray();
        var choices = exits.Aggregate(1L, (p, e) => Math.Min(MaxChoices + 1, p * Math.Max(1, e.Length)));
        if (choices > MaxChoices)
        {
            throw new NotSupportedException($"The mechanism has too many spanning trees (more than {MaxChoices} choices).");
        }

        var trees = new Expression[n];
        var count = 0;
        using (AxiomSharp.Core.Expressions.Steps.Suppress())
        {
            for (var root = 0; root < n; root++)
            {
                Expression sum = 0;
                foreach (var parent in Trees(exits, root))
                {
                    Expression product = 1;
                    for (var a = 0; a < n; a++)
                    {
                        if (a != root)
                        {
                            product *= weight[a, parent[a]]!;
                        }
                    }

                    sum += product;
                    count++;
                }

                trees[root] = BiologyMath.Normal(sum);
            }
        }

        var denominator = BiologyMath.Normal(trees.Aggregate((Expression)0, (s, d) => s + d));
        if (BiologyMath.IsZero(denominator))
        {
            throw new InvalidOperationException(
                "The steady state is not unique: no state can be reached from all others (two dead ends, or a missing or zero way back).");
        }

        AxiomSharp.Core.Expressions.Steps.Add("King-Altman: sum over the spanning trees towards every state", denominator, "matrix-tree theorem");
        return new EnzymeSteadyState(this, total, [.. trees], denominator, count);
    }

    // every spanning tree towards root, as the successor of each other state
    private static IEnumerable<int[]> Trees(int[][] exits, int root)
    {
        var n = exits.Length;
        var parent = new int[n];
        Array.Fill(parent, -1);
        return Extend(0);

        IEnumerable<int[]> Extend(int a)
        {
            if (a == n)
            {
                yield return parent;
                yield break;
            }

            if (a == root)
            {
                foreach (var tree in Extend(a + 1))
                {
                    yield return tree;
                }

                yield break;
            }

            foreach (var b in exits[a])
            {
                // a cycle arises if the successors chosen so far lead from b back to a
                var c = b;
                while (c != a && parent[c] >= 0)
                {
                    c = parent[c];
                }

                if (c == a)
                {
                    continue;
                }

                parent[a] = b;
                foreach (var tree in Extend(a + 1))
                {
                    yield return tree;
                }

                parent[a] = -1;
            }
        }
    }
}

/// <summary>The steady state of a mechanism.</summary>
public sealed class EnzymeSteadyState
{
    private readonly ImmutableArray<Expression> _trees;

    internal EnzymeSteadyState(EnzymeMechanism mechanism, Expression enzyme, ImmutableArray<Expression> trees, Expression denominator, int count)
    {
        Mechanism = mechanism;
        Enzyme = enzyme;
        _trees = trees;
        Denominator = denominator;
        TreeCount = count;
    }

    /// <summary>The mechanism.</summary>
    public EnzymeMechanism Mechanism { get; }

    /// <summary>The total enzyme concentration in mol/m³.</summary>
    public Expression Enzyme { get; }

    /// <summary>$\sum_j D_j$.</summary>
    public Expression Denominator { get; }

    /// <summary>The number of spanning trees summed.</summary>
    public int TreeCount { get; }

    /// <summary>The share of the enzyme in a state, $D_i/\sum_j D_j$.</summary>
    public Expression Share(EnzymeState state) => BiologyMath.Normal(Trees(state) / Denominator);

    /// <summary>The concentration of a state.</summary>
    public SiResult<Concentration> ConcentrationOf(EnzymeState state) => new(BiologyMath.Normal(Enzyme * Trees(state) / Denominator));

    /// <summary>The sum $D_i$ over the trees towards a state.</summary>
    public Expression Trees(EnzymeState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var i = Mechanism.States.IndexOf(state);
        return i < 0 ? throw new ArgumentException($"{state} is no state of the mechanism.", nameof(state)) : _trees[i];
    }

    /// <summary>The net velocity of formation of a product: the flux through the steps releasing it, less the flux binding it.</summary>
    public SiResult<ReactionVelocity> Velocity(Ligand product)
    {
        ArgumentNullException.ThrowIfNull(product);
        if (!Mechanism.Steps.Any(s => ReferenceEquals(s.Released, product)))
        {
            throw new ArgumentException($"No step of the mechanism releases {product}.", nameof(product));
        }

        return Flux(s => ReferenceEquals(s.Released, product) ? 1 : ReferenceEquals(s.Bound, product) ? -1 : 0);
    }

    /// <summary>The velocity of the only product.</summary>
    public SiResult<ReactionVelocity> Velocity()
    {
        var products = Mechanism.Steps.Select(s => s.Released).OfType<Ligand>().Distinct().ToList();
        return products.Count == 1
            ? Velocity(products[0])
            : throw new InvalidOperationException(products.Count == 0
                ? "No step releases a product: mark it with Releasing(p)."
                : "There are several products: name one, Velocity(p).");
    }

    private SiResult<ReactionVelocity> Flux(Func<EnzymeStep, int> sign)
    {
        Expression sum = 0;
        foreach (var step in Mechanism.Steps)
        {
            var s = sign(step);
            if (s != 0)
            {
                sum += s * step.Weight * Trees(step.From);
            }
        }

        var value = BiologyMath.Normal(Enzyme * sum / Denominator);
        AxiomSharp.Core.Expressions.Steps.Add("steady-state velocity", value, "King-Altman");
        return new(value);
    }
}

/// <summary>How an inhibitor acts.</summary>
public enum InhibitionKind
{
    /// <summary>Not set.</summary>
    Unknown = 0,

    /// <summary>No inhibitor.</summary>
    None,

    /// <summary>Binds the free enzyme only.</summary>
    Competitive,

    /// <summary>Binds the enzyme-substrate complex only.</summary>
    Uncompetitive,

    /// <summary>Binds both.</summary>
    Mixed,
}

/// <summary>
/// The rate law of one substrate and at most one inhibitor,
/// $v = \dfrac{V s}{K_m (1 + i/K_{ic}) + s (1 + i/K_{iu})}$, solvable for every quantity, and the course of the substrate in
/// time with Lambert's $W$. Concentrations are quantities or numbers in mol/m³, times in s, velocities in mol/(m³·s).
/// </summary>
public sealed class MichaelisMentenLaw
{
    /// <summary>The law with its constants.</summary>
    /// <param name="maximum">$V$, the limiting velocity.</param>
    /// <param name="michaelis">$K_m$.</param>
    /// <param name="competitive">$K_{ic}$, for binding to the free enzyme.</param>
    /// <param name="uncompetitive">$K_{iu}$, for binding to the complex.</param>
    public MichaelisMentenLaw(Si<ReactionVelocity> maximum, Si<Concentration> michaelis,
        Si<Concentration>? competitive = null, Si<Concentration>? uncompetitive = null)
    {
        Maximum = BiologyMath.Positive(maximum.Value, nameof(maximum), "The limiting velocity");
        Michaelis = BiologyMath.Positive(michaelis.Value, nameof(michaelis), "The Michaelis constant");
        Competitive = competitive is { } c ? BiologyMath.Positive(c.Value, nameof(competitive), "The competitive constant") : null;
        Uncompetitive = uncompetitive is { } u ? BiologyMath.Positive(u.Value, nameof(uncompetitive), "The uncompetitive constant") : null;
    }

    /// <summary>$V$ in mol/(m³·s).</summary>
    public Expression Maximum { get; }

    /// <summary>$K_m$ in mol/m³.</summary>
    public Expression Michaelis { get; }

    /// <summary>$K_{ic}$ in mol/m³, or <c>null</c>.</summary>
    public Expression? Competitive { get; }

    /// <summary>$K_{iu}$ in mol/m³, or <c>null</c>.</summary>
    public Expression? Uncompetitive { get; }

    /// <summary>The kind of inhibition that the constants describe.</summary>
    public InhibitionKind Kind => (Competitive, Uncompetitive) switch
    {
        (null, null) => InhibitionKind.None,
        (not null, null) => InhibitionKind.Competitive,
        (null, not null) => InhibitionKind.Uncompetitive,
        _ => InhibitionKind.Mixed,
    };

    /// <summary>The velocity at a substrate and an inhibitor concentration.</summary>
    public SiResult<ReactionVelocity> Velocity(Si<Concentration> substrate, Si<Concentration>? inhibitor = null)
    {
        var s = Substrate(substrate);
        var (a, b) = Factors(inhibitor);
        return new(BiologyMath.Normal(Maximum * s / (Michaelis * a + s * b)));
    }

    /// <summary>The substrate concentration that gives a velocity: $s = v K_m \alpha / (V - v \alpha')$.</summary>
    /// <exception cref="ArgumentException">The velocity is not below $V/\alpha'$.</exception>
    public SiResult<Concentration> SubstrateFor(Si<ReactionVelocity> velocity, Si<Concentration>? inhibitor = null)
    {
        var v = BiologyMath.NotNegative(velocity.Value, nameof(velocity), "The velocity");
        var (a, b) = Factors(inhibitor);
        var room = BiologyMath.Normal(Maximum - v * b);
        return BiologyMath.Sign(room) is -1 or 0
            ? throw new ArgumentException($"The velocity {v} is not reached: it stays below {BiologyMath.Normal(Maximum / b)}.", nameof(velocity))
            : new(BiologyMath.Normal(v * Michaelis * a / room));
    }

    /// <summary>The inhibitor concentration that slows to a velocity at a substrate concentration.</summary>
    public SiResult<Concentration> InhibitorFor(Si<ReactionVelocity> velocity, Si<Concentration> substrate)
    {
        if (Kind == InhibitionKind.None)
        {
            throw new InvalidOperationException("The law has no inhibitor constant.");
        }

        var (v, s) = Measured(velocity, substrate);
        var slope = (Competitive is null ? 0 : Michaelis / Competitive) + (Uncompetitive is null ? 0 : s / Uncompetitive);
        var i = BiologyMath.Normal((Maximum * s / v - Michaelis - s) / slope);
        return BiologyMath.Sign(i) == -1
            ? throw new ArgumentException($"The velocity {v} is above the one without inhibitor.", nameof(velocity))
            : new(i);
    }

    /// <summary>$V$ from one measured velocity, the other constants as in this law.</summary>
    public SiResult<ReactionVelocity> MaximumFrom(Si<ReactionVelocity> velocity, Si<Concentration> substrate, Si<Concentration>? inhibitor = null)
    {
        var (v, s) = Measured(velocity, substrate);
        var (a, b) = Factors(inhibitor);
        return new(BiologyMath.Normal(v * (Michaelis * a + s * b) / s));
    }

    /// <summary>$K_m$ from one measured velocity, the other constants as in this law.</summary>
    public SiResult<Concentration> MichaelisFrom(Si<ReactionVelocity> velocity, Si<Concentration> substrate, Si<Concentration>? inhibitor = null)
    {
        var (v, s) = Measured(velocity, substrate);
        var (a, b) = Factors(inhibitor);
        var km = BiologyMath.Normal((Maximum * s / v - s * b) / a);
        return Found(km, "Michaelis constant", velocity: v);
    }

    /// <summary>$K_{ic}$ from one velocity measured with inhibitor; $K_{iu}$ as in this law.</summary>
    public SiResult<Concentration> CompetitiveFrom(Si<ReactionVelocity> velocity, Si<Concentration> substrate, Si<Concentration> inhibitor)
    {
        var (v, s) = Measured(velocity, substrate);
        var i = BiologyMath.Positive(inhibitor.Value, nameof(inhibitor), "The inhibitor concentration");
        var b = Uncompetitive is null ? 1 : 1 + i / Uncompetitive;
        var a = BiologyMath.Normal((Maximum * s / v - s * b) / Michaelis);
        return Found(BiologyMath.Normal(i / (a - 1)), "competitive constant", v, BiologyMath.Normal(a - 1));
    }

    /// <summary>$K_{iu}$ from one velocity measured with inhibitor; $K_{ic}$ as in this law.</summary>
    public SiResult<Concentration> UncompetitiveFrom(Si<ReactionVelocity> velocity, Si<Concentration> substrate, Si<Concentration> inhibitor)
    {
        var (v, s) = Measured(velocity, substrate);
        var i = BiologyMath.Positive(inhibitor.Value, nameof(inhibitor), "The inhibitor concentration");
        var a = Competitive is null ? 1 : 1 + i / Competitive;
        var b = BiologyMath.Normal((Maximum * s / v - Michaelis * a) / s);
        return Found(BiologyMath.Normal(i / (b - 1)), "uncompetitive constant", v, BiologyMath.Normal(b - 1));
    }

    /// <summary>The turnover number $k_{\mathrm{cat}} = V/E_0$.</summary>
    public SiResult<Frequency> CatalyticConstant(Si<Concentration> enzyme)
        => new(BiologyMath.Normal(Maximum / BiologyMath.Positive(enzyme.Value, nameof(enzyme), "The enzyme concentration")));

    /// <summary>$E_0 = V/k_{\mathrm{cat}}$.</summary>
    public SiResult<Concentration> EnzymeFor(Si<Frequency> catalytic)
        => new(BiologyMath.Normal(Maximum / BiologyMath.Positive(catalytic.Value, nameof(catalytic), "The turnover number")));

    /// <summary>
    /// The substrate left after a time, with the inhibitor concentration constant:
    /// $s(t) = \frac{a}{\alpha'} W_0\!\left(\frac{\alpha' s_0}{a} e^{(\alpha' s_0 - V t)/a}\right)$, $a = K_m\alpha$.
    /// </summary>
    public SiResult<Concentration> SubstrateAt(Si<Duration> time, Si<Concentration> initial, Si<Concentration>? inhibitor = null)
    {
        var t = Time(time);
        var s0 = Substrate(initial, nameof(initial));
        var (a, b) = Course(inhibitor);
        if (BiologyMath.IsZero(t) || BiologyMath.IsZero(s0))
        {
            return new(s0);
        }

        var value = a / b * Fn.LambertW(b * s0 / a * Expression.Exp(BiologyMath.Normal((b * s0 - Maximum * t) / a)));
        AxiomSharp.Core.Expressions.Steps.Add("integrated rate law", value, "Lambert W");
        return new(value.Simplify());
    }

    /// <summary>The initial concentration that leaves a concentration after a time.</summary>
    public SiResult<Concentration> InitialFor(Si<Concentration> substrate, Si<Duration> time, Si<Concentration>? inhibitor = null)
    {
        var s = Substrate(substrate);
        var t = Time(time);
        var (a, b) = Course(inhibitor);
        if (BiologyMath.IsZero(t))
        {
            return new(s);
        }

        if (BiologyMath.IsZero(s))
        {
            throw new ArgumentException("Nothing left: the substrate is never used up completely, so no start gives 0.", nameof(substrate));
        }

        return new((a / b * Fn.LambertW(b * s / a * Expression.Exp(BiologyMath.Normal((b * s + Maximum * t) / a)))).Simplify());
    }

    /// <summary>The time from one concentration to a lower one: $t = (a\ln(s_0/s) + \alpha'(s_0 - s))/V$.</summary>
    public SiResult<Duration> TimeTo(Si<Concentration> substrate, Si<Concentration> initial, Si<Concentration>? inhibitor = null)
    {
        var (s, s0) = Fall(substrate, initial);
        var (a, b) = Course(inhibitor);
        return new(BiologyMath.IsZero(s - s0) ? 0 : ((a * Fn.Ln(BiologyMath.Normal(s0 / s)) + b * (s0 - s)) / Maximum).Simplify());
    }

    /// <summary>$V$ from two concentrations a time apart.</summary>
    public SiResult<ReactionVelocity> MaximumFromCourse(Si<Concentration> initial, Si<Concentration> substrate, Si<Duration> time,
        Si<Concentration>? inhibitor = null)
    {
        var (s, s0) = Fall(substrate, initial, strict: true);
        var t = BiologyMath.Positive(time.Value, nameof(time), "The time");
        var (a, b) = Course(inhibitor);
        return new(((a * Fn.Ln(BiologyMath.Normal(s0 / s)) + b * (s0 - s)) / t).Simplify());
    }

    /// <summary>$K_m$ from two concentrations a time apart.</summary>
    public SiResult<Concentration> MichaelisFromCourse(Si<Concentration> initial, Si<Concentration> substrate, Si<Duration> time,
        Si<Concentration>? inhibitor = null)
    {
        var (s, s0) = Fall(substrate, initial, strict: true);
        var t = BiologyMath.Positive(time.Value, nameof(time), "The time");
        var (alpha, b) = Factors(inhibitor);
        var rest = BiologyMath.Normal(Maximum * t - b * (s0 - s));
        return BiologyMath.Sign(rest) is -1 or 0
            ? throw new ArgumentException("The substrate fell faster than the limiting velocity allows: no Michaelis constant fits.", nameof(substrate))
            : new((rest / (alpha * Fn.Ln(BiologyMath.Normal(s0 / s)))).Simplify());
    }

    /// <inheritdoc/>
    public override string ToString() => $"v = {Maximum} s / ({Michaelis}{(Competitive is null ? "" : $" (1 + i/{Competitive})")} + s{(Uncompetitive is null ? "" : $" (1 + i/{Uncompetitive})")})";

    private static SiResult<Concentration> Found(Expression value, string what, Expression velocity, Expression? excess = null)
        => BiologyMath.Sign(excess ?? value) is -1 or 0
            ? throw new ArgumentException($"No positive {what} gives the velocity {velocity} with the other constants.", nameof(velocity))
            : new(value);

    private static Expression Substrate(Si<Concentration> value, string name = "substrate")
        => BiologyMath.NotNegative(value.Value, name, "The substrate concentration");

    private static Expression Time(Si<Duration> time) => BiologyMath.NotNegative(time.Value, nameof(time), "The time");

    private static (Expression V, Expression S) Measured(Si<ReactionVelocity> velocity, Si<Concentration> substrate)
        => (BiologyMath.Positive(velocity.Value, nameof(velocity), "The velocity"),
            BiologyMath.Positive(substrate.Value, nameof(substrate), "The substrate concentration"));

    private static (Expression S, Expression S0) Fall(Si<Concentration> substrate, Si<Concentration> initial, bool strict = false)
    {
        var s = BiologyMath.Positive(substrate.Value, nameof(substrate), "The substrate left");
        var s0 = BiologyMath.Positive(initial.Value, nameof(initial), "The initial concentration");
        var sign = BiologyMath.Sign(s0 - s);
        return sign == -1 || (strict && sign == 0)
            ? throw new ArgumentException($"The substrate only falls: {s} is not below the initial {s0}.", nameof(substrate))
            : (s, s0);
    }

    // alpha = 1 + i/Kic and alpha' = 1 + i/Kiu
    private (Expression A, Expression B) Factors(Si<Concentration>? inhibitor)
    {
        var i = inhibitor is { } given ? BiologyMath.NotNegative(given.Value, nameof(inhibitor), "The inhibitor concentration") : 0;
        if (Kind == InhibitionKind.None && !BiologyMath.IsZero(i))
        {
            throw new ArgumentException("The law has no inhibitor constant: an inhibitor concentration would be ignored.", nameof(inhibitor));
        }

        return (BiologyMath.Normal(Competitive is null ? 1 : 1 + i / Competitive),
            BiologyMath.Normal(Uncompetitive is null ? 1 : 1 + i / Uncompetitive));
    }

    // a = Km alpha and alpha'
    private (Expression A, Expression B) Course(Si<Concentration>? inhibitor)
    {
        var (a, b) = Factors(inhibitor);
        return (BiologyMath.Normal(Michaelis * a), b);
    }
}
