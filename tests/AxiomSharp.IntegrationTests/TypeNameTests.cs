using System.Reflection;
using Xunit;

namespace AxiomSharp.IntegrationTests;

/// <summary>
/// Public types of different namespaces must not share a name: a file that imports both would not compile.
/// </summary>
public class TypeNameTests
{
    // released before this rule
    private static readonly string[] Known =
    [
        "Circle", "Domain", "IDomain`1", "NumericalIntegration", "PredicateExpression", "Rectangle", "RegularPolygon",
        "SpecialFunctions", "Tensor`1", "Triangle",
    ];

    [Fact]
    public void PublicTypeNamesAreUniqueAcrossNamespaces()
    {
        var clashes = Directory
            .GetFiles(AppContext.BaseDirectory, "AxiomSharp*.dll")
            .Select(Path.GetFileNameWithoutExtension)
            .Where(n => !n!.EndsWith("Tests", StringComparison.Ordinal) && n != "AxiomSharp.Analyzers" && n != "AxiomSharp.Generators")
            .SelectMany(n => Assembly.Load(n!).GetExportedTypes())
            .Where(t => !t.IsNested)
            .GroupBy(t => t.Name)
            .Where(g => g.Select(t => t.Namespace).Distinct().Count() > 1 && !Known.Contains(g.Key))
            .Select(g => string.Join(" and ", g.Select(t => t.FullName)))
            .ToList();

        Assert.True(clashes.Count == 0, string.Join(Environment.NewLine, clashes));
    }
}
