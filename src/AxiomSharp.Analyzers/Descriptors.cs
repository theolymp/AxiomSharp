using Microsoft.CodeAnalysis;

namespace AxiomSharp.Analyzers;

/// <summary>Diagnostic descriptors of the AxiomSharp analyzers (IDs AXS0001 and up).</summary>
internal static class Descriptors
{
    private const string Category = "AxiomSharp.Usage";
    private const string HelpBase = "https://axiomsharp.dev/articles/analyzers.html#";

    public const string FreeVariableCondition = "AXS0001";
    public const string IntegerDivision = "AXS0002";
    public const string InexactDoubleLiteral = "AXS0003";
    // AXS0004 (default(Rational) is not zero) is retired: default(Rational) is 0/1 now. The id is not reused.
    public const string ExpressionEquality = "AXS0005";
    // AXS0006 belongs to the name-capture generator.
    public const string FunctionNameAsString = "AXS0007";

    public static readonly DiagnosticDescriptor FreeVariable = new(
        FreeVariableCondition,
        "Condition with free variables is never true",
        "Condition with free variables is never true; use Evaluate/Solve",
        Category, DiagnosticSeverity.Warning, isEnabledByDefault: true,
        description: "A Condition, Inequality or BooleanExpression is true in an 'if', '?:' or 'while' only when it is closed (has no free variables) and provably holds. A formula that contains a symbol takes the else branch. Bind the symbol (Evaluate, Substitute) or solve the formula.",
        helpLinkUri: HelpBase + FreeVariableCondition.ToLowerInvariant());

    public static readonly DiagnosticDescriptor IntDivision = new(
        IntegerDivision,
        "Integer division converted to an exact type",
        "'{0}' is an integer division (result truncated) before the conversion to {1}; write '{2}'",
        Category, DiagnosticSeverity.Warning, isEnabledByDefault: true,
        description: "int / int is evaluated by the compiler as integer division and only then converted to the exact type. Convert an operand first.",
        helpLinkUri: HelpBase + IntegerDivision.ToLowerInvariant());

    public static readonly DiagnosticDescriptor DoubleLiteral = new(
        InexactDoubleLiteral,
        "Floating-point literal loses exactness",
        "The double literal '{0}' is binary floating point and only approximately converted to {1}; use the decimal literal '{0}m', Rational.Parse(\"{0}\") or new Rational(n, d)",
        Category, DiagnosticSeverity.Info, isEnabledByDefault: true,
        description: "Most decimal fractions (0.1) are not representable as double. A decimal literal (0.1m) converts exactly.",
        helpLinkUri: HelpBase + InexactDoubleLiteral.ToLowerInvariant());

    public static readonly DiagnosticDescriptor ExprEquality = new(
        ExpressionEquality,
        "'==' on expressions is structural equality",
        "'{0}' compares the expression trees structurally and yields a bool; for the equation or condition use '.EqualTo'",
        Category, DiagnosticSeverity.Info, isEnabledByDefault: true,
        description: "'==' on Expression is the record's structural equality (x + 1 == 1 + x is false). The mathematical equation a = b is a.EqualTo(b).",
        helpLinkUri: HelpBase + ExpressionEquality.ToLowerInvariant());

    public static readonly DiagnosticDescriptor FunctionString = new(
        FunctionNameAsString,
        "Known function named by a string",
        "Use Fn.{0} instead of the string \"{1}\"",
        Category, DiagnosticSeverity.Info, isEnabledByDefault: true,
        description: "Every known function has a typed member of Fn, which the compiler checks; a misspelled string only fails at evaluation.",
        helpLinkUri: HelpBase + FunctionNameAsString.ToLowerInvariant());
}
