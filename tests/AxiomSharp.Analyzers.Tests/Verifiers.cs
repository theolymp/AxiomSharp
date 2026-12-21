using AxiomSharp.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace AxiomSharp.Analyzers.Tests;

/// <summary>Shared setup: net10.0 reference assemblies plus the AxiomSharp assemblies the test sources use.</summary>
internal static class Setup
{
    private static readonly ReferenceAssemblies Net10 = new(
        "net10.0",
        new PackageIdentity("Microsoft.NETCore.App.Ref", "10.0.15"),
        Path.Combine("ref", "net10.0"));

    private static readonly MetadataReference[] AxiomReferences =
    [
        MetadataReference.CreateFromFile(typeof(AxiomSharp.Core.NumberSystems.Rational).Assembly.Location),
        MetadataReference.CreateFromFile(typeof(AxiomSharp.Logic.BooleanExpression).Assembly.Location),
    ];

    public static void Configure(AnalyzerTest<DefaultVerifier> test)
    {
        test.ReferenceAssemblies = Net10;
        test.TestState.AdditionalReferences.AddRange(AxiomReferences);
    }
}

internal static class Verify
{
    private const string Usings = """
        using AxiomSharp.Core.Expressions;
        using AxiomSharp.Core.NumberSystems;
        using AxiomSharp.Core.Solving;
        using AxiomSharp.Logic;

        """;

    /// <summary>Prefixes the standard usings; the marker lines are counted by the caller via <c>{|AXS…:…|}</c> markup.</summary>
    public static string Source(string body) => Usings + body;

    public static Task Analyzer(string body)
    {
        var test = new CSharpAnalyzerTest<AxiomUsageAnalyzer, DefaultVerifier> { TestCode = Source(body) };
        Setup.Configure(test);
        return test.RunAsync();
    }

    public static Task Fix(string body, string fixedBody)
    {
        var test = new CSharpCodeFixTest<AxiomUsageAnalyzer, AxiomCodeFixProvider, DefaultVerifier>
        {
            TestCode = Source(body),
            FixedCode = Source(fixedBody),
        };
        Setup.Configure(test);
        return test.RunAsync();
    }
}
