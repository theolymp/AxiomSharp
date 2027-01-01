namespace AxiomSharp.Dynamics;

/// <summary>
/// A discrete map $x_{k+1} = f(x_k)$ with one or more states. Every other letter of the right-hand sides is a parameter:
/// <c>new IteratedMap((x, r * x * (1 - x)))</c>.
/// </summary>
/// <remarks>
/// A point has period $n$ if $f^n(p) = p$ and $f^d(p) \ne p$ for $0 &lt; d &lt; n$. The multiplier of the orbit is the
/// derivative of $f^n$, $\lambda = \prod_{k=0}^{n-1} f'(p_k)$; $|\lambda| &lt; 1$ gives asymptotic stability,
/// $|\lambda| &gt; 1$ instability, and $|\lambda| = 1$ is not decided by the linearisation.
/// </remarks>
public sealed partial class IteratedMap
{
    private const int MaxDegree = 64;

    // the flow with the rates f(x) - x: its fixed points are those of the map
    private readonly DynamicalSystem _shifted;
    private readonly ImmutableArray<Expression> _next;

    /// <summary>The map that gives every state its next value.</summary>
    /// <exception cref="ArgumentException">As for <see cref="DynamicalSystem"/>.</exception>
    public IteratedMap(params ReadOnlySpan<(VariableExpression State, Expression Next)> rules)
    {
        var shifted = new (VariableExpression, Expression)[rules.Length];
        var next = ImmutableArray.CreateBuilder<Expression>(rules.Length);
        for (int i = 0; i < rules.Length; i++)
        {
            var (x, f) = rules[i];
            ArgumentNullException.ThrowIfNull(x, nameof(rules));
            ArgumentNullException.ThrowIfNull(f, nameof(rules));
            shifted[i] = (x, f - x);
            next.Add(f);
        }

        _shifted = new DynamicalSystem(shifted);
        _next = next.MoveToImmutable();
    }

    /// <summary>The states in the order of the rules.</summary>
    public ImmutableArray<VariableExpression> States => _shifted.States;

    /// <summary>The letters of the right-hand sides that are no states.</summary>
    public ImmutableArray<VariableExpression> Parameters => _shifted.Parameters;

    /// <summary>The number of states.</summary>
    public int Dimension => _shifted.Dimension;

    /// <summary>The rules, such as <c>x → r * x * (1 - x)</c>, one after the other.</summary>
    public override string ToString() => string.Join(", ", States.Select((x, i) => $"{x} → {_next[i]}"));

    /// <summary>The next value of the state.</summary>
    /// <exception cref="KeyNotFoundException">It is not a state of the map.</exception>
    public Expression this[VariableExpression state] => _next[IndexOf(state)];

    private int IndexOf(VariableExpression state)
    {
        ArgumentNullException.ThrowIfNull(state);
        for (int i = 0; i < Dimension; i++)
        {
            if (States[i].Symbol == state.Symbol)
            {
                return i;
            }
        }

        throw new KeyNotFoundException($"{state} is not a state of the map.");
    }

    /// <summary>The map with values inserted for parameters: <c>logistic.With((r, new Rational(5, 2)))</c>.</summary>
    /// <exception cref="ArgumentException">A letter is no parameter of the map or is given twice.</exception>
    public IteratedMap With(params ReadOnlySpan<(VariableExpression Parameter, Expression Value)> parameters)
    {
        var values = new Dictionary<VariableExpression, Expression>();
        foreach (var (p, value) in parameters)
        {
            var own = Parameters.FirstOrDefault(q => q.Symbol == p.Symbol)
                ?? throw new ArgumentException($"{p} is not a parameter of the map.", nameof(parameters));
            if (!values.TryAdd(own, value))
            {
                throw new ArgumentException($"{p} is given twice.", nameof(parameters));
            }
        }

        var map = values.ToImmutableDictionary();
        return new IteratedMap([.. _next.Select((f, i) => (States[i], DynamicalSystem.At(f, map).Simplify()))]);
    }

    // simultaneous substitution of values that may contain the states
    private Expression Compose(Expression e, Expression[] values)
    {
        var temporary = Enumerable.Range(0, Dimension).Select(i => new VariableExpression($"__next{i}")).ToArray();
        for (int i = 0; i < Dimension; i++)
        {
            e = e.Substitute(States[i].Name, temporary[i]);
        }

        for (int i = 0; i < Dimension; i++)
        {
            e = e.Substitute(temporary[i].Name, values[i]);
        }

        return e;
    }

    private static int Degree(MultivariatePolynomial<Rational> p, int[] variables)
        => p.IsZero ? 0 : p.Terms.Max(t => variables.Sum(v => v < 0 ? 0 : t.Monomial.Exponents[v]));

    // f, f^2, ..., f^n
    private List<Expression[]> Iterates(int n)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(n, 1);
        long degree = 1;
        foreach (var f in _next)
        {
            var frame = new Frame(f);
            if (frame.Quotient(f) is { } q)
            {
                var states = States.Select(x => frame.Ring.Variables.ToList().IndexOf(x.Name)).ToArray();
                degree = Math.Max(degree, Math.Max(Degree(q.Num, states), Degree(q.Den, states)));
            }
        }

        long total = 1;
        for (int i = 0; i < n && total <= MaxDegree && n <= MaxDegree; i++)
        {
            total *= degree;
        }

        if (total > MaxDegree || n > MaxDegree)
        {
            throw new NotSupportedException(
                $"Period {n} needs the {n}-th iterate of a map of degree {degree}: only degrees up to {MaxDegree} are analysed.");
        }

        var result = new List<Expression[]> { _next.Select(Proof.Normal).ToArray() };
        for (int k = 1; k < n; k++)
        {
            var last = result[^1];
            result.Add([.. _next.Select(f => Proof.Normal(Compose(f, [.. last])))]);
        }

        return result;
    }

    /// <summary>The fixed points: <c>PeriodicOrbits(1)</c>.</summary>
    public PeriodicOrbitSet FixedPoints() => PeriodicOrbits(1);
}
