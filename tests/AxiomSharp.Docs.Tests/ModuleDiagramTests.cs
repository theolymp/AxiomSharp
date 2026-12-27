using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace AxiomSharp.Docs.Tests;

/// <summary>Keeps the module dependency diagram of the architecture page in step with the project files.</summary>
public class ModuleDiagramTests
{
    // Not modules: the meta-package references everything; analyzers and generator are build tools.
    private static readonly string[] NotShown = ["AxiomSharp", "AxiomSharp.Analyzers", "AxiomSharp.Generators"];

    private static string Here([CallerFilePath] string path = "") => path;

    [Fact]
    public void DiagramMatchesProjectReferences()
    {
        var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Here())!, "..", ".."));
        var references = Directory.GetDirectories(Path.Combine(root, "src"))
            .Select(directory => Path.GetFileName(directory))
            .Where(project => !NotShown.Contains(project))
            .ToDictionary(Short, project => Regex
                .Matches(File.ReadAllText(Path.Combine(root, "src", project, project + ".csproj")), @"<ProjectReference Include=""[^""]*?([\w.]+)\.csproj""")
                .Select(match => Short(match.Groups[1].Value))
                .ToHashSet());

        var page = File.ReadAllText(Path.Combine(root, "docs", "articles", "architecture.md"));
        var diagram = Regex.Match(page, @"## Module dependencies.*?```mermaid(.*?)```", RegexOptions.Singleline).Groups[1].Value;
        var drawn = references.Keys.ToDictionary(module => module, _ => new HashSet<string>());
        var shown = new HashSet<string>();
        foreach (var line in diagram.Split('\n').Select(l => Regex.Replace(l, @"\[[^\]]*\]", "").Trim()).Where(l => l.Length > 0 && !l.StartsWith("graph ")))
        {
            var sides = line.Split("-->");
            var from = Nodes(sides[0]);
            shown.UnionWith(from);
            if (sides.Length == 1)
            {
                continue;
            }

            foreach (var target in Nodes(sides[1]))
            {
                shown.Add(target);
                foreach (var source in from)
                {
                    Assert.True(references[target].Contains(source), $"{source} --> {target}: {target} has no reference to {source}");
                    drawn[target].Add(source);
                }
            }
        }

        Assert.Equal(references.Keys.Order(), shown.Order());

        // Edges may be left out only if a chain of arrows implies them.
        foreach (var module in references.Keys)
        {
            var needed = Closure(references, module).Order();
            Assert.True(needed.SequenceEqual(Closure(drawn, module).Order()), $"dependencies of {module}: {string.Join(", ", needed)}");
        }
    }

    // Node ids of the diagram: the project name without the prefix; "Conversion" stands for NumberSystems.Conversion.
    private static string Short(string project) => project.Replace("AxiomSharp.", "").Replace("NumberSystems.", "");

    private static string[] Nodes(string side) => side.Split('&', StringSplitOptions.TrimEntries);

    private static HashSet<string> Closure(Dictionary<string, HashSet<string>> graph, string module)
    {
        var seen = new HashSet<string>();
        var pending = new Stack<string>(graph[module]);
        while (pending.TryPop(out var next))
        {
            if (seen.Add(next))
            {
                foreach (var further in graph[next])
                {
                    pending.Push(further);
                }
            }
        }

        return seen;
    }
}
