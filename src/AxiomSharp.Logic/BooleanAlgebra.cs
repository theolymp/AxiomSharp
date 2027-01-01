using System.Collections.Immutable;
using AxiomSharp.Core.Expressions;

namespace AxiomSharp.Logic;

/// <summary>
/// Boolean algebra operations and laws.
/// Implements propositional logic with truth tables and normal forms
/// </summary>
public static class BooleanAlgebra
{
    /// <summary>Largest number of variables for which a truth table is built ($2^{30}$ rows would not fit in memory anyway).</summary>
    public const int MaxTruthTableVariables = 24;

    /// <summary>
    /// Generates a truth table for the given Boolean expression
    /// </summary>
    /// <remarks>
    /// Variables are sorted by name; row $i$ assigns the bits of $i$ to the variables with the first variable most significant.
    /// The table has $2^n$ rows for $n$ variables, so the cost is exponential in the number of variables.
    /// </remarks>
    public static TruthTable GenerateTruthTable(BooleanExpression expression)
    {
        var variables = expression.GetVariables().OrderBy(v => v, StringComparer.Ordinal).ToList();
        if (variables.Count > MaxTruthTableVariables)
        {
            throw new ArgumentException($"A truth table supports at most {MaxTruthTableVariables} variables, got {variables.Count}.");
        }

        var numRows = 1 << variables.Count;
        var rows = new List<TruthTableRow>(numRows);

        for (int i = 0; i < numRows; i++)
        {
            var assignment = new Dictionary<string, bool>(variables.Count);
            for (int j = 0; j < variables.Count; j++)
            {
                assignment[variables[j]] = ((i >> (variables.Count - 1 - j)) & 1) == 1;
            }

            var result = expression.Evaluate(assignment);
            rows.Add(new TruthTableRow(assignment, result));
            if (Steps.IsRecording)
            {
                TraceRow(expression, variables, assignment, i, result);
            }
        }

        return new TruthTable(variables, rows, expression);
    }

    /// <summary>Records one truth table row: the assignment, the value of every compound subexpression, the result.</summary>
    private static void TraceRow(BooleanExpression expression, List<string> variables, Dictionary<string, bool> assignment, int row, bool result)
    {
        var parts = new List<string>();
        var seen = new HashSet<BooleanExpression>();
        void Visit(BooleanExpression e)
        {
            switch (e)
            {
                case NotExpression n: Visit(n.Operand); break;
                case AndExpression a: Visit(a.Left); Visit(a.Right); break;
                case OrExpression o: Visit(o.Left); Visit(o.Right); break;
                case XorExpression x: Visit(x.Left); Visit(x.Right); break;
                case ImpliesExpression i: Visit(i.Antecedent); Visit(i.Consequent); break;
                case IffExpression i: Visit(i.Left); Visit(i.Right); break;
                default: return; // variables, constants and opaque nodes are not listed
            }
            if (seen.Add(e) && !ReferenceEquals(e, expression))
            {
                parts.Add($@"{BooleanNormalForms.ToLatex(e)} = {(e.Evaluate(assignment) ? 1 : 0)}");
            }
        }
        Visit(expression);
        var values = string.Join(", ", variables.Select(v => $"{v} = {(assignment[v] ? 1 : 0)}"));
        var inner = parts.Count > 0 ? string.Join(@";\; ", parts) + @";\; " : "";
        Steps.AddFormula($"Row {row}: {values}", $@"{inner}{BooleanNormalForms.ToLatex(expression)} = {(result ? 1 : 0)}", "truth table");
    }

    /// <summary>
    /// Checks if an expression is a tautology (always true)
    /// </summary>
    public static bool IsTautology(BooleanExpression expression) => SatSolver.FindModel(!expression) is null;

    /// <summary>
    /// Checks if an expression is a contradiction (always false)
    /// </summary>
    public static bool IsContradiction(BooleanExpression expression) => SatSolver.FindModel(expression) is null;

    /// <summary>
    /// Checks if an expression is satisfiable (can be true)
    /// </summary>
    public static bool IsSatisfiable(BooleanExpression expression) => SatSolver.FindModel(expression) is not null;

    /// <summary>
    /// Converts expression to Disjunctive Normal Form (DNF) - sum of products
    /// Based on min-terms from truth table
    /// </summary>
    /// <remarks>
    /// Canonical DNF $\bigvee_{\text{rows with } f = 1} \bigwedge \text{literals}$ (one min-term per true row); returns $\bot$ for an unsatisfiable expression.
    /// </remarks>
    public static BooleanExpression ToDNF(BooleanExpression expression)
    {
        var truthTable = GenerateTruthTable(expression);
        var variables = truthTable.Variables;
        var trueRows = truthTable.Rows.Where(row => row.Result).ToList();

        if (trueRows.Count == 0)
        {
            return BooleanExpression.False;
        }

        var minTerms = trueRows.Select(row =>
        {
            var literals = variables.Select(var =>
                row.Assignment[var]
                    ? BooleanExpression.Variable(var)
                    : BooleanExpression.Variable(var).Not()
            );

            return literals.Aggregate((a, b) => a.And(b));
        });

        return minTerms.Aggregate((a, b) => a.Or(b));
    }

    /// <summary>
    /// Converts expression to Conjunctive Normal Form (CNF) - product of sums
    /// Based on max-terms from truth table
    /// </summary>
    /// <remarks>
    /// Canonical CNF $\bigwedge_{\text{rows with } f = 0} \bigvee \text{negated literals}$ (one max-term per false row); returns $\top$ for a tautology.
    /// </remarks>
    public static BooleanExpression ToCNF(BooleanExpression expression)
    {
        var truthTable = GenerateTruthTable(expression);
        var variables = truthTable.Variables;
        var falseRows = truthTable.Rows.Where(row => !row.Result).ToList();

        if (falseRows.Count == 0)
        {
            return BooleanExpression.True;
        }

        var maxTerms = falseRows.Select(row =>
        {
            var literals = variables.Select(var =>
                row.Assignment[var]
                    ? BooleanExpression.Variable(var).Not()
                    : BooleanExpression.Variable(var)
            );

            return literals.Aggregate((a, b) => a.Or(b));
        });

        return maxTerms.Aggregate((a, b) => a.And(b));
    }

    /// <summary>
    /// Applies Boolean algebra laws for simplification
    /// Implements: Commutative, Associative, Distributive, De Morgan, etc.
    /// </summary>
    public static BooleanExpression ApplyAlgebraicLaws(BooleanExpression expression)
    {
        return expression switch
        {
            // Identity laws: p ∧ TRUE = p, p ∨ FALSE = p
            AndExpression(var left, BooleanConstant(true)) => ApplyAlgebraicLaws(left),
            AndExpression(BooleanConstant(true), var right) => ApplyAlgebraicLaws(right),
            OrExpression(var left, BooleanConstant(false)) => ApplyAlgebraicLaws(left),
            OrExpression(BooleanConstant(false), var right) => ApplyAlgebraicLaws(right),

            // Annihilation laws: p ∧ FALSE = FALSE, p ∨ TRUE = TRUE
            AndExpression(_, BooleanConstant(false)) => BooleanExpression.False,
            AndExpression(BooleanConstant(false), _) => BooleanExpression.False,
            OrExpression(_, BooleanConstant(true)) => BooleanExpression.True,
            OrExpression(BooleanConstant(true), _) => BooleanExpression.True,

            // Idempotent laws: p ∧ p = p, p ∨ p = p
            AndExpression(var left, var right) when left.Equals(right) => ApplyAlgebraicLaws(left),
            OrExpression(var left, var right) when left.Equals(right) => ApplyAlgebraicLaws(left),

            // Complement laws: p ∧ ¬p = FALSE, p ∨ ¬p = TRUE
            AndExpression(var p, NotExpression(var notP)) when p.Equals(notP) => BooleanExpression.False,
            AndExpression(NotExpression(var notP), var p) when p.Equals(notP) => BooleanExpression.False,
            OrExpression(var p, NotExpression(var notP)) when p.Equals(notP) => BooleanExpression.True,
            OrExpression(NotExpression(var notP), var p) when p.Equals(notP) => BooleanExpression.True,

            // Double negation: ¬¬p = p
            NotExpression(NotExpression(var p)) => ApplyAlgebraicLaws(p),

            // De Morgan's laws: ¬(p ∧ q) = ¬p ∨ ¬q, ¬(p ∨ q) = ¬p ∧ ¬q
            NotExpression(AndExpression(var left, var right)) =>
                ApplyAlgebraicLaws(left.Not()).Or(ApplyAlgebraicLaws(right.Not())),
            NotExpression(OrExpression(var left, var right)) =>
                ApplyAlgebraicLaws(left.Not()).And(ApplyAlgebraicLaws(right.Not())),

            // Recursively apply to subexpressions
            AndExpression(var left, var right) =>
                ApplyAlgebraicLaws(left).And(ApplyAlgebraicLaws(right)),
            OrExpression(var left, var right) =>
                ApplyAlgebraicLaws(left).Or(ApplyAlgebraicLaws(right)),
            NotExpression(var operand) =>
                ApplyAlgebraicLaws(operand).Not(),
            ImpliesExpression(var left, var right) =>
                ApplyAlgebraicLaws(left).Implies(ApplyAlgebraicLaws(right)),
            IffExpression(var left, var right) =>
                ApplyAlgebraicLaws(left).Iff(ApplyAlgebraicLaws(right)),
            XorExpression(var left, var right) =>
                ApplyAlgebraicLaws(left).Xor(ApplyAlgebraicLaws(right)),

            _ => expression
        };
    }
}

/// <summary>
/// Represents a row in a truth table
/// </summary>
/// <param name="Assignment">Truth value of every variable in this row.</param>
/// <param name="Result">Truth value of the expression under <paramref name="Assignment"/>.</param>
public partial record TruthTableRow(IReadOnlyDictionary<string, bool> Assignment, bool Result);

/// <summary>
/// Represents a complete truth table for a Boolean expression
/// </summary>
/// <param name="Variables">The sorted variable names of the expression.</param>
/// <param name="Rows">All $2^n$ rows in binary counting order.</param>
/// <param name="Expression">The expression the table was generated for.</param>
public record TruthTable(
    IReadOnlyList<string> Variables,
    IReadOnlyList<TruthTableRow> Rows,
    BooleanExpression Expression)
{
    /// <summary>
    /// Returns a formatted string representation of the truth table
    /// </summary>
    public override string ToString()
    {
        var sb = new System.Text.StringBuilder();

        // Header
        foreach (var variable in Variables)
        {
            sb.Append($"{variable,4} ");
        }
        sb.AppendLine($"{"Result",6}");

        // Separator
        sb.AppendLine(new string('-', Variables.Count * 5 + 6));

        // Rows
        foreach (var row in Rows)
        {
            foreach (var variable in Variables)
            {
                var value = row.Assignment[variable];
                sb.Append($"{(value ? "1" : "0"),4} ");
            }
            sb.AppendLine($"{(row.Result ? "1" : "0"),6}");
        }

        return sb.ToString();
    }
}
