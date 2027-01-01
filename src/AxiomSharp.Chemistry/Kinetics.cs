using AxiomSharp.LinearAlgebra;

namespace AxiomSharp.Chemistry;

/// <summary>The rate law $-d[A]/dt = k[A]^n$ with $k > 0$; letters are taken as positive.</summary>
public sealed record RateLaw
{
    /// <summary>A rate law with the constant $k$ and the order $n \ge 0$.</summary>
    public RateLaw(Expression k, Rational order)
    {
        Constant = ChemistryMath.Positive(k, nameof(k));
        ArgumentOutOfRangeException.ThrowIfLessThan(order, Rational.Zero);
        Order = order;
    }

    /// <summary>A rate law whose constant is a quantity of the unit its order demands, $(\mathrm{m^3/mol})^{n-1}/\mathrm s$.</summary>
    /// <param name="k">The rate constant, for example <c>new Quantity(2, "L/(mol*s)")</c> for order 2.</param>
    /// <param name="order">The order $n \ge 0$.</param>
    /// <exception cref="ArgumentException">The unit does not fit the order.</exception>
    public RateLaw(Quantity k, Rational order)
        : this(InSI(k, order), order)
    {
    }

    internal static Expression InSI(Quantity k, Rational order)
    {
        ArgumentNullException.ThrowIfNull(k);
        var concentration = Dimensions.AmountOfSubstanceDimension / (Dimensions.LengthDimension * Dimensions.LengthDimension * Dimensions.LengthDimension);
        var expected = concentration.Power(Rational.One - order) / Dimensions.TimeDimension;
        return k.Unit.Dimensions == expected
            ? ChemistryMath.N((k.Value + k.Unit.Offset) * k.Unit.Factor)
            : throw new ArgumentException($"{k} is not a rate constant of order {order}, which is in (mol/m^3)^{Rational.One - order}/s.", nameof(k));
    }

    /// <summary>The rate constant.</summary>
    public Expression Constant { get; }

    /// <summary>The order of the reaction.</summary>
    public Rational Order { get; }

    /// <summary>
    /// $[A](t)$: $c_0 - kt$ for $n = 0$, $c_0 e^{-kt}$ for $n = 1$, else $(c_0^{1-n} + (n-1)kt)^{1/(1-n)}$. For $n &lt; 1$
    /// the reactant is used up at a finite time, after which the concentration is 0; a time beyond it is refused and
    /// formulas with letters hold only before it.
    /// </summary>
    public SiResult<Concentration> Concentration(Si<Concentration> initial, Si<Duration> t)
    {
        var (a0, time) = (initial.Value, t.Value);
        ChemistryMath.Positive(a0, nameof(initial));
        ChemistryMath.NotNegative(time, nameof(t));
        if (Order < Rational.One && ChemistryMath.Sign(time - EndTime(initial).Value) is 1)
        {
            throw new ArgumentOutOfRangeException(nameof(t), $"The reactant is used up at t = {EndTime(initial)}.");
        }

        var result = Order == Rational.One
            ? a0 * Fn.Exp(-Constant * time)
            : Expression.Pow(
                Power(a0, Rational.One - Order) - (Rational.One - Order) * ChemistryMath.N(Rational.One) * Constant * time,
                ChemistryMath.N(Rational.One / (Rational.One - Order)));
        Steps.Add($"Integrated rate law of order {Order}", result, "separation of variables");
        return new(result.Tidy());
    }

    /// <summary>The time at which the reactant is used up, for orders below 1.</summary>
    public SiResult<Duration> EndTime(Si<Concentration> initial)
    {
        var a0 = ChemistryMath.Positive(initial.Value, nameof(initial));
        return Order < Rational.One
            ? new((Power(a0, Rational.One - Order) / (ChemistryMath.N(Rational.One - Order) * Constant)).Tidy())
            : throw new InvalidOperationException("From order 1 on the reactant is never used up.");
    }

    /// <summary>The time until the concentration has fallen from $c_0$ to $c$.</summary>
    public SiResult<Duration> TimeTo(Si<Concentration> initial, Si<Concentration> concentration)
    {
        var (a0, a) = (initial.Value, concentration.Value);
        ChemistryMath.Positive(a0, nameof(initial));
        if (Order < Rational.One)
        {
            ChemistryMath.NotNegative(a, nameof(concentration));
        }
        else
        {
            ChemistryMath.Positive(a, nameof(concentration));
        }

        if (ChemistryMath.Sign(a0 - a) is -1)
        {
            throw new ArgumentOutOfRangeException(nameof(concentration), "The concentration only falls.");
        }

        return Order == Rational.One
            ? new((Fn.Ln(a0 / a) / Constant).Tidy())
            : new(((Power(a, Rational.One - Order) - Power(a0, Rational.One - Order))
                / (ChemistryMath.N(Order - Rational.One) * Constant)).Tidy());
    }

    /// <summary>The half-life $t_{1/2}$: $\ln 2/k$ for order 1, else $(2^{n-1}-1)/((n-1)k c_0^{n-1})$.</summary>
    public SiResult<Duration> HalfLife(Si<Concentration> initial) => TimeTo(initial, initial.Value / 2);

    private static Expression Power(Expression x, Rational exponent) => Expression.Pow(x, ChemistryMath.N(exponent));
}

/// <summary>Consecutive and reversible first-order reactions in closed form.</summary>
public static class Kinetics
{
    /// <summary>
    /// $A \to B \to C$ with the constants $k_1$, $k_2$, starting with $[A] = c_0$: the three concentrations at the time $t$.
    /// The formula for $k_1 \ne k_2$ contains $1/(k_2 - k_1)$; for letters that must be different, as
    /// <see cref="ConsecutiveSolution.Conditions"/> says.
    /// </summary>
    public static ConsecutiveSolution Consecutive(Si<Concentration> initial, Si<Frequency> k1, Si<Frequency> k2, Si<Duration> t)
    {
        var (a0, first, second, time) = (initial.Value, k1.Value, k2.Value, t.Value);
        ChemistryMath.NotNegative(a0, nameof(initial));
        ChemistryMath.Positive(first, nameof(k1));
        ChemistryMath.Positive(second, nameof(k2));
        ChemistryMath.NotNegative(time, nameof(t));
        var a = a0 * Fn.Exp(-first * time);
        var equal = ChemistryMath.Sign(second - first) == 0 || (second - first).Tidy() is ConstantExpression { Value.IsZero: true };
        var b = equal
            ? a0 * first * time * Fn.Exp(-first * time)
            : a0 * first / (second - first) * (Fn.Exp(-first * time) - Fn.Exp(-second * time));
        var peak = equal ? 1 / first : Fn.Ln(second / first) / (second - first);
        ImmutableArray<Condition> conditions = !equal && ChemistryMath.Sign(second - first) is null ? [first.NotEqualTo(second)] : [];
        return new(new(a.Tidy()), new(b.Tidy()), new((a0 - a - b).Tidy()), new(peak.Tidy()), conditions);
    }

    /// <summary>
    /// $A \rightleftharpoons B$ with $k_f$, $k_r$: both concentrations at the time $t$,
    /// $[A] = A_\infty + (a_0 - A_\infty)e^{-(k_f+k_r)t}$ with $A_\infty = k_r(a_0+b_0)/(k_f+k_r)$.
    /// </summary>
    public static (SiResult<Concentration> A, SiResult<Concentration> B) Reversible(
        Si<Concentration> initialA, Si<Concentration> initialB, Si<Frequency> forward, Si<Frequency> backward, Si<Duration> t)
    {
        var (a0, b0, kf, kr, time) = (initialA.Value, initialB.Value, forward.Value, backward.Value, t.Value);
        ChemistryMath.NotNegative(a0, nameof(initialA));
        ChemistryMath.NotNegative(b0, nameof(initialB));
        ChemistryMath.Positive(kf, nameof(forward));
        ChemistryMath.Positive(kr, nameof(backward));
        ChemistryMath.NotNegative(time, nameof(t));
        var total = a0 + b0;
        var end = kr * total / (kf + kr);
        var a = end + (a0 - end) * Fn.Exp(-(kf + kr) * time);
        return (new(a.Tidy()), new((total - a).Tidy()));
    }

    /// <summary>Arrhenius: $k = A e^{-E_a/(RT)}$ with $E_a$ in J/mol and $T$ in K.</summary>
    public static Expression Arrhenius(Expression factor, Si<MolarEnergy> activationEnergy, Si<Temperature> temperature) =>
        (ChemistryMath.Positive(factor, nameof(factor))
            * Fn.Exp(-activationEnergy.Value / (ChemistryMath.N(PhysicalConstants.GasConstant)
                * ChemistryMath.Positive(temperature.Value, nameof(temperature))))).Tidy();

    /// <summary>
    /// The Arrhenius rate law of a reaction of order $n$ with a prefactor $A$ in the unit its order demands,
    /// $(\mathrm{m^3/mol})^{n-1}/\mathrm s$; its constant is $k = A e^{-E_a/(RT)}$ in the coherent SI unit.
    /// </summary>
    /// <param name="factor">The prefactor, for example <c>new Quantity(1000, "L/(mol*s)")</c> for order 2.</param>
    /// <param name="order">The order $n \ge 0$.</param>
    /// <param name="activationEnergy">$E_a$, a plain number in J/mol.</param>
    /// <param name="temperature">$T$, a plain number in K.</param>
    /// <exception cref="ArgumentException">The unit does not fit the order.</exception>
    public static RateLaw Arrhenius(Quantity factor, Rational order, Si<MolarEnergy> activationEnergy, Si<Temperature> temperature) =>
        new(Arrhenius(RateLaw.InSI(factor, order), activationEnergy, temperature), order);

    /// <summary>The activation energy in J/mol from two constants: $E_a = R \ln(k_2/k_1)/(1/T_1 - 1/T_2)$.</summary>
    public static SiResult<MolarEnergy> ActivationEnergy(Expression k1, Si<Temperature> t1, Expression k2, Si<Temperature> t2)
    {
        var (first, second) = (t1.Value, t2.Value);
        ChemistryMath.Positive(k1, nameof(k1));
        ChemistryMath.Positive(k2, nameof(k2));
        ChemistryMath.Positive(first, nameof(t1));
        ChemistryMath.Positive(second, nameof(t2));
        return ChemistryMath.Sign(second - first) == 0
            ? throw new ArgumentException("Two different temperatures are needed.", nameof(t2))
            : new((ChemistryMath.N(PhysicalConstants.GasConstant) * Fn.Ln(k2 / k1) / (1 / first - 1 / second)).Tidy());
    }
}

/// <summary>The concentrations of $A \to B \to C$.</summary>
/// <param name="A">$[A](t)$.</param>
/// <param name="B">$[B](t)$.</param>
/// <param name="C">$[C](t)$.</param>
/// <param name="PeakTime">The time of the largest $[B]$: $\ln(k_2/k_1)/(k_2-k_1)$.</param>
/// <param name="Conditions">What letters must satisfy.</param>
public sealed partial record ConsecutiveSolution(
    SiResult<Concentration> A, SiResult<Concentration> B, SiResult<Concentration> C, SiResult<Duration> PeakTime, ImmutableArray<Condition> Conditions);

/// <summary>
/// A species of a <see cref="Mechanism"/>, taken from the mechanism (<c>var (a, b, c) = mech;</c> or <c>mech["A"]</c>).
/// It is identified by the object: a species of another mechanism is refused, whatever its name.
/// </summary>
public sealed class ChemicalSpecies
{
    internal ChemicalSpecies(string name) => Name = name;

    /// <summary>The name as written in the steps.</summary>
    public string Name { get; }

    /// <summary>The variable that stands for the concentration $[S]$ in <see cref="Mechanism.Rates"/>.</summary>
    public Expression Concentration => Expression.Variable(Name);

    /// <summary>The name.</summary>
    public override string ToString() => Name;
}

/// <summary>One expression per species of a mechanism, read by species object or, as in a notation, by name.</summary>
public sealed class SpeciesValues : IReadOnlyDictionary<string, Expression>
{
    private readonly Mechanism _mechanism;
    private readonly Dictionary<string, Expression> _values;

    internal SpeciesValues(Mechanism mechanism, Dictionary<string, Expression> values) => (_mechanism, _values) = (mechanism, values);

    /// <summary>The expression of the species.</summary>
    /// <exception cref="ArgumentException">The species belongs to another mechanism.</exception>
    public Expression this[ChemicalSpecies species] => _values[_mechanism.Own(species, nameof(species))];

    /// <summary>The expression of the species with this name.</summary>
    public Expression this[string key] => _values[key];

    /// <inheritdoc/>
    public int Count => _values.Count;

    /// <inheritdoc/>
    public IEnumerable<string> Keys => _values.Keys;

    /// <inheritdoc/>
    public IEnumerable<Expression> Values => _values.Values;

    /// <inheritdoc/>
    public bool ContainsKey(string key) => _values.ContainsKey(key);

    /// <inheritdoc/>
    public bool TryGetValue(string key, [System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out Expression value) =>
        _values.TryGetValue(key, out value);

    /// <inheritdoc/>
    public IEnumerator<KeyValuePair<string, Expression>> GetEnumerator() => _values.GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}

/// <summary>
/// Elementary steps with mass action, $d[S]/dt = \sum_r \nu_{Sr} k_r \prod [X]^{a_{Xr}}$. Species are names, so steps can
/// be written as <c>"2 A -> B"</c> without saying what A is.
/// </summary>
public sealed class Mechanism
{
    private readonly List<(Dictionary<string, int> Left, Dictionary<string, int> Net, Expression K)> _steps = [];
    private readonly List<string> _species = [];
    private readonly ChemicalSpecies[] _participants;

    /// <summary>Builds a mechanism from steps and their rate constants; a reversible step is given as two.</summary>
    public Mechanism(params (string Step, Expression Constant)[] steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentOutOfRangeException.ThrowIfZero(steps.Length);
        foreach (var (text, k) in steps)
        {
            var (reactants, products) = Sides(text);
            var left = Side(reactants, text, _species);
            var net = left.ToDictionary(p => p.Key, p => -p.Value);
            foreach (var (name, count) in Side(products, text, _species))
            {
                net[name] = net.GetValueOrDefault(name) + count;
            }

            _steps.Add((left, net, ChemistryMath.Positive(k, nameof(steps))));
        }

        _participants = [.. _species.Select(s => new ChemicalSpecies(s))];
    }

    /// <summary>
    /// Builds a mechanism whose rate constants are quantities. Each must have the unit that the order of its step
    /// demands, $(\mathrm{m^3/mol})^{n-1}/\mathrm s$, where $n$ counts the molecules on the left.
    /// </summary>
    /// <exception cref="ArgumentException">A unit does not fit its step.</exception>
    public Mechanism(params (string Step, Quantity Constant)[] steps)
        : this(InSI(steps))
    {
    }

    private static (string, Expression)[] InSI((string Step, Quantity Constant)[] steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        return [.. steps.Select(s =>
        {
            try
            {
                return (s.Step, RateLaw.InSI(s.Constant, Order(s.Step)));
            }
            catch (ArgumentException e) when (e is not ArgumentNullException)
            {
                throw new ArgumentException($"Step \"{s.Step}\": {e.Message}", nameof(steps), e);
            }
        })];
    }

    private static int Order(string step)
    {
        return Side(Sides(step).Left, step, []).Values.Sum();
    }

    private static (string Left, string Right) Sides(string step)
    {
        var sides = step.Split("->");
        return sides.Length == 2 ? (sides[0], sides[1])
            : throw new FormatException($"A step is written as \"A + B -> C\", not \"{step}\".");
    }

    /// <summary>The species as objects, in the order of their first appearance.</summary>
    public IReadOnlyList<ChemicalSpecies> Participants => _participants;

    /// <summary>The species written like this in the steps.</summary>
    /// <exception cref="ArgumentException">No step contains it.</exception>
    public ChemicalSpecies this[string name]
    {
        get
        {
            var i = _species.IndexOf(name);
            return i >= 0 ? _participants[i]
                : throw new ArgumentException($"{name} is not a species of the mechanism ({string.Join(", ", _species)}).", nameof(name));
        }
    }

    /// <summary>The species whose name denotes this formula, whatever the notation used in the steps.</summary>
    /// <exception cref="ArgumentException">No species, or more than one, denotes the formula.</exception>
    public ChemicalSpecies this[ChemicalFormula formula]
    {
        get
        {
            ArgumentNullException.ThrowIfNull(formula);
            var matches = _participants.Where(s => Denotes(s.Name, formula)).ToList();
            return matches.Count == 1 ? matches[0]
                : throw new ArgumentException(
                    $"{matches.Count} species of the mechanism ({string.Join(", ", _species)}) denote {formula}.", nameof(formula));
        }
    }

    /// <summary><c>var (a, b) = mechanism;</c> for a mechanism of two species, in the order of first appearance.</summary>
    /// <exception cref="InvalidOperationException">The mechanism has another number of species.</exception>
    public void Deconstruct(out ChemicalSpecies first, out ChemicalSpecies second)
    {
        Require(2);
        (first, second) = (_participants[0], _participants[1]);
    }

    /// <summary><c>var (a, b, c) = mechanism;</c>, in the order of first appearance.</summary>
    public void Deconstruct(out ChemicalSpecies first, out ChemicalSpecies second, out ChemicalSpecies third)
    {
        Require(3);
        (first, second, third) = (_participants[0], _participants[1], _participants[2]);
    }

    /// <summary><c>var (a, b, c, d) = mechanism;</c>, in the order of first appearance.</summary>
    public void Deconstruct(out ChemicalSpecies first, out ChemicalSpecies second, out ChemicalSpecies third,
        out ChemicalSpecies fourth)
    {
        Require(4);
        (first, second, third, fourth) = (_participants[0], _participants[1], _participants[2], _participants[3]);
    }

    private void Require(int count)
    {
        if (_participants.Length != count)
        {
            throw new InvalidOperationException(
                $"The mechanism has {_participants.Length} species ({string.Join(", ", _species)}), not {count}.");
        }
    }

    internal string Own(ChemicalSpecies species, string parameter)
    {
        ArgumentNullException.ThrowIfNull(species, parameter);
        return Array.IndexOf(_participants, species) >= 0 ? species.Name
            : throw new ArgumentException($"{species} is a species of another mechanism.", parameter);
    }

    private static bool Denotes(string name, ChemicalFormula formula)
    {
        try
        {
            return ChemicalFormula.Parse(name).Equals(formula);
        }
        catch (Exception e) when (e is FormatException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>The species in the order of their first appearance.</summary>
    public IReadOnlyList<string> Species => _species;

    /// <summary>The right-hand side $d[S]/dt$ for every species, in variables with the species names.</summary>
    public SpeciesValues Rates() => new(this, _species.ToDictionary(
        s => s,
        s => _steps.Aggregate((Expression)0, (sum, step) => step.Net.GetValueOrDefault(s) == 0
            ? sum
            : sum + step.Net[s] * step.Left.Aggregate(step.K, (r, p) => r * Expression.Pow(Expression.Variable(p.Key), p.Value)))
            .Tidy()));

    /// <summary>The concentrations at the time $t$ from initial values of species objects, <c>mech.Solve(t, (a, 1))</c>.</summary>
    /// <exception cref="ArgumentException">A species of another mechanism, or the same species twice.</exception>
    public SpeciesValues Solve(Si<Duration> t, (ChemicalSpecies Species, Si<Concentration> Value) first,
        params (ChemicalSpecies Species, Si<Concentration> Value)[] others)
    {
        ArgumentNullException.ThrowIfNull(others);
        var initial = others.Prepend(first).Select(p => (Own(p.Species, nameof(first)), p.Value)).ToArray();
        return initial.Select(p => p.Item1).Distinct().Count() == initial.Length
            ? Solve(t, initial)
            : throw new ArgumentException("A species has two initial values.", nameof(others));
    }

    /// <summary>
    /// The concentrations at the time $t$ if every step consumes exactly one molecule of one species (a linear system,
    /// solved exactly by the calculus module). Other mechanisms are refused: the library has no solver for stiff nonlinear
    /// systems; <see cref="Rates"/> gives the equations. With letters as constants the formulas take them as different.
    /// </summary>
    public SpeciesValues Solve(Si<Duration> t, params (string Species, Si<Concentration> Value)[] initial)
    {
        ArgumentNullException.ThrowIfNull(initial);
        var time = ChemistryMath.NotNegative(t.Value, nameof(t));
        var n = _species.Count;
        var matrix = new Expression[n, n];
        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < n; j++)
            {
                matrix[i, j] = 0;
            }
        }

        foreach (var (left, net, k) in _steps)
        {
            if (left.Count != 1 || left.Values.Single() != 1)
            {
                throw new NotSupportedException("Only mechanisms of first-order steps are solved.");
            }

            var from = _species.IndexOf(left.Keys.Single());
            foreach (var (name, nu) in net)
            {
                var to = _species.IndexOf(name);
                matrix[to, from] = (matrix[to, from] + nu * k).Tidy();
            }
        }

        var start = Enumerable.Repeat((Expression)0, n).ToArray();
        foreach (var (name, value) in initial)
        {
            var i = _species.IndexOf(name);
            start[i >= 0 ? i : throw new ArgumentException($"{name} is not a species.", nameof(initial))] =
                ChemistryMath.NotNegative(value.Value, nameof(initial));
        }

        var solution = MatrixFunctions.SolveLinearOde(new Matrix(matrix), new Vector(start), time);
        return new(this, _species.Select((s, i) => (s, i)).ToDictionary(p => p.s, p => solution[p.i].Tidy()));
    }

    private static Dictionary<string, int> Side(string side, string step, List<string> species)
    {
        var result = new Dictionary<string, int>();
        foreach (var part in side.Split(" + "))
        {
            var term = part.Trim();
            var digits = term.TakeWhile(char.IsAsciiDigit).Count();
            var count = digits == 0 ? 1 : int.Parse(term[..digits], System.Globalization.CultureInfo.InvariantCulture);
            var name = term[digits..].Trim();
            if (name.Length == 0 || name.Contains(' ', StringComparison.Ordinal) || count < 1)
            {
                throw new FormatException($"\"{step}\" is not a step: separate species with \" + \".");
            }

            result[name] = result.GetValueOrDefault(name) + count;
            if (!species.Contains(name))
            {
                species.Add(name);
            }
        }

        return result;
    }
}
