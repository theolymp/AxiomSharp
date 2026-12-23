using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace AxiomSharp.Generators;

/// <summary>
/// Gives <c>var x = Var.New();</c> and <c>var x = scope.Variable();</c> the name of the variable they are assigned to:
/// every such call site is intercepted by a generated method that calls the explicit-name overload with <c>"x"</c>.
/// Call sites that are not the initializer of a declaration (or the right side of an assignment) keep the unnamed
/// symbol. Interceptors must be enabled for the namespace <c>AxiomSharp.Generated</c>; the AxiomSharp package does that
/// in its build props, otherwise AXS0006 reports each call site that stays unnamed.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class VariableNameGenerator : IIncrementalGenerator
{
    private const string GeneratedNamespace = "AxiomSharp.Generated";

    private static readonly DiagnosticDescriptor NotEnabled = new(
        "AXS0006",
        "Variable name cannot be captured",
        "'{0}' stays unnamed: interceptors are not enabled for AxiomSharp.Generated (add <InterceptorsNamespaces>$(InterceptorsNamespaces);AxiomSharp.Generated</InterceptorsNamespaces> to the project, or pass the name explicitly)",
        "Usage", DiagnosticSeverity.Warning, isEnabledByDefault: true);

    /// <summary>One intercepted call: which overload, the captured name and where.</summary>
    private sealed record Site(string Kind, string Name, string? ParameterType, int Version, string Data,
        string Path, TextSpan Span, LinePositionSpan Lines, string Call);

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var sites = context.SyntaxProvider
            .CreateSyntaxProvider(
                static (node, _) => node is InvocationExpressionSyntax { ArgumentList.Arguments.Count: <= 1 } inv
                                    && MethodName(inv) is "New" or "Variable" or "Indexed" && DeclaredName(inv) is not null,
                static (ctx, ct) => ToSite(ctx, ct))
            .Where(static s => s is not null)
            .Select(static (s, _) => s!);

        var enabled = context.ParseOptionsProvider.Select(static (o, _) =>
            o.Features.Any(f => (f.Key == "InterceptorsNamespaces" || f.Key == "InterceptorsPreviewNamespaces")
                                && f.Value.Split(';').Any(n => n.Trim() == GeneratedNamespace)));

        context.RegisterSourceOutput(sites.Collect().Combine(enabled), static (spc, input) => Emit(spc, input.Left, input.Right));
    }

    private static string? MethodName(InvocationExpressionSyntax inv) => inv.Expression switch
    {
        MemberAccessExpressionSyntax m => m.Name.Identifier.ValueText,
        _ => null,
    };

    // var x = …;  T x = …;  field/property initializers;  x = …;  this.x = …
    private static string? DeclaredName(InvocationExpressionSyntax inv) => inv.Parent switch
    {
        EqualsValueClauseSyntax { Parent: VariableDeclaratorSyntax d } => d.Identifier.ValueText,
        EqualsValueClauseSyntax { Parent: PropertyDeclarationSyntax p } => p.Identifier.ValueText,
        AssignmentExpressionSyntax { Left: IdentifierNameSyntax id } a when a.Right == inv => id.Identifier.ValueText,
        AssignmentExpressionSyntax { Left: MemberAccessExpressionSyntax ma } a when a.Right == inv => ma.Name.Identifier.ValueText,
        _ => null,
    };

    private static Site? ToSite(GeneratorSyntaxContext ctx, CancellationToken ct)
    {
        var inv = (InvocationExpressionSyntax)ctx.Node;
        if (ctx.SemanticModel.GetSymbolInfo(inv, ct).Symbol is not IMethodSymbol method)
        {
            return null;
        }

        string type = method.ContainingType.ToDisplayString();
        var ps = method.Parameters;
        bool domainOnly = ps.Length == 1 && ps[0].Type.Name == "Domain";
        string kind;
        if (type == "AxiomSharp.Core.Expressions.Var" && method.Name == "New" && method.IsStatic && domainOnly)
        {
            kind = "Var";
        }
        else if (type == "AxiomSharp.Core.Expressions.SymbolScope" && method.Name == "Variable" && !method.IsStatic && (ps.Length == 0 || domainOnly))
        {
            kind = "Scope";
        }
        else if (type == "AxiomSharp.Core.Expressions.SymbolScope" && method.Name == "Indexed" && !method.IsStatic && (ps.Length == 0 || domainOnly))
        {
            kind = "Indexed";
        }
        else
        {
            return null;
        }

        var location = ctx.SemanticModel.GetInterceptableLocation(inv, ct);
        if (location is null)
        {
            return null;
        }

        string? parameterType = ps.Length == 1
            ? ps[0].Type.WithNullableAnnotation(ps[0].NullableAnnotation).ToDisplayString(
                SymbolDisplayFormat.FullyQualifiedFormat.AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier))
            : null;
        var span = inv.GetLocation().GetLineSpan();
        return new Site(kind, DeclaredName(inv)!, parameterType, location.Version, location.Data,
            inv.SyntaxTree.FilePath, inv.Span, span.Span, inv.ToString());
    }

    private static void Emit(SourceProductionContext spc, ImmutableArray<Site> sites, bool enabled)
    {
        if (sites.IsEmpty)
        {
            return;
        }

        if (!enabled)
        {
            foreach (var s in sites)
            {
                spc.ReportDiagnostic(Diagnostic.Create(NotEnabled, Location.Create(s.Path, s.Span, s.Lines), s.Call));
            }

            return;
        }

        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated/> by AxiomSharp.Generators.VariableNameGenerator");
        sb.AppendLine("#nullable enable");
        sb.AppendLine();
        sb.AppendLine("namespace System.Runtime.CompilerServices");
        sb.AppendLine("{");
        sb.AppendLine("    [global::System.AttributeUsage(global::System.AttributeTargets.Method, AllowMultiple = true)]");
        sb.AppendLine("    file sealed class InterceptsLocationAttribute(int version, string data) : global::System.Attribute { }");
        sb.AppendLine("}");
        sb.AppendLine();
        sb.AppendLine("namespace " + GeneratedNamespace);
        sb.AppendLine("{");
        sb.AppendLine("    file static class VariableNameInterceptors");
        sb.AppendLine("    {");
        // one method per (overload, name); several call sites with the same name share it
        foreach (var group in sites.GroupBy(s => (s.Kind, s.Name, s.ParameterType)).Select((g, i) => (g, i)))
        {
            var (key, i) = (group.g.Key, group.i);
            foreach (var s in group.g)
            {
                sb.AppendLine($"        [global::System.Runtime.CompilerServices.InterceptsLocation({s.Version}, \"{s.Data}\")] // {s.Path}({s.Lines.Start.Line + 1})");
            }

            string name = SymbolDisplay.FormatLiteral(key.Name, quote: true);
            string p = key.ParameterType is null ? "" : $", {key.ParameterType} domain";
            string arg = key.ParameterType is null ? "" : ", domain";
            if (key.Kind == "Var")
            {
                sb.AppendLine($"        public static global::AxiomSharp.Core.Expressions.VariableExpression Named{i}({key.ParameterType} domain) => global::AxiomSharp.Core.Expressions.Var.New({name}, domain);");
            }
            else if (key.Kind == "Indexed")
            {
                sb.AppendLine($"        public static global::AxiomSharp.Core.Expressions.SymbolScope.IndexedFamily Named{i}(this global::AxiomSharp.Core.Expressions.SymbolScope scope{p}) => scope.Indexed({name}{(key.ParameterType is null ? "" : ", domain: domain")});");
            }
            else
            {
                sb.AppendLine($"        public static global::AxiomSharp.Core.Expressions.VariableExpression Named{i}(this global::AxiomSharp.Core.Expressions.SymbolScope scope{p}) => scope.Fresh({name}{arg});");
            }
        }
        sb.AppendLine("    }");
        sb.AppendLine("}");
        spc.AddSource("VariableNames.g.cs", sb.ToString());
    }
}

