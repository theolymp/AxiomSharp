using System.Linq;
using System.Collections.Immutable;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Simplification;

namespace AxiomSharp.Analyzers;

/// <summary>Code fixes for AXS0002 (cast an operand), AXS0003 (decimal literal), AXS0005 (<c>.EqualTo</c>)
/// and AXS0007 (member of <c>Fn</c>).</summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AxiomCodeFixProvider)), Shared]
public sealed class AxiomCodeFixProvider : CodeFixProvider
{

    /// <inheritdoc/>
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(
        Descriptors.IntegerDivision, Descriptors.InexactDoubleLiteral, Descriptors.ExpressionEquality,
        Descriptors.FunctionNameAsString);

    /// <inheritdoc/>
    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    /// <inheritdoc/>
    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        if (root is null)
        {
            return;
        }

        foreach (var diagnostic in context.Diagnostics)
        {
            var node = root.FindNode(diagnostic.Location.SourceSpan, getInnermostNodeForTie: true);
            switch (diagnostic.Id)
            {
                case Descriptors.IntegerDivision when node.FirstAncestorOrSelf<BinaryExpressionSyntax>() is { } div:
                    {
                        var target = diagnostic.Properties.TryGetValue("target", out var t) ? t! : "global::AxiomSharp.Core.NumberSystems.Rational";
                        var title = "Convert the left operand first: " + IntegerDivisionFix.Suggest(div, SimpleName(target));
                        context.RegisterCodeFix(CodeAction.Create(title,
                            ct => ReplaceAsync(context.Document, div, IntegerDivisionFix.Build(div, target), ct), title), diagnostic);
                        break;
                    }
                case Descriptors.InexactDoubleLiteral:
                    {
                        var literal = node as ExpressionSyntax ?? node.FirstAncestorOrSelf<ExpressionSyntax>();
                        if (literal is null)
                        {
                            break;
                        }

                        var text = AxiomUsageAnalyzer.LiteralText(literal);
                        var title = "Use the exact decimal literal " + text + "m";
                        context.RegisterCodeFix(CodeAction.Create(title,
                            ct => ReplaceAsync(context.Document, literal, SyntaxFactory.ParseExpression(text + "m").WithTriviaFrom(literal), ct), title), diagnostic);
                        break;
                    }
                case Descriptors.FunctionNameAsString when diagnostic.Properties.TryGetValue("member", out var member):
                    {
                        var call = node.FirstAncestorOrSelf<ExpressionSyntax>(e => e is BaseObjectCreationExpressionSyntax or InvocationExpressionSyntax);
                        var arguments = call switch
                        {
                            BaseObjectCreationExpressionSyntax { Initializer: null } o => o.ArgumentList,
                            InvocationExpressionSyntax i => i.ArgumentList,
                            _ => null,
                        };
                        // named arguments may be out of order
                        if (call is null || arguments is null || arguments.Arguments.Count != 2 || arguments.Arguments.Any(a => a.NameColon is not null))
                        {
                            break;
                        }

                        var replacement = SyntaxFactory.InvocationExpression(Qualified("global::AxiomSharp.Core.Expressions.Fn." + member),
                            SyntaxFactory.ArgumentList(SyntaxFactory.SingletonSeparatedList(arguments.Arguments[1].WithoutTrivia())))
                            .WithTriviaFrom(call);
                        var title = "Use Fn." + member;
                        context.RegisterCodeFix(CodeAction.Create(title,
                            ct => ReplaceAsync(context.Document, call, replacement, ct), Descriptors.FunctionNameAsString), diagnostic);
                        break;
                    }
                case Descriptors.ExpressionEquality when node.FirstAncestorOrSelf<BinaryExpressionSyntax>() is { } eq:
                    {
                        var fixedNode = EqualToFix.Build(eq);
                        if (fixedNode is null)
                        {
                            break;
                        }

                        const string title = "Use .EqualTo (equation instead of structural equality)";
                        context.RegisterCodeFix(CodeAction.Create(title,
                            ct => ReplaceAsync(context.Document, eq, fixedNode, ct), title), diagnostic);
                        break;
                    }
            }
        }
    }

    internal static ExpressionSyntax Qualified(string name) =>
        SyntaxFactory.ParseExpression(name).WithAdditionalAnnotations(Simplifier.Annotation, Simplifier.AddImportsAnnotation);

    private static string SimpleName(string display)
    {
        var i = display.LastIndexOf('.');
        return i < 0 ? display : display.Substring(i + 1);
    }

    private static async Task<Document> ReplaceAsync(Document document, SyntaxNode old, SyntaxNode replacement, CancellationToken ct)
    {
        var root = await document.GetSyntaxRootAsync(ct).ConfigureAwait(false);
        return root is null ? document : document.WithSyntaxRoot(root.ReplaceNode(old, replacement));
    }
}

internal static class IntegerDivisionFix
{
    /// <summary>Display text for the diagnostic message: <c>(Rational)1 / 2</c>.</summary>
    public static string Suggest(SyntaxNode division, string castType)
    {
        if (division is not BinaryExpressionSyntax b)
        {
            return division.ToString();
        }

        return "(" + castType + ")" + Operand(b.Left) + " / " + b.Right.ToString().Trim();
    }

    /// <summary>The replacement tree; the cast type is qualified and simplified by the code-fix engine.</summary>
    public static SyntaxNode Build(BinaryExpressionSyntax division, string targetDisplay)
    {
        var typeName = SyntaxFactory.ParseTypeName(targetDisplay.StartsWith("global::") ? targetDisplay : "global::" + targetDisplay)
            .WithAdditionalAnnotations(Simplifier.Annotation, Simplifier.AddImportsAnnotation);
        var left = IsPrimary(division.Left) ? division.Left.WithoutTrivia() : SyntaxFactory.ParenthesizedExpression(division.Left.WithoutTrivia());
        var cast = SyntaxFactory.CastExpression(typeName, left);
        return division.WithLeft(cast).WithTriviaFrom(division);
    }

    private static string Operand(ExpressionSyntax e) => IsPrimary(e) ? e.ToString().Trim() : "(" + e.ToString().Trim() + ")";

    private static bool IsPrimary(ExpressionSyntax e) => e is LiteralExpressionSyntax or IdentifierNameSyntax or MemberAccessExpressionSyntax
        or InvocationExpressionSyntax or ElementAccessExpressionSyntax or ParenthesizedExpressionSyntax;
}

internal static class EqualToFix
{
    /// <summary><c>a == b</c> to <c>a.EqualTo(b)</c> (<c>!a.EqualTo(b)</c> for <c>!=</c>); a literal left side is swapped to the right.</summary>
    public static ExpressionSyntax? Build(BinaryExpressionSyntax eq)
    {
        var left = eq.Left;
        var right = eq.Right;
        if (IsLiteral(left))
        {
            if (IsLiteral(right))
            {
                return null;
            }

            (left, right) = (right, left);
        }
        var receiver = left is IdentifierNameSyntax or MemberAccessExpressionSyntax or InvocationExpressionSyntax or ElementAccessExpressionSyntax or ParenthesizedExpressionSyntax
            ? left.WithoutTrivia()
            : SyntaxFactory.ParenthesizedExpression(left.WithoutTrivia());
        var call = SyntaxFactory.InvocationExpression(
            SyntaxFactory.MemberAccessExpression(SyntaxKind.SimpleMemberAccessExpression, receiver, SyntaxFactory.IdentifierName("EqualTo")),
            SyntaxFactory.ArgumentList(SyntaxFactory.SingletonSeparatedList(SyntaxFactory.Argument(right.WithoutTrivia()))));
        ExpressionSyntax result = eq.IsKind(SyntaxKind.NotEqualsExpression)
            ? SyntaxFactory.PrefixUnaryExpression(SyntaxKind.LogicalNotExpression, call)
            : call;
        return result.WithTriviaFrom(eq);
    }

    private static bool IsLiteral(ExpressionSyntax e) =>
        e is LiteralExpressionSyntax || e is PrefixUnaryExpressionSyntax { Operand: LiteralExpressionSyntax };
}
