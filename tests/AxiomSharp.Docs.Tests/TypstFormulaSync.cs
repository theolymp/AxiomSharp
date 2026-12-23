#nullable enable

using System.Text.RegularExpressions;
using AxiomSharp.Core.Notation;
using Xunit;

namespace AxiomSharp.Docs.Tests;

/// <summary>
/// Formulas in the Markdown pages may be written in Typst: <c>&lt;!--typ $x^2$--&gt;</c> (inline) or
/// <c>&lt;!--typ $ x^2 $--&gt;</c> (display, spaces inside the dollars as in Typst), each followed by the LaTeX the
/// page renders. This test checks that every such LaTeX is the conversion of its Typst source; run the tests with
/// <c>AXIOM_UPDATE_DOCS=1</c> to write the LaTeX after adding or changing a Typst formula.
/// </summary>
public class TypstFormulaSync
{
    private static readonly Regex Formula = new(
        @"<!--typ \$(?<typst>.*?)\$-->(?<latex>\n\$\$\n.*?\n\$\$|\$[^$\n]*\$)?",
        RegexOptions.Singleline | RegexOptions.CultureInvariant);

    /// <summary>The LaTeX written after a Typst source: inline <c>$…$</c>, or a display block for <c>$ … $</c>.</summary>
    public static string Generated(string typst)
    {
        var (node, unknown) = TypstReader.Read(typst.Trim());
        Assert.True(unknown.Count == 0, $"unknown Typst names in '{typst}': {string.Join(", ", unknown)}");
        string latex = node.ToLatex();
        bool display = typst.Length > 1 && char.IsWhiteSpace(typst[0]) && char.IsWhiteSpace(typst[^1]);
        return display ? "\n$$\n" + latex + "\n$$" : "$" + latex + "$";
    }

    [Fact]
    public void TypstFormulasMatchTheirLatex()
    {
        string root = FindRepositoryRoot();
        bool update = Environment.GetEnvironmentVariable("AXIOM_UPDATE_DOCS") == "1";
        var stale = new List<string>();
        foreach (var path in Directory.EnumerateFiles(Path.Combine(root, "docs"), "*.md", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(path).Replace("\r\n", "\n");
            if (!text.Contains("<!--typ ", StringComparison.Ordinal))
            {
                continue;
            }

            string synced = Formula.Replace(text, m =>
            {
                string expected = Generated(m.Groups["typst"].Value);
                if (m.Groups["latex"].Value != expected)
                {
                    stale.Add($"{Path.GetRelativePath(root, path)}: {m.Groups["typst"].Value.Trim()}");
                }

                return $"<!--typ ${m.Groups["typst"].Value}$-->" + expected;
            });
            if (update && synced != text)
            {
                File.WriteAllText(path, synced);
            }
        }
        if (!update)
        {
            Assert.True(stale.Count == 0, "LaTeX out of date (run with AXIOM_UPDATE_DOCS=1):\n" + string.Join("\n", stale));
        }
    }

    [Fact]
    public void InlineAndDisplayFollowTypst()
    {
        Assert.Equal("$x^{2}$", Generated("x^2"));
        Assert.Equal("\n$$\n\\frac{a}{b}\n$$", Generated(" a/b "));
    }

    private static string FindRepositoryRoot([System.Runtime.CompilerServices.CallerFilePath] string sourceFile = "")
    {
        // Start at this source file (the build output may live outside the checkout, e.g. with AxiomArtifacts in a worktree).
        var dir = new DirectoryInfo(Path.GetDirectoryName(sourceFile) ?? AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AxiomSharp.slnx")))
        {
            dir = dir.Parent;
        }

        if (dir is null)
        {
            dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "AxiomSharp.slnx")))
            {
                dir = dir.Parent;
            }
        }
        return dir?.FullName ?? throw new InvalidOperationException("repository root not found");
    }
}
