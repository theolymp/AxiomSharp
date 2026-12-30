namespace AxiomSharp.Analyzers.Tests;

// Every test compiles a small program against the real AxiomSharp assemblies; {|AXS000n:...|} marks where the diagnostic must appear.
public class FreeVariableConditionTests
{
    [Fact]
    public Task FreeVariableInIf_Warns() => Verify.Analyzer("""
        class C
        {
            void M()
            {
                var x = Expression.Variable("x");
                if ({|AXS0001:x > 1|}) { }
            }
        }
        """);

    [Fact]
    public Task FreeVariableThroughLocalCondition_Warns() => Verify.Analyzer("""
        class C
        {
            int M()
            {
                var scope = new SymbolScope();
                var x = scope.Variable("x");
                var c = x < 3;
                return {|AXS0001:c|} ? 1 : 0;
            }
        }
        """);

    [Fact]
    public Task FreeVariableInWhile_Warns() => Verify.Analyzer("""
        class C
        {
            void M(VariableExpression x)
            {
                while ({|AXS0001:x.EqualTo(2)|}) { }
            }
        }
        """);

    [Fact]
    public Task InequalityAndBooleanExpression_Warn() => Verify.Analyzer("""
        class C
        {
            void M(VariableExpression x, BooleanExpression p)
            {
                Inequality ineq = new Inequality(x, InequalityKind.Less, 3);
                if ({|AXS0001:ineq|}) { }
                if ({|AXS0001:p & BooleanExpression.Variable("q")|}) { }
            }
        }
        """);

    [Fact]
    public Task ClosedFormula_NoWarning() => Verify.Analyzer("""
        class C
        {
            void M()
            {
                if (Expression.Pi < 4) { }
                if (Expression.Sqrt(2).EqualTo(Expression.Sqrt(2))) { }
                Expression two = 2;
                var c = two > 1;
                if (c) { }
            }
        }
        """);

    [Fact]
    public Task SubstitutedVariable_NoWarning() => Verify.Analyzer("""
        class C
        {
            void M()
            {
                var v = Expression.Variable("x");
                if ((v > 1).Substitute("x", 2)) { }
            }
        }
        """);

    [Fact]
    public Task PlainBool_NoWarning() => Verify.Analyzer("""
        class C
        {
            void M(Expression a, int n)
            {
                if (n > 1) { }
                while (n-- > 0) { }
            }
        }
        """);
}

public class IntegerDivisionTests
{
    [Fact]
    public Task Rational_Warns_AndFixes() => Verify.Fix(
        """
        class C { Rational R = {|AXS0002:1 / 2|}; }
        """,
        """
        class C { Rational R = (Rational)1 / 2; }
        """);

    [Fact]
    public Task Expression_NonLiteralOperands_Fix() => Verify.Fix(
        """
        class C { Expression M(int a, int b) => {|AXS0002:a / b|}; }
        """,
        """
        class C { Expression M(int a, int b) => (Expression)a / b; }
        """);

    [Fact]
    public Task NegativeLeft_IsParenthesised() => Verify.Fix(
        """
        class C { Rational R = {|AXS0002:-1 / 3|}; }
        """,
        """
        class C { Rational R = (Rational)(-1) / 3; }
        """);

    [Fact]
    public Task ExactDivision_NoWarning() => Verify.Analyzer("""
        class C { Rational R = 6 / 3; }
        """);

    [Fact]
    public Task AlreadyExact_NoWarning() => Verify.Analyzer("""
        class C { Rational R = (Rational)1 / 2; Expression E = new Rational(1, 2); double D = 1 / 2; Integer I = 7 / 2; }
        """);
}

public class DoubleLiteralTests
{
    [Fact]
    public Task Rational_FromInexactLiteral_Info() => Verify.Fix(
        """
        class C { Rational R = {|AXS0003:0.1|}; }
        """,
        """
        class C { Rational R = 0.1m; }
        """);

    [Fact]
    public Task NegativeLiteral_Info() => Verify.Analyzer("""
        class C { Rational R = {|AXS0003:-0.3|}; }
        """);

    [Fact]
    public Task ExactDyadic_NoDiagnostic() => Verify.Analyzer("""
        class C { Rational A = 0.5; Rational B = 0.25; Rational C0 = 2.0; Rational D = 0.1m; }
        """);
}

public class ExpressionEqualityTests
{
    [Fact]
    public Task EqualsInIf_Info_AndFixes() => Verify.Fix(
        """
        class C { bool M(Expression x) { if ({|AXS0005:x == 2|}) return true; return false; } }
        """,
        """
        class C { bool M(Expression x) { if (x.EqualTo(2)) return true; return false; } }
        """);

    [Fact]
    public Task NotEqualsAndSwappedLiteral_Fix() => Verify.Fix(
        """
        class C { bool N(Expression x) { while ({|AXS0005:2 != x|}) { } return false; } }
        """,
        """
        class C { bool N(Expression x) { while (!x.EqualTo(2)) { } return false; } }
        """);

    [Fact]
    public Task NullCheckAndPlainBool_NoDiagnostic() => Verify.Analyzer("""
        class C { bool M(Expression x, int n) { if (x == null) return false; if (n == 2) return true; return x is null; } }
        """);
}

public class FunctionNameTests
{
    [Fact]
    public Task StringName_Info_AndFixes() => Verify.Fix(
        """
        class C
        {
            Expression M(Expression x) => {|AXS0007:new FunctionExpression("tanh", x)|};
            Expression N(Expression x) => {|AXS0007:Expression.Function("arsinh", x)|};
        }
        """,
        """
        class C
        {
            Expression M(Expression x) => Fn.Tanh(x);
            Expression N(Expression x) => Fn.Asinh(x);
        }
        """);

    [Fact]
    public Task OtherNames_NoDiagnostic() => Verify.Analyzer("""
        class C
        {
            const string Sine = "sin";
            object M(Expression x) => (new FunctionExpression("sqrt", x), new FunctionExpression("arctan", x),
                new FunctionExpression("mine", x), new FunctionExpression(Sine, x));
        }
        """);
}
