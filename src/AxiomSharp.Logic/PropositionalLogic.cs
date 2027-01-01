#nullable enable

namespace AxiomSharp.Logic;

/// <summary>
/// Provides propositional logic operations and utilities.
/// </summary>
public static partial class PropositionalLogic
{
    /// <summary>
    /// Creates a variable expression.
    /// </summary>
    public static BooleanVariable Variable(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        return new BooleanVariable(name);
    }

    /// <summary>
    /// Creates a constant true expression.
    /// </summary>
    public static BooleanConstant True => BooleanConstant.TrueValue;

    /// <summary>
    /// Creates a constant false expression.
    /// </summary>
    public static BooleanConstant False => BooleanConstant.FalseValue;

    /// <summary>
    /// Creates a NOT expression.
    /// </summary>
    public static NotExpression Not(BooleanExpression operand)
    {
        ArgumentNullException.ThrowIfNull(operand);
        return new NotExpression(operand);
    }

    /// <summary>
    /// Creates an AND expression.
    /// </summary>
    public static AndExpression And(BooleanExpression left, BooleanExpression right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return new AndExpression(left, right);
    }

    /// <summary>
    /// Creates an OR expression.
    /// </summary>
    public static OrExpression Or(BooleanExpression left, BooleanExpression right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return new OrExpression(left, right);
    }

    /// <summary>
    /// Creates an XOR expression.
    /// </summary>
    public static XorExpression Xor(BooleanExpression left, BooleanExpression right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return new XorExpression(left, right);
    }

    /// <summary>
    /// Creates an IMPLIES expression.
    /// </summary>
    public static ImpliesExpression Implies(BooleanExpression antecedent, BooleanExpression consequent)
    {
        ArgumentNullException.ThrowIfNull(antecedent);
        ArgumentNullException.ThrowIfNull(consequent);
        return new ImpliesExpression(antecedent, consequent);
    }

    /// <summary>
    /// Creates an IFF (if and only if) expression.
    /// </summary>
    public static IffExpression Iff(BooleanExpression left, BooleanExpression right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        return new IffExpression(left, right);
    }

    /// <summary>
    /// Creates an AND expression with multiple operands.
    /// </summary>
    public static BooleanExpression AndMultiple(params BooleanExpression[] expressions)
    {
        ArgumentNullException.ThrowIfNull(expressions);
        if (expressions.Length == 0)
        {
            throw new ArgumentException("At least one expression is required.", nameof(expressions));
        }

        return expressions.Aggregate((acc, expr) => And(acc, expr));
    }

    /// <summary>
    /// Creates an OR expression with multiple operands.
    /// </summary>
    public static BooleanExpression OrMultiple(params BooleanExpression[] expressions)
    {
        ArgumentNullException.ThrowIfNull(expressions);
        if (expressions.Length == 0)
        {
            throw new ArgumentException("At least one expression is required.", nameof(expressions));
        }

        return expressions.Aggregate((acc, expr) => Or(acc, expr));
    }

    /// <summary>
    /// Creates a NAND expression (NOT AND).
    /// </summary>
    public static BooleanExpression Nand(BooleanExpression left, BooleanExpression right)
        => Not(And(left, right));

    /// <summary>
    /// Creates a NOR expression (NOT OR).
    /// </summary>
    public static BooleanExpression Nor(BooleanExpression left, BooleanExpression right)
        => Not(Or(left, right));

    /// <summary>
    /// Checks if an expression is a tautology (always true).
    /// </summary>
    public static bool IsTautology(BooleanExpression expression) => SatSolver.FindModel(!expression) is null;

    /// <summary>
    /// Checks if an expression is a contradiction (always false).
    /// </summary>
    public static bool IsContradiction(BooleanExpression expression) => SatSolver.FindModel(expression) is null;

    /// <summary>
    /// Checks if an expression is satisfiable (can be true).
    /// </summary>
    public static bool IsSatisfiable(BooleanExpression expression) => SatSolver.FindModel(expression) is not null;

    /// <summary>
    /// Finds all satisfying assignments for an expression.
    /// </summary>
    public static IEnumerable<IReadOnlyDictionary<string, bool>> FindSatisfyingAssignments(BooleanExpression expression)
    {
        var variables = expression.GetVariables();
        var assignments = GenerateAllAssignments(variables);

        return assignments.Where(assignment => expression.Evaluate(assignment));
    }

    /// <summary>
    /// Checks if two expressions are logically equivalent.
    /// </summary>
    public static bool AreEquivalent(BooleanExpression expr1, BooleanExpression expr2) => SatSolver.FindModel(expr1 ^ expr2) is null;

    /// <summary>
    /// Converts an expression to Conjunctive Normal Form (CNF).
    /// </summary>
    /// <remarks>
    /// Rewriting (<see cref="BooleanNormalForms.ToCNF"/>): the result is equivalent to the input and free of
    /// tautological clauses such as $(p \vee \neg p)$ and of absorbed clauses. For the canonical form from the
    /// truth table use <see cref="BooleanAlgebra.ToCNF(BooleanExpression)"/>, for the minimal one
    /// <see cref="QuineMcCluskey.MinimalCNF(BooleanExpression)"/>.
    /// </remarks>
    public static BooleanExpression ToCNF(BooleanExpression expression) => BooleanNormalForms.ToCNF(expression);

    /// <summary>
    /// Converts an expression to Disjunctive Normal Form (DNF).
    /// </summary>
    public static BooleanExpression ToDNF(BooleanExpression expression)
    {
        var truthTable = GenerateTruthTable(expression);
        var satisfyingRows = truthTable.Where(row => row.Result).ToList();

        if (satisfyingRows.Count == 0)
        {
            return False;
        }

        var terms = satisfyingRows.Select(row =>
        {
            var literals = row.Variables.Select(kvp =>
                kvp.Value ? Variable(kvp.Key) : Not(Variable(kvp.Key)) as BooleanExpression
            ).ToArray();

            return literals.Length == 1 ? literals[0] : AndMultiple(literals);
        }).ToArray();

        return terms.Length == 1 ? terms[0] : OrMultiple(terms);
    }

    /// <summary>
    /// Generates all possible variable assignments for a set of variables, in the order of
    /// <see cref="BooleanAlgebra.GenerateTruthTable(BooleanExpression)"/>: variables sorted by name, the first
    /// variable is the most significant bit of the row index, so the rows count from all-false to all-true.
    /// </summary>
    private static IEnumerable<IReadOnlyDictionary<string, bool>> GenerateAllAssignments(IEnumerable<string> variables)
    {
        var varList = variables.OrderBy(v => v, StringComparer.Ordinal).ToList();
        if (varList.Count > BooleanAlgebra.MaxTruthTableVariables)
        {
            throw new ArgumentException($"A truth table supports at most {BooleanAlgebra.MaxTruthTableVariables} variables, got {varList.Count}.");
        }

        var count = 1 << varList.Count; // 2^n combinations

        for (int i = 0; i < count; i++)
        {
            var assignment = new Dictionary<string, bool>();
            for (int j = 0; j < varList.Count; j++)
            {
                assignment[varList[j]] = ((i >> (varList.Count - 1 - j)) & 1) == 1;
            }
            yield return assignment;
        }
    }

    /// <summary>
    /// Represents a row in a truth table.
    /// </summary>
    /// <param name="Variables">Truth value of every variable in this row.</param>
    /// <param name="Result">Truth value of the expression under <paramref name="Assignment"/>.</param>
    public partial record TruthTableRow(
        IReadOnlyDictionary<string, bool> Variables,
        bool Result
    );

    /// <summary>
    /// Generates a truth table for an expression.
    /// </summary>
    /// <remarks>
    /// Lazy enumeration in the row order of <see cref="BooleanAlgebra.GenerateTruthTable(BooleanExpression)"/> (variables sorted by name, first variable most significant).
    /// </remarks>
    public static IEnumerable<TruthTableRow> GenerateTruthTable(BooleanExpression expression)
    {
        var variables = expression.GetVariables();
        var assignments = GenerateAllAssignments(variables);

        foreach (var assignment in assignments)
        {
            var result = expression.Evaluate(assignment);
            yield return new TruthTableRow(assignment, result);
        }
    }
}
