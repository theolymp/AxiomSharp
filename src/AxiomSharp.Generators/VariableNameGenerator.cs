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
/// symbol. Calls of methods marked <c>[CapturesName]</c> are intercepted the same way and get the name in their
/// <c>string? name</c> parameter, unless the call passes one. Interceptors must be enabled for the namespace <c>AxiomSharp.Generated</c>; the AxiomSharp package does that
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
        string Path, TextSpan Span, LinePositionSpan Lines, string Call)
    {
        /// <summary>For a method marked [CapturesName]: return type, parameter list and body of the interceptor.</summary>
        public (string Return, string Parameters, string Body)? Method { get; init; }
    }

    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var sites = context.SyntaxProvider
            .CreateSyntaxProvider(
                static (node, _) => node is InvocationExpressionSyntax inv && MethodName(inv) is not null && DeclaredName(inv) is not null,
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

        if (method.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "AxiomSharp.Core.Expressions.CapturesNameAttribute"))
        {
            return ToMethodSite(ctx, inv, method, ct);
        }

        if (inv.ArgumentList.Arguments.Count > 1 || method.Name is not ("New" or "Variable" or "Indexed"))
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

    private static readonly SymbolDisplayFormat TypeFormat = SymbolDisplayFormat.FullyQualifiedFormat.AddMiscellaneousOptions(
        SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    // a non-generic method with a string? name parameter that the call leaves out
    private static Site? ToMethodSite(GeneratorSyntaxContext ctx, InvocationExpressionSyntax inv, IMethodSymbol method, CancellationToken ct)
    {
        var name = method.Parameters.FirstOrDefault(p => p.Name == "name" && p.Type.SpecialType == SpecialType.System_String && p.IsOptional);
        if (name is null || method.IsGenericMethod || method.ContainingType.IsGenericType || method.IsExtensionMethod
            || method.Parameters.Any(p => p.RefKind != RefKind.None || p.IsParams && !p.Type.IsRefLikeType && p.Type is not IArrayTypeSymbol)
            || !ctx.SemanticModel.Compilation.IsSymbolAccessibleWithin(method, ctx.SemanticModel.Compilation.Assembly))
        {
            return null;
        }

        var arguments = inv.ArgumentList.Arguments;
        if (arguments.Where((a, i) => a.NameColon is null ? i == name.Ordinal : a.NameColon.Name.Identifier.ValueText == "name").Any()
            || ctx.SemanticModel.GetInterceptableLocation(inv, ct) is not { } location)
        {
            return null;
        }

        string declared = DeclaredName(inv)!;
        string type = method.ContainingType.ToDisplayString(TypeFormat);
        var parameters = method.Parameters.Select(p => $"{p.Type.ToDisplayString(TypeFormat)} @{p.Name}").ToList();
        if (!method.IsStatic)
        {
            parameters.Insert(0, $"this {type} self");
        }

        string literal = SymbolDisplay.FormatLiteral(declared, quote: true);
        var passed = method.Parameters.Select(p => $"@{p.Name}: {(p.Ordinal == name.Ordinal ? $"@name ?? {literal}" : "@" + p.Name)}");
        string body = $"{(method.IsStatic ? type : "self")}.{method.Name}({string.Join(", ", passed)})";
        var span = inv.GetLocation().GetLineSpan();
        return new Site("Method", declared, null, location.Version, location.Data, inv.SyntaxTree.FilePath, inv.Span, span.Span, inv.ToString())
        {
            Method = (method.ReturnType.ToDisplayString(TypeFormat), string.Join(", ", parameters), body),
        };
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
        sb.AppendLine("    file sealed class InterceptsLocationAttribute : global::System.Attribute");
        sb.AppendLine("    {");
        // the compiler reads the arguments; a primary constructor would report them as unread (CS9113)
        sb.AppendLine("        public InterceptsLocationAttribute(int version, string data) { }");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        sb.AppendLine();
        sb.AppendLine("namespace " + GeneratedNamespace);
        sb.AppendLine("{");
        sb.AppendLine("    file static class VariableNameInterceptors");
        sb.AppendLine("    {");
        // one method per (overload, name); several call sites with the same name share it
        foreach (var group in sites.GroupBy(s => (s.Kind, s.Name, s.ParameterType, s.Method)).Select((g, i) => (g, i)))
        {
            var (key, i) = (group.g.Key, group.i);
            foreach (var s in group.g)
            {
                sb.AppendLine($"        [global::System.Runtime.CompilerServices.InterceptsLocation({s.Version}, \"{s.Data}\")] // {s.Path}({s.Lines.Start.Line + 1})");
            }

            string name = SymbolDisplay.FormatLiteral(key.Name, quote: true);
            string p = key.ParameterType is null ? "" : $", {key.ParameterType} domain";
            string arg = key.ParameterType is null ? "" : ", domain";
            if (key.Method is { } m)
            {
                sb.AppendLine($"        public static {m.Return} Named{i}({m.Parameters}) => {m.Body};");
            }
            else if (key.Kind == "Var")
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

