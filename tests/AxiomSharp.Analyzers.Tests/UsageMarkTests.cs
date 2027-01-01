using System.Reflection;
using AxiomSharp.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace AxiomSharp.Analyzers.Tests;

/// <summary>The mark naming the library, written by <see cref="UsageMarkGenerator"/> into assemblies that use it.</summary>
public class UsageMarkTests
{
    private static CSharpCompilation Compilation(string assembly, string source = "public class C { }") =>
        CSharpCompilation.Create(assembly, [CSharpSyntaxTree.ParseText(source)],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

    private static GeneratorDriver Driver() => CSharpGeneratorDriver.Create(
        [new UsageMarkGenerator().AsSourceGenerator()],
        driverOptions: new GeneratorDriverOptions(IncrementalGeneratorOutputKind.None, trackIncrementalGeneratorSteps: true));

    private static int Marks(Compilation compilation) => compilation.Assembly.GetAttributes().Count(a =>
        a.AttributeClass?.Name == nameof(AssemblyMetadataAttribute)
        && a.ConstructorArguments is [{ Value: "UsesLibrary" }, { Value: "AxiomSharp" }]);

    private static Compilation Generate(CSharpCompilation input)
    {
        Driver().RunGeneratorsAndUpdateCompilation(input, out var output, out var diagnostics);
        Assert.Empty(diagnostics);
        Assert.Empty(output.GetDiagnostics().Where(d => d.Severity >= DiagnosticSeverity.Warning));
        return output;
    }

    [Fact]
    public void MarkIsWrittenOnce() => Assert.Equal(1, Marks(Generate(Compilation("Shop"))));

    [Fact]
    public void NoMarkWithoutTheGenerator() => Assert.Equal(0, Marks(Compilation("Shop")));

    [Theory]
    [InlineData("AxiomSharp")]
    [InlineData("AxiomSharp.Core")]
    public void OwnAssembliesAreNotMarked(string assembly) => Assert.Equal(0, Marks(Generate(Compilation(assembly))));

    [Fact]
    public void AMarkThatIsAlreadyThereIsNotRepeated()
    {
        var input = Compilation("Shop", "[assembly: System.Reflection.AssemblyMetadata(\"UsesLibrary\", \"AxiomSharp\")]");
        Assert.Equal(1, Marks(Generate(input)));
    }

    [Fact]
    public void OutputStaysCachedWhenTheSourceChanges()
    {
        var input = Compilation("Shop");
        var driver = Driver().RunGenerators(input);
        driver = driver.RunGenerators(input.AddSyntaxTrees(CSharpSyntaxTree.ParseText("public class D { }")));

        var outputs = Assert.Single(driver.GetRunResult().Results).TrackedOutputSteps.SelectMany(s => s.Value)
            .SelectMany(s => s.Outputs).ToList();
        Assert.NotEmpty(outputs);
        Assert.All(outputs, o => Assert.Equal(IncrementalStepRunReason.Cached, o.Reason));
    }
}
