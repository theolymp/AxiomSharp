using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace AxiomSharp.Analyzers;

/// <summary>
/// Symbol/operation based checks for misuse of exact types (AXS0001 to AXS0005). Everything is keyed on the operation
/// kinds that can host a problem and starts with a cheap type test, so code that never touches AxiomSharp types costs
/// one reference comparison per node.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class AxiomUsageAnalyzer : DiagnosticAnalyzer
{
    /// <summary>Methods that bind or consume free variables: a variable inside their arguments or receiver is not free in the result.</summary>
    private static readonly HashSet<string> Binders = new(StringComparer.Ordinal)
    {
        "Substitute", "Evaluate", "EvaluateStepwise", "Bind", "With", "At", "Is", "Decide", "Solve",
    };

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = ImmutableArray.Create(
        Descriptors.FreeVariable, Descriptors.IntDivision, Descriptors.DoubleLiteral,
        Descriptors.ExprEquality, Descriptors.FunctionString);

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(start =>
        {
            var types = KnownTypes.Resolve(start.Compilation);
            if (!types.HasCore)
            {
                return;
            }

            start.RegisterOperationAction(ctx => AnalyzeCondition(ctx, types, ((IConditionalOperation)ctx.Operation).Condition), OperationKind.Conditional);
            start.RegisterOperationAction(ctx => { if (ctx.Operation is IWhileLoopOperation w) { AnalyzeCondition(ctx, types, w.Condition); } }, OperationKind.Loop);
            start.RegisterOperationAction(ctx => AnalyzeConversion(ctx, types), OperationKind.Conversion);
            start.RegisterOperationAction(AnalyzeFunctionName, OperationKind.ObjectCreation, OperationKind.Invocation);
        });
    }

    // ---- AXS0007: function names as strings -----------------------------------------------------------------------

    private static void AnalyzeFunctionName(OperationAnalysisContext context)
    {
        var (target, arguments) = context.Operation switch
        {
            IObjectCreationOperation { Constructor: { } c } o when c.ContainingType.Name == "FunctionExpression" => (c, o.Arguments),
            IInvocationOperation i when i.TargetMethod is { Name: "Function", ContainingType.Name: "Expression" } => (i.TargetMethod, i.Arguments),
            _ => (null, default),
        };

        // only literals: a constant such as KnownFunctions.Sin is already checked by the compiler
        if (target is null || arguments.Length != 2 || target.ContainingNamespace.ToDisplayString() != "AxiomSharp.Core.Expressions"
            || arguments[0].Value.Syntax is not LiteralExpressionSyntax
            || arguments[0].Value.ConstantValue is not { HasValue: true, Value: string name }
            || !FunctionMembers.ByName.TryGetValue(name, out var member))
        {
            return;
        }

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.FunctionString, context.Operation.Syntax.GetLocation(),
            ImmutableDictionary<string, string?>.Empty.Add("member", member), member, name));
    }

    // ---- AXS0001 / AXS0005: conditions ---------------------------------------------------------------------------

    private static void AnalyzeCondition(OperationAnalysisContext ctx, KnownTypes types, IOperation? condition)
    {
        if (condition is null)
        {
            return;
        }

        var formula = StripToFormula(condition);
        if (formula is not null && types.IsDecidableFormula(formula.Type)
            && ContainsFreeVariable(ctx, types, formula, 0, new HashSet<ILocalSymbol>(SymbolEqualityComparer.Default)))
        {
            ctx.ReportDiagnostic(Diagnostic.Create(Descriptors.FreeVariable, condition.Syntax.GetLocation()));
        }

        if (types.Expression is not null)
        {
            CheckEquality(ctx, types, condition);
        }
    }

    /// <summary>Removes parentheses, implicit conversions and the compiler-inserted <c>operator true/false</c> call.</summary>
    private static IOperation? StripToFormula(IOperation op)
    {
        for (var guard = 0; guard < 16; guard++)
        {
            switch (op)
            {
                case IParenthesizedOperation p: op = p.Operand; break;
                case IUnaryOperation { OperatorKind: UnaryOperatorKind.True or UnaryOperatorKind.False } u: op = u.Operand; break;
                case IConversionOperation { IsImplicit: true, Conversion.IsUserDefined: false } c: op = c.Operand; break;
                default: return op;
            }
        }
        return op;
    }

    private static bool ContainsFreeVariable(OperationAnalysisContext ctx, KnownTypes types, IOperation op, int depth, HashSet<ILocalSymbol> visited)
    {
        switch (op)
        {
            case IInvocationOperation inv:
                if (Binders.Contains(inv.TargetMethod.Name))
                {
                    return false;
                }

                if (IsVariableFactory(inv.TargetMethod, types))
                {
                    return true;
                }

                break;
            case IObjectCreationOperation oc when IsVariableType(oc.Type, types):
                return true;
            case ILocalReferenceOperation lr:
                if (IsVariableType(lr.Type, types))
                {
                    return true;
                }

                if (depth < 4 && visited.Add(lr.Local) && TraceLocal(ctx, types, lr.Local, depth, visited))
                {
                    return true;
                }

                return false;
            case IFieldReferenceOperation or IPropertyReferenceOperation or IParameterReferenceOperation:
                if (IsVariableType(op.Type, types))
                {
                    return true;
                }

                break;
        }

        foreach (var child in op.ChildOperations)
        {
            if (ContainsFreeVariable(ctx, types, child, depth, visited))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsVariableFactory(IMethodSymbol m, KnownTypes types) =>
        KnownTypes.Same(m.ContainingType, types.SymbolScope)
        || (m.Name == "Variable" && KnownTypes.Same(m.ContainingType, types.Expression))
        || (m.Name == "Variables" && KnownTypes.Same(m.ContainingType, types.Expression))
        || (m.Name == "Variable" && KnownTypes.Same(m.ContainingType, types.BooleanExpression));

    private static bool IsVariableType(ITypeSymbol? t, KnownTypes types) =>
        KnownTypes.Derives(t, types.VariableExpression) || KnownTypes.Derives(t, types.BooleanVariable);

    /// <summary>Follows a local to its initialiser (single assignment assumed) to see through <c>var c = x &gt; 1;</c>.</summary>
    private static bool TraceLocal(OperationAnalysisContext ctx, KnownTypes types, ILocalSymbol local, int depth, HashSet<ILocalSymbol> visited)
    {
        foreach (var reference in local.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax(ctx.CancellationToken) is not VariableDeclaratorSyntax { Initializer.Value: { } value })
            {
                continue;
            }

            var model = ctx.Compilation.GetSemanticModel(value.SyntaxTree);
            var init = model.GetOperation(value, ctx.CancellationToken);
            if (init is not null && ContainsFreeVariable(ctx, types, init, depth + 1, visited))
            {
                return true;
            }
        }
        return false;
    }

    private static void CheckEquality(OperationAnalysisContext ctx, KnownTypes types, IOperation op)
    {
        for (var guard = 0; guard < 16; guard++)
        {
            switch (op)
            {
                case IParenthesizedOperation p: op = p.Operand; continue;
                case IUnaryOperation { OperatorKind: UnaryOperatorKind.Not, Type.SpecialType: SpecialType.System_Boolean } u: op = u.Operand; continue;
                case IBinaryOperation { OperatorKind: BinaryOperatorKind.ConditionalAnd or BinaryOperatorKind.ConditionalOr, Type.SpecialType: SpecialType.System_Boolean } b:
                    CheckEquality(ctx, types, b.LeftOperand);
                    op = b.RightOperand;
                    continue;
                case IBinaryOperation { OperatorKind: BinaryOperatorKind.Equals or BinaryOperatorKind.NotEquals } eq
                    when IsExpressionOperand(eq.LeftOperand, types) && IsExpressionOperand(eq.RightOperand, types):
                    ctx.ReportDiagnostic(Diagnostic.Create(Descriptors.ExprEquality, eq.Syntax.GetLocation(), eq.Syntax.ToString()));
                    return;
                default:
                    return;
            }
        }
    }

    private static bool IsExpressionOperand(IOperation operand, KnownTypes types)
    {
        if (operand.ConstantValue.HasValue && operand.ConstantValue.Value is null)
        {
            return false; // == null
        }

        return types.IsExpression(operand.Type);
    }

    // ---- AXS0002 / AXS0003: conversions --------------------------------------------------------------------------

    private static void AnalyzeConversion(OperationAnalysisContext ctx, KnownTypes types)
    {
        var conv = (IConversionOperation)ctx.Operation;
        if (!conv.Conversion.IsUserDefined)
        {
            return;
        }

        var target = conv.Type;
        if (target is null)
        {
            return;
        }

        var operand = conv.Operand;
        while (operand is IParenthesizedOperation p)
        {
            operand = p.Operand;
        }

        if ((KnownTypes.Same(target, types.Rational) || KnownTypes.Same(target, types.Complex) || types.IsExpression(target))
            && operand is IBinaryOperation { OperatorKind: BinaryOperatorKind.Divide } div
            && IsIntegral(div.Type) && IsIntegral(div.LeftOperand.Type) && IsIntegral(div.RightOperand.Type)
            && !DividesEvenly(div))
        {
            var cast = target.Name;
            ctx.ReportDiagnostic(Diagnostic.Create(Descriptors.IntDivision, div.Syntax.GetLocation(),
                ImmutableDictionary<string, string?>.Empty.Add("target", target.ToDisplayString()),
                div.Syntax.ToString(), cast, IntegerDivisionFix.Suggest(div.Syntax, cast)));
            return;
        }

        if ((KnownTypes.Same(target, types.Rational) || KnownTypes.Same(target, types.Complex))
            && operand.Type is { SpecialType: SpecialType.System_Double or SpecialType.System_Single }
            && operand.ConstantValue.HasValue && IsPlainLiteral(operand.Syntax)
            && ToDouble(operand.ConstantValue.Value) is { } d && !IsSmallDyadic(d))
        {
            ctx.ReportDiagnostic(Diagnostic.Create(Descriptors.DoubleLiteral, operand.Syntax.GetLocation(),
                LiteralText(operand.Syntax), target.Name));
        }
    }

    private static bool IsIntegral(ITypeSymbol? t) => t?.SpecialType is
        SpecialType.System_Int16 or SpecialType.System_Int32 or SpecialType.System_Int64 or
        SpecialType.System_UInt16 or SpecialType.System_UInt32 or SpecialType.System_UInt64 or
        SpecialType.System_Byte or SpecialType.System_SByte;

    private static bool DividesEvenly(IBinaryOperation div)
    {
        if (div.LeftOperand.ConstantValue is { HasValue: true, Value: { } l } && div.RightOperand.ConstantValue is { HasValue: true, Value: { } r })
        {
            try
            {
                var rd = Convert.ToDecimal(r, System.Globalization.CultureInfo.InvariantCulture);
                return rd != 0 && Convert.ToDecimal(l, System.Globalization.CultureInfo.InvariantCulture) % rd == 0;
            }
            catch (OverflowException) { }
            catch (InvalidCastException) { }
        }
        return false;
    }

    private static bool IsPlainLiteral(SyntaxNode syntax)
    {
        while (syntax is ParenthesizedExpressionSyntax p)
        {
            syntax = p.Expression;
        }

        return syntax is LiteralExpressionSyntax || syntax is PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.UnaryMinusExpression, Operand: LiteralExpressionSyntax };
    }

    internal static string LiteralText(SyntaxNode syntax)
    {
        while (syntax is ParenthesizedExpressionSyntax p)
        {
            syntax = p.Expression;
        }

        var text = syntax.ToString().Trim();
        var last = text[text.Length - 1];
        if (last is 'd' or 'D' or 'f' or 'F')
        {
            text = text.Substring(0, text.Length - 1);
        }

        return text;
    }

    private static double? ToDouble(object? value) => value switch
    {
        double d => d,
        float f => f,
        _ => null,
    };

    /// <summary>0.5, 0.25, 3.0: exactly representable with a short binary fraction, so nothing is lost.</summary>
    private static bool IsSmallDyadic(double d)
    {
        if (double.IsNaN(d) || double.IsInfinity(d))
        {
            return true;
        }

        var scaled = d * 1024;
        return Math.Abs(d) < 1e12 && scaled == Math.Floor(scaled);
    }
}
