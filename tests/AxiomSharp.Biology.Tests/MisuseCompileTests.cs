using AxiomSharp.Units.Quantities;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace AxiomSharp.Biology.Tests;

public class MisuseCompileTests
{
    [Theory]
    [InlineData("var m = SubstitutionModel.JukesCantor(Rates.Once(4.Days())); var p = m.TransitionMatrix(2.Days());", null)]
    [InlineData("var m = SubstitutionModel.JukesCantor(4.Days());", "CS1503")]
    [InlineData("var m = SubstitutionModel.JukesCantor(Rates.Once(4.Days())); var p = m.TransitionMatrix(Rates.Once(4.Days()));", "CS1503")]
    [InlineData("var s = Epidemic.Sir(4.Days(), Rates.Once(4.Days()));", "CS1503")]
    [InlineData("var l = Ligand.Substrate(4.Days());", "CS1503")]
    [InlineData("var t = Taxon.New(\"a\"); var tree = DescentTree.Join(t.At(1), 2);", "CS1503")]
    [InlineData("var e = MembranePotential.Nernst(Ion.Of(1, 1, 2), 37.Celsius());", null)]
    [InlineData("var e = MembranePotential.Nernst(Ion.Of(1, 1, 2), 37.Kiloohms());", "CS1503")]
    [InlineData("var n = new LeakyNeuron(10.Megaohms(), 1.Nanofarads(), 1, 0); var r = n.Drive(3.Millivolts());", "CS1503")]
    public void WrongKindsDoNotCompile(string statements, string? error)
    {
        var code = "using AxiomSharp.Biology; using AxiomSharp.Units.Quantities; class C { void M() { " + statements + " } }";
        var loaded = new[] { typeof(Taxon), typeof(Core.Expressions.Expression), typeof(Si<>) }.Select(t => t.Assembly.Location);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator).Union(loaded)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create("sample", [CSharpSyntaxTree.ParseText(code)], references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var errors = compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error).Select(d => d.Id).Distinct();

        Assert.Equal(error is null ? [] : [error], errors.ToArray());
    }
}
