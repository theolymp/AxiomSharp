namespace AxiomSharp.Dynamics;

/// <summary>
/// On which side of the critical parameter value the new objects of a bifurcation exist: the orbit of the doubled period,
/// the new fixed points or the periodic orbit.
/// </summary>
public enum BifurcationSide
{
    /// <summary>Not proved.</summary>
    Undecided,

    /// <summary>For larger values.</summary>
    Above,

    /// <summary>For smaller values.</summary>
    Below,
}

/// <summary>Whether the new objects of a period doubling, pitchfork or Hopf bifurcation are stable.</summary>
public enum Criticality
{
    /// <summary>Not proved.</summary>
    Undecided,

    /// <summary>The new orbit or the new fixed points are stable and exist where the old one is unstable.</summary>
    Supercritical,

    /// <summary>The new orbit or the new fixed points are unstable and exist where the old one is stable.</summary>
    Subcritical,
}

/// <summary>A parameter value at which the multiplier of an orbit is $-1$.</summary>
public sealed class PeriodDoubling
{
    internal PeriodDoubling(Expression value, ImmutableArray<Expression> points, Expression? transversality, Expression? cubic,
        FlowVerdict verdict, Criticality criticality, BifurcationSide side, string reason)
        => (Value, Points, Transversality, CubicCoefficient, Verdict, Criticality, Side, Reason)
            = (value, points, transversality, cubic, verdict, criticality, side, reason);

    /// <summary>The parameter value.</summary>
    public Expression Value { get; }

    /// <summary>The points of the orbit at this value.</summary>
    public ImmutableArray<Expression> Points { get; }

    /// <summary>The derivative of the multiplier along the orbit with respect to the parameter.</summary>
    public Expression? Transversality { get; }

    /// <summary>$\frac12 g''^2 + \frac13 g'''$ for $g = f^n$ at the first point; its sign gives the criticality.</summary>
    public Expression? CubicCoefficient { get; }

    /// <summary>
    /// <see cref="FlowVerdict.Holds"/>: a period doubling is proved. <see cref="FlowVerdict.Fails"/>: the multiplier is $-1$,
    /// but a non-degeneracy condition is violated. Otherwise it is not decided.
    /// </summary>
    public FlowVerdict Verdict { get; }

    /// <summary>Supercritical or subcritical, if the doubling is proved.</summary>
    public Criticality Criticality { get; }

    /// <summary>Where the orbit of the doubled period exists, if the doubling is proved.</summary>
    public BifurcationSide Side { get; }

    /// <summary>Why.</summary>
    public string Reason { get; }

    /// <inheritdoc/>
    /// <remarks>A value or point with a long exact form is printed as a decimal number with six places, marked by "about".</remarks>
    public override string ToString() => $"{Short(Value)} (orbit {string.Join(", ", Points.Select(Short))}): {Verdict}, {Criticality}, {Reason}";

    // roots of high degree and nested radicals fill lines; the exact objects stay in Value and Points
    private static string Short(Expression value)
    {
        var text = value.ToString();
        return text.Length <= 40 || !value.GetVariables().IsEmpty
            ? text
            : "about " + value.Evaluate().ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
    }
}

/// <summary>The parameter values at which orbits of one period double.</summary>
public sealed class PeriodDoublingSet
{
    internal PeriodDoublingSet(SolutionStatus status, ImmutableArray<PeriodDoubling> candidates)
        => (Status, Candidates) = (status, candidates);

    /// <summary><see cref="SolutionStatus.Complete"/>: every value with multiplier $-1$ is among <see cref="Candidates"/>.</summary>
    public SolutionStatus Status { get; }

    /// <summary>All values found with multiplier $-1$, whatever their verdict, ascending by orbit.</summary>
    public ImmutableArray<PeriodDoubling> Candidates { get; }

    /// <summary>The proved period doublings.</summary>
    public ImmutableArray<PeriodDoubling> Proved => [.. Candidates.Where(c => c.Verdict == FlowVerdict.Holds)];

    /// <inheritdoc/>
    public override string ToString() => string.Join("; ", Candidates) + $" ({Status})";
}

public sealed partial class IteratedMap
{
    /// <summary>
    /// The values of <paramref name="parameter"/> at which an orbit of period <paramref name="period"/> has multiplier $-1$,
    /// each checked for transversality and a non-zero cubic coefficient.
    /// </summary>
    /// <remarks>
    /// Needs one state, one parameter and orbits in closed form in the parameter: period 1, and periods whose reduced
    /// equation has degree at most 2.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The map has several states or further parameters.</exception>
    /// <exception cref="ArgumentException">The letter is not the parameter of the map.</exception>
    public PeriodDoublingSet PeriodDoublings(VariableExpression parameter, int period = 1)
    {
        ArgumentNullException.ThrowIfNull(parameter);
        if (Parameters.All(p => p.Symbol != parameter.Symbol))
        {
            throw new ArgumentException($"{parameter} is not a parameter of the map.", nameof(parameter));
        }

        if (Dimension != 1 || Parameters.Length != 1)
        {
            throw new InvalidOperationException("Period doublings are found for maps with one state and one parameter; insert the others with With.");
        }

        var r = Parameters[0];
        var orbits = PeriodicOrbits(period);
        var status = orbits.Status;
        var candidates = new List<PeriodDoubling>();
        using (Steps.Suppress())
        {
            var g = Iterates(period)[^1][0];
            var x = States[0];
            var second = Proof.Normal(g.Differentiate(x).Differentiate(x));
            var cubic = Proof.Normal(Expression.Constant(new Rational(1, 2)) * second * second
                + Expression.Constant(new Rational(1, 3)) * second.Differentiate(x));
            foreach (var orbit in orbits.Orbits)
            {
                if (orbit.Multiplier is not { } multiplier)
                {
                    status = SolutionStatus.Partial;
                    continue;
                }

                var above = Proof.Normal(multiplier + Expression.Constant(Rational.One));
                if (Proof.IsZero(above))
                {
                    candidates.Add(new(r, orbit[x], Proof.Zero, null, FlowVerdict.Fails, Criticality.Undecided, BifurcationSide.Undecided,
                        "the multiplier is -1 for every parameter value"));
                    continue;
                }

                if (!above.GetVariables().Contains(r.Name))
                {
                    continue;
                }

                if (Zeros(above, r) is not { } zeros)
                {
                    status = SolutionStatus.Partial;
                    continue;
                }

                var slope = Proof.Normal(multiplier.Differentiate(r));
                foreach (var (value, proved) in zeros)
                {
                    if (Candidate(orbit, value, proved, r, x, slope, cubic) is { } candidate)
                    {
                        candidates.Add(candidate);
                    }
                }
            }
        }

        if (status == SolutionStatus.Partial && candidates.Count == 0)
        {
            status = SolutionStatus.Unknown;
        }

        return new PeriodDoublingSet(status, [.. candidates]);
    }

    // the real zeros of an expression in r with at most one square root; "proved" is false if the sign check of the root failed
    private static List<(Expression Value, bool Proved)>? Zeros(Expression e, VariableExpression r)
    {
        var frame = new Frame(e);
        if (frame.Atoms.Count > 1 || frame.Atoms.Any(a => Frame.Radicand(a) is null) || frame.Quotient(e) is not { } q)
        {
            return null;
        }

        // e = a + b sqrt(c): the zeros are among those of a^2 - b^2 c
        Expression a = frame.Back(q.Num), b = Proof.Zero, norm = a;
        if (frame.Atoms.Count == 1)
        {
            int atom = frame.Ring.Variables.ToList().IndexOf(frame.AtomName(0));
            var (constant, linear) = (
                frame.Ring.Create(q.Num.Terms.Where(t => t.Monomial.Exponents[atom] == 0).Select(t => (t.Monomial, t.Coefficient))),
                frame.Ring.Create(q.Num.Terms.Where(t => t.Monomial.Exponents[atom] == 1)
                    .Select(t => (new Monomial([.. t.Monomial.Exponents.Select((p, i) => i == atom ? 0 : p)]), t.Coefficient))));
            a = frame.Back(constant);
            b = frame.Back(linear);
            norm = a * a - b * b * Frame.Radicand(frame.Atoms[0])!;
        }

        var normalised = Proof.Normal(norm);
        var univariate = new Frame(normalised);
        if (univariate.Atoms.Count > 0 || univariate.Quotient(normalised) is not { } n || n.Num.IsZero
            || univariate.Ring.Variables.Any(name => name != r.Name))
        {
            return null;
        }

        var coefficients = new Rational[n.Num.Terms.Max(t => t.Monomial.Exponents.Sum()) + 1];
        Array.Fill(coefficients, Rational.Zero);
        foreach (var t in n.Num.Terms)
        {
            coefficients[t.Monomial.Exponents.Sum()] = t.Coefficient;
        }

        if (coefficients.Length == 1)
        {
            return [];
        }

        var roots = RealRoots(coefficients, out bool complete);
        if (!complete)
        {
            return null;
        }

        var result = new List<(Expression, bool)>();
        foreach (var (value, _, _) in roots)
        {
            if (frame.Atoms.Count == 0)
            {
                result.Add((value, true));
                continue;
            }

            Expression At(Expression f) => Proof.Tidy(Proof.Normal(f.Substitute(r.Name, value)));
            var (first, factor, under) = (At(a), At(b), At(Frame.Radicand(frame.Atoms[0])!));
            var radicand = Proof.IsZero(under) ? 0 : Proof.Sign(under);
            if (radicand < 0)
            {
                continue;
            }

            int? left = Proof.IsZero(first) ? 0 : Proof.Sign(first);
            int? right = radicand == 0 || Proof.IsZero(factor) ? 0 : Proof.Sign(factor);
            if (left * right is 1)
            {
                continue; // a + b sqrt(c) != 0: the root of the conjugate
            }

            result.Add((value, radicand is not null && (left * right is -1 || (left == 0 && right == 0))));
        }

        return result;
    }

    // null if the orbit does not exist at this value
    private static PeriodDoubling? Candidate(PeriodicOrbit orbit, Expression value, bool proved, VariableExpression r, VariableExpression x,
        Expression slope, Expression cubic)
    {
        Expression At(Expression e) => Proof.Tidy(Proof.Normal(e.Substitute(r.Name, value)));
        foreach (var condition in orbit.Conditions)
        {
            if (condition is not Condition.Relation relation)
            {
                proved = false;
                continue;
            }

            var there = At(relation.Left - relation.Right);
            int? sign = Proof.IsZero(there) ? 0 : Proof.Sign(there);
            bool? holds = relation.Kind switch
            {
                RelationKind.NotEqual => sign is { } s ? s != 0 : null,
                RelationKind.Greater => sign is { } s ? s > 0 : null,
                RelationKind.GreaterOrEqual => sign is { } s ? s >= 0 : null,
                _ => null,
            };
            if (holds == false)
            {
                return null;
            }

            proved &= holds == true;
        }

        var points = orbit[x].Select(At).ToImmutableArray();
        var alpha = At(slope);
        var beta = Proof.Normal(At(cubic).Substitute(x.Name, points[0]));
        int? first = Proof.IsZero(alpha) ? 0 : Proof.Sign(alpha);
        int? second = Proof.IsZero(beta) ? 0 : Proof.Sign(beta);
        var (verdict, reason) = (first, second) switch
        {
            (0, _) => (FlowVerdict.Fails, "the multiplier does not cross -1 transversally"),
            (_, 0) => (FlowVerdict.Fails, "the cubic coefficient vanishes"),
            (not null, not null) when proved => (FlowVerdict.Holds, "multiplier -1, transversal, cubic coefficient not 0"),
            _ => (FlowVerdict.Undecided, "the conditions of a period doubling are not all decided"),
        };
        var criticality = verdict != FlowVerdict.Holds ? Criticality.Undecided
            : second > 0 ? Criticality.Supercritical : Criticality.Subcritical;
        var side = verdict != FlowVerdict.Holds ? BifurcationSide.Undecided
            : first * second < 0 ? BifurcationSide.Above : BifurcationSide.Below;
        return new(value, points, alpha, beta, verdict, criticality, side, reason);
    }
}
