using System.Numerics;
using System.Text.RegularExpressions;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Notation;
using AxiomSharp.Core.Solving;
using AxiomSharp.LinearAlgebra;
using AxiomSharp.NumberTheory;
using AxiomSharp.Units.Core;
using AxiomSharp.Units.Quantities;

namespace AxiomSharp.Docs.Tests;

/// <summary>
/// Samples shown in the repository README. <see cref="ReadmeMatchesSamples"/> checks that every README code block
/// marked with <c>&lt;!-- sample: Name --&gt;</c> is identical to the region of the same name below, so the README
/// cannot drift from compiled, tested code.
/// </summary>
public class ReadmeExamples
{
    [Fact]
    public void ExactArithmetic()
    {
        #region ReadmeExact
        var sum = 1.Over(3) + 1.Over(6);                     // 1/2, exactly, not 0.4999…

        // Every syntax gives the same exact value; integers convert implicitly.
        Rational third = (Rational)1 / 3;                     // one Rational operand makes / exact
        Rational half = third + 1.Over(6);                    // fraction shorthand
        Rational parsed = Rational.Parse("1/2");              // from text
        // Careful: `Rational r = 1 / 2;` is C# integer division and gives 0.

        var big = Rational.Pow(2.Over(3), 100);              // exact 100th power, no overflow
        #endregion

        Assert.Equal(sum, half);
        Assert.Equal(sum, parsed);
        Assert.Equal(new Rational(1, 3), third);

        Assert.Equal(new Rational(1, 2), sum);
        Assert.Equal(BigInteger.Pow(2, 100), big.Numerator);
    }

    [Fact]
    public void CalculusSample()
    {
        #region ReadmeCalculus
        var x = Var.New();

        Expression f = Fn.Sin(x) * Fn.Exp(x);   // short for Expression.Sin(x) * Expression.Exp(x)
        Expression g = Fn.Atan2(1, x) + Fn.Tanh(x) * Fn.BesselJ(0, x);   // every known function, no names as strings
        Expression df = f.Differentiate(x);            // e^x·sin x + e^x·cos x
        Expression F = (x * x).Integrate(x);           // x³/3
        Expression G = (x * x).Integrate("x");         // by name works too

        // The Risch algorithm proves that e^(x²) has no elementary antiderivative.
        RischResult gauss = RischIntegration.Integrate(Fn.Exp(x * x), x);   // NotElementary
        #endregion

        Assert.Equal(new Rational(1), df.Evaluate(x.Is(0)));
        Assert.Equal(new Rational(9), F.Evaluate(x.Is(3)));
        Assert.Equal(RischOutcome.NotElementary, gauss.Outcome);
    }

    [Fact]
    public void Solving()
    {
        #region ReadmeSolve
        var x = Var.New();

        var result = (x * x - 5 * x + 6).Solve(x);   // x² − 5x + 6 = 0
        // result.Solutions: 2 and 3, result.IsExact: true
        #endregion

        Assert.True(result.IsExact);
        Assert.Equal(new Rational[] { 2, 3 }, result.Solutions.Select(s => s.Evaluate()).Order().ToArray());
    }

    [Fact]
    public void WorkedSolution()
    {
        #region ReadmeSteps
        var x = Var.New();
        var f = Expression.Sqrt(x * x + 9);

        // Every algorithm reports its steps while a capture is active.
        Solution<Rational> s = Steps.Capture(() => f.EvaluateStepwise(x.Is(4)).Value);
        // s.Value == 5; s.Steps holds each step with its formula, e.g. \sqrt{25}
        #endregion

        Assert.Equal(new Rational(5), s.Value);
        Assert.NotEmpty(s.Steps);
    }

    [Fact]
    public void Typography()
    {
        #region ReadmeTypography
        var x = Var.New();
        var f = Expression.Sqrt(x + 1) / (2 * x);

        string latex = f.ToLatex();       // \frac{\sqrt{x + 1}}{2 x}
        string typst = f.ToTypst();       // frac(sqrt(x + 1), 2 x)
        string mathml = f.ToMathMl();     // <math …><mfrac>…</mfrac></math>, shown by browsers without JavaScript

        // The readers convert between the formats …
        string fromTypst = TypstReader.Parse("sum_(k=1)^n k^2").ToLatex();
        string fromLatex = LatexReader.Parse(@"\frac{a}{b}").ToTypst();          // frac(a, b)

        // … and a worked solution is typeset as a whole.
        string report = Steps.Capture(() => f.EvaluateStepwise(x.Is(3))).Steps.ToTypst();
        #endregion

        Assert.Equal(@"\frac{\sqrt{x + 1}}{2 x}", latex);
        Assert.Equal("frac(sqrt(x + 1), 2 x)", typst);
        Assert.StartsWith("<math", mathml);
        Assert.Equal(@"\sum_{k = 1}^{n}k^{2}", fromTypst);
        Assert.Equal("frac(a, b)", fromLatex);
        Assert.StartsWith("+ ", report);
    }

    [Fact]
    public void Matrices()
    {
        #region ReadmeMatrix
        var a = new Matrix(new Expression[,] { { 2, 1, 1 }, { 1, 3, 2 }, { 1, 0, 0 } });

        Expression det = a.Determinant;   // −1
        Matrix inverse = a.Inverse;       // exact rational entries
        #endregion

        Assert.Equal(new Rational(-1), det.Evaluate());
        Assert.Equal(new Rational(1), (a * inverse)[0, 0].Evaluate());
    }

    [Fact]
    public void UnitConversion()
    {
        #region ReadmeUnits
        var span = Length<double>.FromFeet(100);

        double metres = span.Meters;                                          // 30.48
        double km = Length<double>.FromMiles(1).As(LengthUnit.Kilometer);    // 1.609344
        #endregion

        Assert.Equal(30.48, metres, 12);
        Assert.Equal(1.609344, km, 12);
    }

    [Fact]
    public void Factorisation()
    {
        #region ReadmeNumberTheory
        var n = BigInteger.Parse("1000000016000000063");                 // (10⁹ + 7)(10⁹ + 9)
        Dictionary<BigInteger, int> factors = PrimeNumbers.PrimeFactorization(n);
        #endregion

        Assert.Equal(2, factors.Count);
        Assert.Contains(new BigInteger(1_000_000_007), factors.Keys);
    }

    [Fact]
    public void ReadmeMatchesSamples()
    {
        string root = FindRepositoryRoot();
        string readme = File.ReadAllText(Path.Combine(root, "README.md")).Replace("\r\n", "\n");
        string source = File.ReadAllText(Path.Combine(root, "tests", "AxiomSharp.Docs.Tests", "ReadmeExamples.cs"))
            .Replace("\r\n", "\n");

        var blocks = Regex.Matches(readme, @"<!-- sample: (\w+) -->\n```csharp\n(.*?)\n```", RegexOptions.Singleline);
        Assert.NotEmpty(blocks);
        foreach (Match block in blocks)
        {
            string name = block.Groups[1].Value;
            var region = Regex.Match(source, $@"#region {name}\n(.*?)\n\s*#endregion", RegexOptions.Singleline);
            Assert.True(region.Success, $"README sample '{name}' has no region in ReadmeExamples.cs");
            Assert.Equal(Normalise(region.Groups[1].Value), Normalise(block.Groups[2].Value));
        }
    }

    /// <summary>
    /// The README lists the name of every feature of <c>docs/articles/feature-index.md</c> (one line per module),
    /// so the project is found by the algorithm names people search for. The block between the
    /// <c>features:begin</c>/<c>features:end</c> markers is generated from the index; run the tests with
    /// <c>AXIOM_UPDATE_README=1</c> to rewrite it after the index changed.
    /// </summary>
    [Fact]
    public void ReadmeListsAllFeatures()
    {
        string root = FindRepositoryRoot();
        string readmePath = Path.Combine(root, "README.md");
        string readme = File.ReadAllText(readmePath).Replace("\r\n", "\n");
        string index = File.ReadAllText(Path.Combine(root, "docs", "articles", "feature-index.md")).Replace("\r\n", "\n");

        string expected = FeatureBlock(index);
        var block = Regex.Match(readme, @"<!-- features:begin -->\n.*?<!-- features:end -->", RegexOptions.Singleline);
        Assert.True(block.Success, "README has no <!-- features:begin --> ... <!-- features:end --> block");
        if (block.Value != expected && Environment.GetEnvironmentVariable("AXIOM_UPDATE_README") == "1")
        {
            File.WriteAllText(readmePath, readme.Replace(block.Value, expected));
            return;
        }
        Assert.Equal(expected, block.Value);
    }

    /// <summary>
    /// The package list of the installation page shows the NuGet description of every package, word for word, so the two
    /// cannot drift apart. The analyzers and the generator are not packages of their own.
    /// </summary>
    [Fact]
    public void InstallationPageListsThePackageDescriptions()
    {
        string root = FindRepositoryRoot();
        string page = File.ReadAllText(Path.Combine(root, "docs", "articles", "installation.md"));
        foreach (string project in Directory.GetFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories))
        {
            string name = Path.GetFileNameWithoutExtension(project);
            if (name is "AxiomSharp.Analyzers" or "AxiomSharp.Generators") continue;
            var description = Regex.Match(File.ReadAllText(project), "<Description>([^<]*)</Description>");
            Assert.True(description.Success, $"{name} has no description");
            Assert.Contains($"| `{name}` | {description.Groups[1].Value} |", page);
        }
    }

    /// <summary>
    /// Facts in the README text that change with the repository: the module table and the number of modules follow
    /// <c>docs/modules</c>, and while the version has a pre-release suffix every install command needs <c>--prerelease</c>
    /// (without it NuGet finds no version).
    /// </summary>
    [Fact]
    public void ReadmeTextMatchesTheRepository()
    {
        string root = FindRepositoryRoot();
        string readme = File.ReadAllText(Path.Combine(root, "README.md"));
        string[] modules = Directory.GetFiles(Path.Combine(root, "docs", "modules"), "*.md")
            .Select(f => Path.GetFileNameWithoutExtension(f)!).Where(m => m != "index").ToArray();

        Assert.All(modules, m => Assert.Matches($@"(?m)^\| \[[\w.]+\]\(https://theolymp\.github\.io/AxiomSharp/modules/{Regex.Escape(m)}\.html\) \|", readme));
        Assert.Contains($" {modules.Length} modules:", readme);

        bool isPrerelease = Regex.IsMatch(File.ReadAllText(Path.Combine(root, "src", "Directory.Build.props")), "<VersionSuffix[^>]*>[^<]+</VersionSuffix>");
        string packageReadme = File.ReadAllText(Path.Combine(root, "src", "PACKAGE_README.md"));
        MatchCollection installs = Regex.Matches(readme + "\n" + packageReadme, @"(?m)^dotnet add package .*$");
        Assert.NotEmpty(installs);
        Assert.All(installs, i => Assert.Equal(isPrerelease, i.Value.Contains("--prerelease", StringComparison.Ordinal)));
    }

    private static string FeatureBlock(string index)
    {
        var lines = new List<string>();
        int total = 0;
        foreach (Match section in Regex.Matches(index, @"^## (.+?)\n(.*?)(?=^## |\z)", RegexOptions.Singleline | RegexOptions.Multiline))
        {
            var names = new List<string>();
            string? page = null;
            foreach (Match row in Regex.Matches(section.Groups[2].Value, @"^\| (?!Feature / algorithm|---)(.+?) \| .+? \| (.+?) \|$", RegexOptions.Multiline))
            {
                names.Add(row.Groups[1].Value.Trim());
                page ??= Regex.Match(row.Groups[2].Value, @"\.\./modules/([\w-]+\.md)").Groups[1].Value;
            }
            if (names.Count == 0)
            {
                continue;
            }

            total += names.Count;
            lines.Add($"**[{section.Groups[1].Value.Trim()}](https://theolymp.github.io/AxiomSharp/modules/{page!.Replace(".md", ".html")}):** {string.Join(", ", names)}.");
        }
        return "<!-- features:begin -->\n<details>\n<summary>All " + total + " algorithms and features by name</summary>\n\n"
            + string.Join("\n\n", lines) + "\n\n</details>\n<!-- features:end -->";
    }

    private static string Normalise(string code)
    {
        var lines = code.Split('\n');
        int indent = lines.Where(l => l.Trim().Length > 0).Min(l => l.Length - l.TrimStart().Length);
        return string.Join("\n", lines.Select(l => l.Length >= indent ? l[indent..].TrimEnd() : l.TrimEnd())).Trim();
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
        return dir?.FullName ?? throw new DirectoryNotFoundException("Repository root not found.");
    }
}
