using AxiomSharp.Units.Quantities;
namespace AxiomSharp.Circuits;

/// <summary>When a first order response reaches a level.</summary>
/// <param name="Time">$t = \tau \ln(1/r)$ with the fraction $r$ of the swing that is still missing.</param>
/// <param name="TimeConstant">$\tau$.</param>
/// <param name="Conditions">What the letters must satisfy.</param>
public sealed record ThresholdTime(Expression Time, Expression TimeConstant, ImmutableArray<Condition> Conditions)
{
    /// <summary>The time.</summary>
    public override string ToString() => Time.ToString()!;

    /// <summary>The LaTeX form.</summary>
    public string ToLatex() => Time.ToLatex();
}

public sealed partial class TransientSolution
{
    /// <summary>
    /// The exact time at which the voltage of a node with one time constant, $v = v_\infty + (v_0 - v_\infty)e^{-t/\tau}$ (the
    /// response to a step), reaches <paramref name="level"/>; for an RC low-pass and half the step voltage $RC \ln 2$.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <param name="level">A voltage whose fraction of the swing is a number.</param>
    /// <exception cref="NotSupportedException">The response has more than one time constant, or the fraction has letters.</exception>
    /// <exception cref="InvalidOperationException">The level is never reached, or the response does not decay.</exception>
    public ThresholdTime TimeToReach(CircuitNode node, Si<ElectricPotential> level) => TimeToReach(Node(node), level.Value, $"{node}");

    private ThresholdTime TimeToReach(Ratio voltage, Expression level, string what)
    {
        ArgumentNullException.ThrowIfNull(level);
        var (start, final, tau, conditions) = FirstOrder(voltage, what);
        var missing = Fraction(level - final, start - final);
        if (missing <= Rational.Zero || missing > Rational.One)
        {
            throw new InvalidOperationException(
                $"The voltage goes from {start} towards {final} and does not reach {level} at a finite time.");
        }

        var time = missing == Rational.One ? Expression.Constant(Rational.Zero)
            : (tau * Expression.Log(Expression.Constant(Rational.One / missing))).Simplify();
        if (Steps.IsRecording)
        {
            Steps.AddFormula("Step response with one time constant",
                $"v(t) = {final.ToLatex()} + \\left({(start - final).Simplify().ToLatex()}\\right) e^{{-t/\\tau}},\\ \\tau = {tau.ToLatex()}");
            Steps.AddFormula("Time to reach the level", $"t = {time.ToLatex()}");
        }

        return new(time, tau, conditions);
    }

    /// <summary>The time from 10 % to 90 % of the swing of a node with one time constant: $\tau \ln 9$.</summary>
    public ThresholdTime RiseTime(CircuitNode node) => RiseTime(Node(node), $"{node}");

    private ThresholdTime RiseTime(Ratio voltage, string what)
    {
        var (start, final, tau, conditions) = FirstOrder(voltage, what);
        if ((start - final).Simplify().ToString() == "0")
        {
            throw new InvalidOperationException($"The voltage of {what} does not change.");
        }

        return new((tau * Expression.Log(Expression.Constant(new Rational(9)))).Simplify(), tau, conditions);
    }

    private (Expression Start, Expression Final, Expression Tau, ImmutableArray<Condition> Conditions) FirstOrder(Ratio voltage, string what)
    {
        var (impulses, proper, start) = Split(voltage);
        var numerator = Coefficients(proper.Numerator);
        var denominator = Coefficients(proper.Denominator);
        var ring = _system.Ring;
        Ratio Of(List<MultivariatePolynomial<Rational>> p, int i) => i < p.Count ? new Ratio(p[i], ring.One) : _system.Zero;

        // D = d1 s + d0 (towards 0) or D = s (d2 s + d1) (towards n0/d1)
        bool decay = denominator.Count == 2 && numerator.Count <= 1 && !denominator[0].IsZero;
        bool step = denominator.Count == 3 && denominator[0].IsZero && !denominator[1].IsZero && numerator.Count <= 2;
        if (!impulses.IsEmpty || !(decay || step))
        {
            throw new NotSupportedException(
                $"The voltage of {what} is not a response with exactly one time constant; use Voltage and solve numerically.");
        }

        var final = step ? Of(numerator, 0) / Of(denominator, 1) : _system.Zero;
        var time = step ? Of(denominator, 2) / Of(denominator, 1) : Of(denominator, 1) / Of(denominator, 0);
        var tau = time.ToExpression();
        var conditions = Conditions;
        if (tau is ConstantExpression number)
        {
            if (number.Value <= Rational.Zero)
            {
                throw new InvalidOperationException($"The response of {what} grows without limit.");
            }
        }
        else
        {
            conditions = [.. conditions.Append(new Condition.Relation(tau, RelationKind.Greater, Expression.Constant(Rational.Zero)))];
        }

        return (start, final.ToExpression(), tau, conditions);
    }

    // the ratio of two expressions, when it is a number
    private static Rational Fraction(Expression part, Expression whole)
    {
        SymbolIsolation.RequireDistinctNames([part, whole]);
        var letters = part.GetVariables().Union(whole.GetVariables()).Order(StringComparer.Ordinal).ToArray();
        var ring = new MultivariatePolynomialRing(MonomialOrder.Lex, letters.Length == 0 ? ["_"] : letters);
        var (n, d) = MultivariatePolynomials.ToQuotient(ring, part / whole, []);
        var factor = n.IsZero ? Rational.Zero : n.LeadingCoefficient / d.LeadingCoefficient;
        return (n - (d * ring.Constant(factor))).IsZero ? factor
            : throw new NotSupportedException($"The level must be a fixed fraction of the swing, not {part} of {whole}.");
    }
}
