using Microsoft.CodeAnalysis;

namespace AxiomSharp.Analyzers;

/// <summary>The AxiomSharp types the analyzers care about, resolved once per compilation.</summary>
internal sealed class KnownTypes
{
    public INamedTypeSymbol? Rational { get; private set; }
    public INamedTypeSymbol? Complex { get; private set; }
    public INamedTypeSymbol? Expression { get; private set; }
    public INamedTypeSymbol? VariableExpression { get; private set; }
    public INamedTypeSymbol? SymbolScope { get; private set; }
    public INamedTypeSymbol? Condition { get; private set; }
    public INamedTypeSymbol? Inequality { get; private set; }
    public INamedTypeSymbol? BooleanExpression { get; private set; }
    public INamedTypeSymbol? BooleanVariable { get; private set; }

    /// <summary>Whether the compilation references AxiomSharp.Core at all (otherwise nothing is registered).</summary>
    public bool HasCore => Rational is not null || Expression is not null;

    public static KnownTypes Resolve(Compilation c)
    {
        var rational = c.GetTypeByMetadataName("AxiomSharp.Core.NumberSystems.Rational");
        var complexOf = c.GetTypeByMetadataName("AxiomSharp.Core.NumberSystems.ComplexOf`1");
        return Create(c, rational, rational is not null ? complexOf?.Construct(rational) : null);
    }

    private static KnownTypes Create(Compilation c, INamedTypeSymbol? rational, INamedTypeSymbol? complex) => new()
    {
        Rational = rational,
        Complex = complex,
        Expression = c.GetTypeByMetadataName("AxiomSharp.Core.Expressions.Expression"),
        VariableExpression = c.GetTypeByMetadataName("AxiomSharp.Core.Expressions.VariableExpression"),
        SymbolScope = c.GetTypeByMetadataName("AxiomSharp.Core.Expressions.SymbolScope"),
        Condition = c.GetTypeByMetadataName("AxiomSharp.Core.Expressions.Condition"),
        Inequality = c.GetTypeByMetadataName("AxiomSharp.Core.Solving.Inequality"),
        BooleanExpression = c.GetTypeByMetadataName("AxiomSharp.Logic.BooleanExpression"),
        BooleanVariable = c.GetTypeByMetadataName("AxiomSharp.Logic.BooleanVariable"),
    };

    /// <summary>Types with <c>operator true/false</c> that are decided only for closed formulas.</summary>
    public bool IsDecidableFormula(ITypeSymbol? t) =>
        t is not null && (Derives(t, Condition) || Same(t, Inequality) || Derives(t, BooleanExpression));

    public bool IsExpression(ITypeSymbol? t) => t is not null && Expression is not null && Derives(t, Expression);

    public static bool Same(ITypeSymbol? a, ITypeSymbol? b) =>
        a is not null && b is not null && SymbolEqualityComparer.Default.Equals(a, b);

    public static bool Derives(ITypeSymbol? t, ITypeSymbol? baseType)
    {
        if (baseType is null)
        {
            return false;
        }

        for (var cur = t; cur is not null; cur = cur.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(cur, baseType))
            {
                return true;
            }
        }

        return false;
    }
}
