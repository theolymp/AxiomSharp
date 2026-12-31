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

    /// <summary>The rate constant.</summary>
    public Expression Constant { get; }

    /// <summary>The order of the reaction.</summary>
    public Rational Order { get; }

    /// <summary>
    /// $[A](t)$: $c_0 - kt$ for $n = 0$, $c_0 e^{-kt}$ for $n = 1$, else $(c_0^{1-n} + (n-1)kt)^{1/(1-n)}$. For $n &lt; 1$
    /// the reactant is used up at a finite time, after which the concentration is 0; a time beyond it is refused and
    /// formulas with letters hold only before it.
    /// </summary>
    public Expression Concentration(Expression initial, Expression t)
    {
        ChemistryMath.Positive(initial, nameof(initial));
        ChemistryMath.NotNegative(t, nameof(t));
        if (Order < Rational.One && ChemistryMath.Sign(t - EndTime(initial)) is 1)
        {
            throw new ArgumentOutOfRangeException(nameof(t), $"The reactant is used up at t = {EndTime(initial)}.");
        }

        var result = Order == Rational.One
            ? initial * Fn.Exp(-Constant * t)
            : Expression.Pow(
                Power(initial, Rational.One - Order) - (Rational.One - Order) * ChemistryMath.N(Rational.One) * Constant * t,
                ChemistryMath.N(Rational.One / (Rational.One - Order)));
        Steps.Add($"Integrated rate law of order {Order}", result, "separation of variables");
        return result.Tidy();
    }

    /// <summary>The time at which the reactant is used up, for orders below 1.</summary>
    public Expression EndTime(Expression initial)
    {
        ChemistryMath.Positive(initial, nameof(initial));
        return Order < Rational.One
            ? (Power(initial, Rational.One - Order) / (ChemistryMath.N(Rational.One - Order) * Constant)).Tidy()
            : throw new InvalidOperationException("From order 1 on the reactant is never used up.");
    }

    /// <summary>The time until the concentration has fallen from $c_0$ to $c$.</summary>
    public Expression TimeTo(Expression initial, Expression concentration)
    {
        ChemistryMath.Positive(initial, nameof(initial));
        if (Order < Rational.One)
        {
            ChemistryMath.NotNegative(concentration, nameof(concentration));
        }
        else
        {
            ChemistryMath.Positive(concentration, nameof(concentration));
        }

        if (ChemistryMath.Sign(initial - concentration) is -1)
        {
            throw new ArgumentOutOfRangeException(nameof(concentration), "The concentration only falls.");
        }

        return Order == Rational.One
            ? (Fn.Ln(initial / concentration) / Constant).Tidy()
            : ((Power(concentration, Rational.One - Order) - Power(initial, Rational.One - Order))
                / (ChemistryMath.N(Order - Rational.One) * Constant)).Tidy();
    }

    /// <summary>The half-life $t_{1/2}$: $\ln 2/k$ for order 1, else $(2^{n-1}-1)/((n-1)k c_0^{n-1})$.</summary>
    public Expression HalfLife(Expression initial) => TimeTo(initial, initial / 2);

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
    public static ConsecutiveSolution Consecutive(Expression initial, Expression k1, Expression k2, Expression t)
    {
        ChemistryMath.NotNegative(initial, nameof(initial));
        ChemistryMath.Positive(k1, nameof(k1));
        ChemistryMath.Positive(k2, nameof(k2));
        ChemistryMath.NotNegative(t, nameof(t));
        var a = initial * Fn.Exp(-k1 * t);
        var equal = ChemistryMath.Sign(k2 - k1) == 0 || (k2 - k1).Tidy() is ConstantExpression { Value.IsZero: true };
        var b = equal
            ? initial * k1 * t * Fn.Exp(-k1 * t)
            : initial * k1 / (k2 - k1) * (Fn.Exp(-k1 * t) - Fn.Exp(-k2 * t));
        var peak = equal ? 1 / k1 : Fn.Ln(k2 / k1) / (k2 - k1);
        ImmutableArray<Condition> conditions = !equal && ChemistryMath.Sign(k2 - k1) is null ? [k1.NotEqualTo(k2)] : [];
        return new(a.Tidy(), b.Tidy(), (initial - a - b).Tidy(), peak.Tidy(), conditions);
    }

    /// <summary>
    /// $A \rightleftharpoons B$ with $k_f$, $k_r$: both concentrations at the time $t$,
    /// $[A] = A_\infty + (a_0 - A_\infty)e^{-(k_f+k_r)t}$ with $A_\infty = k_r(a_0+b_0)/(k_f+k_r)$.
    /// </summary>
    public static (Expression A, Expression B) Reversible(
        Expression initialA, Expression initialB, Expression forward, Expression backward, Expression t)
    {
        ChemistryMath.NotNegative(initialA, nameof(initialA));
        ChemistryMath.NotNegative(initialB, nameof(initialB));
        ChemistryMath.Positive(forward, nameof(forward));
        ChemistryMath.Positive(backward, nameof(backward));
        ChemistryMath.NotNegative(t, nameof(t));
        var total = initialA + initialB;
        var end = backward * total / (forward + backward);
        var a = end + (initialA - end) * Fn.Exp(-(forward + backward) * t);
        return (a.Tidy(), (total - a).Tidy());
    }

    /// <summary>Arrhenius: $k = A e^{-E_a/(RT)}$ with $E_a$ in J/mol and $T$ in K.</summary>
    public static Expression Arrhenius(Expression factor, Expression activationEnergy, Expression temperature) =>
        (ChemistryMath.Positive(factor, nameof(factor))
            * Fn.Exp(-activationEnergy / (ChemistryMath.N(PhysicalConstants.GasConstant)
                * ChemistryMath.Positive(temperature, nameof(temperature))))).Tidy();

    /// <summary>The activation energy in J/mol from two constants: $E_a = R \ln(k_2/k_1)/(1/T_1 - 1/T_2)$.</summary>
    public static Expression ActivationEnergy(Expression k1, Expression t1, Expression k2, Expression t2)
    {
        ChemistryMath.Positive(k1, nameof(k1));
        ChemistryMath.Positive(k2, nameof(k2));
        ChemistryMath.Positive(t1, nameof(t1));
        ChemistryMath.Positive(t2, nameof(t2));
        return ChemistryMath.Sign(t2 - t1) == 0
            ? throw new ArgumentException("Two different temperatures are needed.", nameof(t2))
            : (ChemistryMath.N(PhysicalConstants.GasConstant) * Fn.Ln(k2 / k1) / (1 / t1 - 1 / t2)).Tidy();
    }
}

/// <summary>The concentrations of $A \to B \to C$.</summary>
/// <param name="A">$[A](t)$.</param>
/// <param name="B">$[B](t)$.</param>
/// <param name="C">$[C](t)$.</param>
/// <param name="PeakTime">The time of the largest $[B]$: $\ln(k_2/k_1)/(k_2-k_1)$.</param>
/// <param name="Conditions">What letters must satisfy.</param>
public sealed record ConsecutiveSolution(
    Expression A, Expression B, Expression C, Expression PeakTime, ImmutableArray<Condition> Conditions);

/// <summary>
/// Elementary steps with mass action, $d[S]/dt = \sum_r \nu_{Sr} k_r \prod [X]^{a_{Xr}}$. Species are names, so steps can
/// be written as <c>"2 A -> B"</c> without saying what A is.
/// </summary>
public sealed class Mechanism
{
    private readonly List<(Dictionary<string, int> Left, Dictionary<string, int> Net, Expression K)> _steps = [];
    private readonly List<string> _species = [];

    /// <summary>Builds a mechanism from steps and their rate constants; a reversible step is given as two.</summary>
    public Mechanism(params (string Step, Expression Constant)[] steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentOutOfRangeException.ThrowIfZero(steps.Length);
        foreach (var (text, k) in steps)
        {
            var sides = text.Split("->");
            if (sides.Length != 2)
            {
                throw new FormatException($"A step is written as \"A + B -> C\", not \"{text}\".");
            }

            var left = Side(sides[0], text);
            var net = left.ToDictionary(p => p.Key, p => -p.Value);
            foreach (var (name, count) in Side(sides[1], text))
            {
                net[name] = net.GetValueOrDefault(name) + count;
            }

            _steps.Add((left, net, ChemistryMath.Positive(k, nameof(steps))));
        }
    }

    /// <summary>The species in the order of their first appearance.</summary>
    public IReadOnlyList<string> Species => _species;

    /// <summary>The right-hand side $d[S]/dt$ for every species, in variables with the species names.</summary>
    public IReadOnlyDictionary<string, Expression> Rates() => _species.ToDictionary(
        s => s,
        s => _steps.Aggregate((Expression)0, (sum, step) => step.Net.GetValueOrDefault(s) == 0
            ? sum
            : sum + step.Net[s] * step.Left.Aggregate(step.K, (r, p) => r * Expression.Pow(Expression.Variable(p.Key), p.Value)))
            .Tidy());

    /// <summary>
    /// The concentrations at the time $t$ if every step consumes exactly one molecule of one species (a linear system,
    /// solved exactly by the calculus module). Other mechanisms are refused: the library has no solver for stiff nonlinear
    /// systems; <see cref="Rates"/> gives the equations. With letters as constants the formulas take them as different.
    /// </summary>
    public IReadOnlyDictionary<string, Expression> Solve(Expression t, params (string Species, Expression Value)[] initial)
    {
        ArgumentNullException.ThrowIfNull(initial);
        ChemistryMath.NotNegative(t, nameof(t));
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
                ChemistryMath.NotNegative(value, nameof(initial));
        }

        var solution = MatrixFunctions.SolveLinearOde(new Matrix(matrix), new Vector(start), t);
        return _species.Select((s, i) => (s, i)).ToDictionary(p => p.s, p => solution[p.i].Tidy());
    }

    private Dictionary<string, int> Side(string side, string step)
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
            if (!_species.Contains(name))
            {
                _species.Add(name);
            }
        }

        return result;
    }
}
