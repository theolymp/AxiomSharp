using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace AxiomSharp.Docs.Tests;

/// <summary>Code, comments and documentation are English: the API reference is generated from the comments.</summary>
public partial class LanguageTests
{
    // frequent words that are neither English nor part of a name ("von Mangoldt")
    [GeneratedRegex(@"(?<![\w\\-])(und|oder|nicht|für|eine|einer|eines|einem|einen|ist|sind|wird|werden|wurde|über|wenn|auch|nur|sich|kein|keine|keinen|mit|vom|zum|zur|beim|durch|dieser|dieses|sowie|bzw|müssen|können|muss|heißt|siehe|Prüft|Berechnet|Liefert|Erstellt|Gibt|Bildet|Bestimmt|Anzahl|Beispiel|Ergebnis|Lösung|Gleichung|Ableitung|Körper|Zahlen|Menge|Gruppe|Funktionen|Vereinfachte?|Fläche|Umfang|Kreis|Dreieck)(?![\w-])")]
    private static partial Regex GermanWord { get; }

    [Fact]
    public void Code_and_documentation_are_English()
    {
        var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Here())!, "..", ".."));
        var found = new List<string>();
        foreach (var folder in (string[])["src", "docs", "samples", "tests", "benchmarks"])
        {
            foreach (var file in Files(Path.Combine(root, folder)))
            {
                var path = Path.GetRelativePath(root, file).Replace('\\', '/');
                if (Path.GetExtension(file) is not (".cs" or ".md" or ".yml") || path.EndsWith("/LanguageTests.cs"))
                {
                    continue;
                }

                int number = 0;
                foreach (var line in File.ReadLines(file))
                {
                    number++;
                    if (GermanWord.Match(line) is { Success: true } m)
                    {
                        found.Add($"{path}:{number}: {m.Value}");
                    }
                }
            }
        }

        Assert.True(found.Count == 0, string.Join('\n', found));
    }

    // "\tan" or "\frac" written through a tool that reads the escapes leaves a tab or a form feed and broken formulas
    [Fact]
    public void Sources_have_no_control_characters_inside_lines()
    {
        var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Here())!, "..", ".."));
        var found = new List<string>();
        foreach (var file in ((string[])["src", "docs", "samples", "tests", "benchmarks"]).SelectMany(f => Files(Path.Combine(root, f))))
        {
            if (Path.GetExtension(file) is not (".cs" or ".md"))
            {
                continue;
            }

            int number = 0;
            foreach (var line in File.ReadAllText(file).Split('\n'))
            {
                number++;
                var text = line.EndsWith('\r') ? line[..^1] : line;
                if (text.TrimStart(' ', '\t').Any(char.IsControl))
                {
                    found.Add($"{Path.GetRelativePath(root, file)}:{number}");
                }
            }
        }

        Assert.True(found.Count == 0, string.Join('\n', found));
    }

    // without build output and the generated API pages (docs/api), which come from the comments
    private static IEnumerable<string> Files(string folder)
        => Directory.EnumerateFiles(folder).Concat(Directory.EnumerateDirectories(folder).Where(d => Path.GetFileName(d) is not ("obj" or "bin" or "api" or "BenchmarkDotNet.Artifacts")).SelectMany(Files));

    private static string Here([CallerFilePath] string path = "") => path;
}
