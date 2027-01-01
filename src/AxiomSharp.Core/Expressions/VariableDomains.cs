#nullable enable

using System.Collections.Immutable;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using GuardInfo = AxiomSharp.Core.Expressions.Guard;

namespace AxiomSharp.Core.Expressions;

/// <summary>A value given to a variable is outside its domain or violates a required guard.</summary>
public sealed class ValueOutsideDomainException : ArgumentException
{
    /// <summary>Creates the exception.</summary>
    public ValueOutsideDomainException(Symbol symbol, Rational value, string violated)
        : base($"{symbol} = {value} is not allowed: {violated} is violated.")
    {
        Symbol = symbol;
        Value = value;
        Violated = violated;
    }

    /// <summary>The variable.</summary>
    public Symbol Symbol { get; }

    /// <summary>The rejected value.</summary>
    public Rational Value { get; }

    /// <summary>The violated domain or guard.</summary>
    public string Violated { get; }
}

public partial record VariableExpression
{
    /// <summary>The declared domain of the symbol (dynamic if none).</summary>
    public Domain Domain => Symbol.Domain;

    /// <summary>
    /// The domain with everything known: declared domain, <c>Require</c>/<c>Assume</c> guards of the symbol and ambient
    /// assumptions (<see cref="Assumptions.That"/>).
    /// </summary>
    public Domain EffectiveDomain => Assumptions.DomainOf(Symbol);

    /// <summary>The guards attached to the symbol, including sensible defaults (each has a reason and can be removed).</summary>
    public ImmutableArray<GuardInfo> Guards => Symbol.Guards;

    /// <summary>
    /// Attaches a guard to the symbol and returns the variable: <c>n.Guard(n =&gt; n &lt;= 6, "toolbox has six slots")</c>.
    /// The guard belongs to the symbol (identity), so it holds everywhere the variable is used.
    /// </summary>
    /// <exception cref="InvalidOperationException">The variable is a shared by-name variable (use a <see cref="SymbolScope"/>).</exception>
    public VariableExpression Guard(Func<VariableExpression, Condition> condition, string reason, GuardStrength strength = GuardStrength.Require)
        => Guard(condition(this), reason, strength);

    /// <summary>Attaches a guard to the symbol and returns the variable, see <see cref="Guard(Func{VariableExpression, Condition}, string, GuardStrength)"/>.</summary>
    public VariableExpression Guard(Condition condition, string reason, GuardStrength strength = GuardStrength.Require)
    {
        Symbol.AddGuard(new GuardInfo(condition, reason, strength));
        return this;
    }

    /// <summary>The condition that a yes-or-no variable (<see cref="Domain.Binary"/>) is 1.</summary>
    /// <exception cref="InvalidOperationException">The domain of the variable is not $\{0, 1\}$.</exception>
    public Condition IsTrue() => Domain.Equals(Domain.Binary) ? EqualTo(1)
        : throw new InvalidOperationException($"'{this}' is not a yes-or-no variable; create it with scope.Binary(out ...).");

    /// <summary>The condition that a yes-or-no variable is 0.</summary>
    public static Condition operator !(VariableExpression a) => a.IsTrue() == Condition.False ? Condition.True : a.EqualTo(0);

    /// <summary>Both yes-or-no variables are 1.</summary>
    public static Condition operator &(VariableExpression a, VariableExpression b) => a.IsTrue() & b.IsTrue();

    /// <summary>The yes-or-no variable is 1 and the condition holds.</summary>
    public static Condition operator &(VariableExpression a, Condition b) => a.IsTrue() & b;

    /// <summary>The condition holds and the yes-or-no variable is 1.</summary>
    public static Condition operator &(Condition a, VariableExpression b) => a & b.IsTrue();

    /// <summary>At least one of the yes-or-no variables is 1.</summary>
    public static Condition operator |(VariableExpression a, VariableExpression b) => a.IsTrue() | b.IsTrue();

    /// <summary>The yes-or-no variable is 1 or the condition holds.</summary>
    public static Condition operator |(VariableExpression a, Condition b) => a.IsTrue() | b;

    /// <summary>The condition holds or the yes-or-no variable is 1.</summary>
    public static Condition operator |(Condition a, VariableExpression b) => a | b.IsTrue();

    /// <summary>If the yes-or-no variable is 1, the condition holds: <c>open.Implies(x &lt;= 5)</c>.</summary>
    public Condition Implies(Condition other) => !this | other;

    /// <summary>If this yes-or-no variable is 1, the other one is 1.</summary>
    public Condition Implies(VariableExpression other) => !this | other.IsTrue();
    /// <summary>A <see cref="GuardStrength.Require"/> guard: solutions violating it are discarded, evaluation outside it fails.</summary>
    public VariableExpression Require(Func<VariableExpression, Condition> condition, string reason = "")
        => Guard(condition, reason, GuardStrength.Require);

    /// <summary>A <see cref="GuardStrength.Assume"/> guard: used for simplification and solving, results record that they depend on it.</summary>
    public VariableExpression Assume(Func<VariableExpression, Condition> condition, string reason = "")
        => Guard(condition, reason, GuardStrength.Assume);

    /// <summary>A <see cref="GuardStrength.Expect"/> guard: a plausibility check, a violation is only a warning.</summary>
    public VariableExpression Expect(Func<VariableExpression, Condition> condition, string reason = "")
        => Guard(condition, reason, GuardStrength.Expect);

    /// <summary>Removes the guards with this reason (for example the default "lengths are non-negative").</summary>
    public VariableExpression WithoutGuard(string reason)
    {
        Symbol.RemoveGuards(g => g.Reason == reason);
        return this;
    }

    /// <summary>Removes the sensible defaults derived from the meaning of the symbol (<see cref="GuardInfo.IsDefault"/>).</summary>
    public VariableExpression WithoutDefaultGuards()
    {
        Symbol.RemoveGuards(g => g.IsDefault);
        return this;
    }

    /// <summary>Removes all guards of the symbol.</summary>
    public VariableExpression WithoutGuards()
    {
        Symbol.RemoveGuards(_ => true);
        return this;
    }
}

/// <summary>A condition under which an expression or a solution is defined, with the reason.</summary>
/// <param name="Condition">What must hold.</param>
/// <param name="Reason">Why it is needed ("denominator", "argument of sqrt", "domain of x").</param>
public sealed record Requirement(Condition Condition, string Reason)
{
    /// <inheritdoc/>
    public override string ToString() => Reason.Length == 0 ? Condition.ToString() : $"{Condition} ({Reason})";
}

public abstract partial record Expression
{
    /// <summary>
    /// The conditions under which the expression is defined, derived from its parts ($1/x$: $x \ne 0$; $\sqrt{x-1}$:
    /// $x \ge 1$; $\ln x$: $x &gt; 0$). Conditions already guaranteed by the known ranges of the symbols are left out;
    /// the rest is what a result has to state.
    /// </summary>
    /// <param name="real">Real-valued reading (square roots and logarithms need non-negative / positive arguments).
    /// With <c>false</c> (complex reading) only denominators and the zero of the logarithm remain.</param>
    public ImmutableArray<Requirement> DefinitionConditions(bool real = true)
    {
        var found = new List<Requirement>();
        DefinitionAnalysis.Collect(this, real, found);
        var result = ImmutableArray.CreateBuilder<Requirement>();
        foreach (var r in found)
        {
            var c = r.Condition.Simplify();
            if (c is Condition.Constant { Value: true })
            {
                continue;
            }

            var q = new Requirement(c, r.Reason);
            if (!result.Any(x => x.Condition.Equals(c)))
            {
                result.Add(q);
            }
        }
        return result.ToImmutable();
    }

    /// <summary>
    /// Where the expression is defined as a function of one variable: the conditions on that variable alone, intersected
    /// with the variable's known domain. Conditions that involve other symbols stay in <see cref="DefinitionConditions"/>.
    /// </summary>
    public IntervalSet DefinitionDomain(VariableExpression variable)
    {
        var set = variable.EffectiveDomain.Range;
        foreach (var r in DefinitionConditions(variable.EffectiveDomain.IsReal || variable.Domain.IsDynamic))
        {
            var syms = r.Condition.Symbols;
            if (syms.Count == 1 && syms[0] == variable.Symbol && r.Condition.ToIntervals(variable) is { } s)
            {
                set = set.Intersect(s);
            }
        }
        return set;
    }

    /// <summary>
    /// A proven superset of the values the expression can take ("range", Wertebereich), from the known ranges of its
    /// symbols; <c>null</c> if it is not known to be real. $x^2$ for real $x$ is $[0, \infty)$.
    /// </summary>
    public IntervalSet? Range => Assumptions.RangeOf(this);
}

internal static class DefinitionAnalysis
{
    public static void Collect(Expression e, bool real, List<Requirement> into)
    {
        switch (e)
        {
            case DivideExpression d:
                into.Add(new(d.Right.NotEqualTo(0), "denominator"));
                break;
            case PowerExpression { Exponent: ConstantExpression { Value: var k } } p:
                if (k.IsNegative)
                {
                    into.Add(new(p.Base.NotEqualTo(0), "negative power"));
                }
                else if (!k.IsInteger && real)
                {
                    into.Add(new(p.Base >= 0, "root"));
                }

                break;
            case PowerExpression p when real:
                into.Add(new(p.Base > 0, "power with variable exponent"));
                break;
            case FunctionExpression f:
                switch (f.FunctionName.ToLowerInvariant())
                {
                    case "sqrt" when real: into.Add(new(f.Argument >= 0, "argument of sqrt")); break;
                    case "ln" or "log" or "log10" or "lg" or "log2" or "ld" or "lb" when real: into.Add(new(f.Argument > 0, $"argument of {f.FunctionName}")); break;
                    case "ln" or "log" or "log10" or "lg" or "log2" or "ld" or "lb": into.Add(new(f.Argument.NotEqualTo(0), $"argument of {f.FunctionName}")); break;
                    case "arcsin" or "asin" or "arccos" or "acos" when real:
                        into.Add(new(f.Argument.IsIn(-1, 1), $"argument of {f.FunctionName}")); break;
                    case "lambertw" when real: into.Add(new(f.Argument >= -(Expression.Constant(Rational.One) / Expression.E), "argument of lambertw")); break;
                    case "lambertwm" when real:
                        into.Add(new(f.Argument >= -(Expression.Constant(Rational.One) / Expression.E), "argument of lambertwm"));
                        into.Add(new(f.Argument < 0, "argument of lambertwm")); break;
                }
                break;
        }
        foreach (var c in e.GetChildren())
        {
            Collect(c, real, into);
        }
    }
}
