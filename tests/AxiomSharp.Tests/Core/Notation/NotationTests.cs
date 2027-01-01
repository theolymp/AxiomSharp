#nullable enable

using System.Diagnostics;
using System.Xml.Linq;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Notation;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Tests.Core.Notation;

public class NotationTests
{
    private static readonly Expression X = Expression.Variable("x");
    private static readonly Expression Y = Expression.Variable("y");

    // Expressions covering every branch of the expression → tree builder.
    private static IEnumerable<Expression> Expressions()
    {
        yield return X * X + 2 * X - 3;
        yield return (X + 1) / 2;
        yield return Expression.Sqrt(X + 1);
        yield return Expression.Pow(X, new Rational(1, 3));
        yield return Expression.Sin(X) * Expression.Cos(X + Y);
        yield return Expression.Exp(-X);
        yield return new FunctionExpression("ln", Expression.Abs(X));
        yield return Expression.Pow(X + 1, 2) - Expression.Pow(Y, -1);
        yield return -(X + Y) * Expression.Pi;
        yield return Expression.Constant(new Rational(-3, 4)) * X;
        yield return new FunctionExpression("floor", X / 2);
        yield return new FunctionExpression("arsinh", X);
        yield return new FunctionExpression("gamma", X + 1);
        yield return Expression.Variable("alpha") + Expression.Variable("x_1");
    }

    // Hand-written LaTeX of the kind used in worked solutions and module ToLatex() methods.
    public static readonly string[] Latex =
    [
        @"\frac{a}{b} + \sqrt[3]{x^{2}}",
        @"\sum_{k=0}^{n} \binom{n}{k} x^{k} = (1 + x)^{n}",
        @"\int_{0}^{\infty} e^{-x^{2}} \, dx = \frac{\sqrt{\pi}}{2}",
        @"\lim_{x \to 0} \frac{\sin x}{x} = 1",
        @"\begin{pmatrix} 1 & 2 \\ 3 & 4 \end{pmatrix}",
        @"\det\begin{vmatrix} a & b \\ c & d \end{vmatrix} = ad - bc",
        @"f(x) = \begin{cases} x & x \ge 0 \\ -x & x < 0 \end{cases}",
        @"\forall \varepsilon > 0 \; \exists \delta > 0 : |x - a| < \delta \Rightarrow |f(x) - f(a)| < \varepsilon",
        @"A \cup B = \{x \mid x \in A \lor x \in B\}",
        @"\mathbf{v} \cdot \mathbf{w} = \|\mathbf{v}\| \, \|\mathbf{w}\| \cos \varphi",
        @"\nabla \times \vec{F} = \hat{n}",
        @"\left\lfloor \frac{n}{2} \right\rfloor \equiv a \pmod{m}",
        @"\mathbb{R}^{n} \to \mathbb{R}, \quad x \mapsto \operatorname{tr}(x)",
        @"\text{Step 1: } x_{1,2} = \frac{-b \pm \sqrt{b^{2} - 4ac}}{2a}",
        @"P(A \mid B) = \tfrac{P(A \cap B)}{P(B)}",
        @"\overline{z} = a - bi, \; \langle u, v \rangle \ne 0, \; n! \approx \sqrt{2 \pi n}",
        @"\begin{aligned} y' &= 2x \\ y &= x^{2} + C \end{aligned}",
        @"a \not\in B, \; \mathcal{L}\{f\}(s) = \int_{0}^{\infty} f(t) e^{-st} \, dt",
    ];

    [Fact]
    public void ExpressionLatexIsUnchanged()
    {
        // Byte-identical to the former string-based formatter (worked solutions and tests depend on it).
        Assert.Equal(@"2 x - 3", (2 * X - 3).ToLatex());
        Assert.Equal(@"\frac{x + 1}{2}", ((X + 1) / 2).ToLatex());
        Assert.Equal(@"\sin x \cdot \cos\left(x + y\right)", (Expression.Sin(X) * Expression.Cos(X + Y)).ToLatex());
        Assert.Equal(@"\lfloor \frac{x}{2} \rfloor", new FunctionExpression("floor", X / 2).ToLatex());
        Assert.Equal(@"\operatorname{arsinh} x", new FunctionExpression("arsinh", X).ToLatex());
    }

    [Fact]
    public void ExpressionTypstAndMathMl()
    {
        // frac(a, b) is Typst's fraction; parentheses come from the tree, not from the writer.
        Assert.Equal("frac(x + 1, 2)", ((X + 1) / 2).ToTypst());
        Assert.Equal("sin x dot.op cos (x + y)", (Expression.Sin(X) * Expression.Cos(X + Y)).ToTypst());
        Assert.Equal("sqrt(x + 1)", Expression.Sqrt(X + 1).ToTypst());
        Assert.Equal(@"op(""arsinh"") x", new FunctionExpression("arsinh", X).ToTypst());
        Assert.Equal("<math xmlns=\"http://www.w3.org/1998/Math/MathML\"><mfrac><mrow><mi>x</mi><mo>+</mo><mn>1</mn></mrow><mn>2</mn></mfrac></math>",
            ((X + 1) / 2).ToMathMl());
    }

    [Fact]
    public void ReaderRoundTripsItsOwnLatex()
    {
        // Reading the written LaTeX again gives the same tree: the reader understands everything the writer emits.
        foreach (var latex in Latex.Concat(Expressions().Select(e => e.ToLatex())))
        {
            var (tree, unknown) = LatexReader.Read(latex);
            Assert.True(unknown.Count == 0, $"{latex}: unknown {string.Join(", ", unknown)}");
            Assert.Equal(tree.ToLatex(), LatexReader.Parse(tree.ToLatex()).ToLatex());
        }
    }

    [Fact]
    public void ReaderKnowsEveryCommandTheLibraryEmits()
    {
        // Every LaTeX control word in a string literal of src/ (doc comments excluded) must be understood by the reader,
        // so every module ToLatex() also has a Typst and a MathML form. Single letters are C#/regex escapes (\n, \d).
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "AxiomSharp.slnx")))
        {
            root = root.Parent;
        }

        if (root is null)
        {
            return;
        }

        var commands = Directory.EnumerateFiles(Path.Combine(root.FullName, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .SelectMany(File.ReadLines)
            .Where(l => !l.TrimStart().StartsWith("//", StringComparison.Ordinal))
            .SelectMany(l => System.Text.RegularExpressions.Regex.Matches(l, @"\\?\\([a-zA-Z]{2,})").Select(m => m.Groups[1].Value))
            .Where(c => !IsCSharpOrRegexEscape(c))
            .ToHashSet(StringComparer.Ordinal);
        Assert.True(commands.Count > 100, $"only {commands.Count} commands found");   // the scan itself works
        var unknown = commands.Where(c => LatexReader.Read($"\\{c}{{a}}{{b}}").Unknown.Count > 0
                                         && LatexReader.Read($"\\begin{{{c}}} a \\end{{{c}}}").Unknown.Count > 0)
            .Order(StringComparer.Ordinal).ToList();
        Assert.True(unknown.Count == 0, "unknown to LatexReader: " + string.Join(" ", unknown));
    }

    // C# escapes in normal strings that happen to be followed by letters (\u00B7, \x41).
    private static bool IsCSharpOrRegexEscape(string c) => c[0] is 'u' or 'x' && c.Skip(1).All(char.IsAsciiHexDigit);

    [Fact]
    public void UnknownCommandsAreKeptAsText()
    {
        // Limitation (docs/modules/core.md): the reader covers the library's LaTeX only; macros are not expanded.
        var (tree, unknown) = LatexReader.Read(@"\foo x + 1");
        Assert.Equal(["foo"], unknown);
        Assert.Contains("foo", tree.ToTypst());              // shown as text, not dropped
    }

    [Fact]
    public void MathMlIsWellFormed()
    {
        XNamespace ns = "http://www.w3.org/1998/Math/MathML";
        foreach (var node in AllTrees())
        {
            var ml = node.ToMathMl(display: true);
            var doc = XDocument.Parse(ml);
            Assert.Equal(ns + "math", doc.Root!.Name);
        }
    }

    [Fact]
    public void TypstCompiles()
    {
        // Validated with the Typst compiler when it is installed (CI installs it; locally it is optional).
        if (Environment.GetEnvironmentVariable("AXIOM_NOTATION_DUMP") is { Length: > 0 } dump)   // for reviewing the output
        {
            File.WriteAllLines(dump, AllTrees().SelectMany(t => new[] { t.ToLatex(), t.ToTypst(), t.ToMathMl(), "" }));
        }

        var typst = FindTypst();
        if (typst is null)
        {
            return;
        }

        var trees = AllTrees().ToList();
        var dir = Directory.CreateTempSubdirectory("axiom-typst");
        try
        {
            var lines = trees.Select(t => "$ " + t.ToTypst() + " $")
                .Concat(NamedTypstSymbols().Select(n => "$ a " + n + " b $")).ToList();   // every symbol name exists
            var source = Path.Combine(dir.FullName, "formulas.typ");
            File.WriteAllLines(source, lines);
            var psi = new ProcessStartInfo(typst, ["compile", source, Path.Combine(dir.FullName, "out.pdf")])
            { RedirectStandardError = true, RedirectStandardOutput = true };
            using var p = Process.Start(psi)!;
            string err = p.StandardError.ReadToEnd();
            p.WaitForExit();
            Assert.True(p.ExitCode == 0, err + "\n" + string.Join("\n", lines.Select((l, i) => $"{i + 1}: {l}")));
        }
        finally { dir.Delete(true); }
    }

    // Typst names the writer uses for single symbols (output differs from the character itself).
    private static IEnumerable<string> NamedTypstSymbols() =>
        Enumerable.Range(0x80, 0x2C00 - 0x80).Select(c => ((char)c).ToString())
            .Select(c => new MathIdentifier(c).ToTypst()).Where(t => t.Length > 1 && t.All(ch => ch < 0x80));

    private static IEnumerable<MathNode> AllTrees() =>
        Expressions().Select(e => e.ToMathNode()).Concat(Latex.Select(LatexReader.Parse));

    private static string? FindTypst()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var candidates = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator)
            .Append(Path.Combine(home, ".cargo", "bin"))
            .SelectMany(d => new[] { Path.Combine(d, "typst"), Path.Combine(d, "typst.exe") });
        return candidates.FirstOrDefault(File.Exists);
    }

    // Reading the writer's own Typst gives a tree that writes the same Typst again, without unknown names.
    [Fact]
    public void TypstRoundTrips()
    {
        var typst = Latex.Select(l => LatexReader.Parse(l).ToTypst()).Concat(Expressions().Select(e => e.ToTypst()));
        Assert.All(typst, t =>
        {
            var (node, unknown) = TypstReader.Read(t);
            Assert.Empty(unknown);
            Assert.Equal(t, node.ToTypst());
        });
    }

    // Hand-written Typst as a docs author would type it; the expected LaTeX is the standard spelling of each construct.
    [Theory]
    [InlineData("(a+1)/b", @"\frac{a + 1}{b}")]
    [InlineData("x^(2n) + a_(i j)", @"x^{2n} + a_{ij}")]
    [InlineData("sum_(k=1)^n k^2", @"\sum_{k = 1}^{n}k^{2}")]
    [InlineData("integral_a^b f(x) dif x", @"\int_{a}^{b}f(x)\,\mathrm{d}x")]
    [InlineData("lim_(x -> 0) sin(x)/x = 1", @"\lim_{x \to 0}\frac{\sin(x)}{x} = 1")]
    [InlineData("alpha <= beta != gamma", @"\alpha \le \beta \ne \gamma")]
    [InlineData("x in RR, bold(v) dot.op bold(w)", @"x \in \mathbb{R}, \mathbf{v} \cdot \mathbf{w}")]
    [InlineData("root(3, x) + sqrt(y)", @"\sqrt[3]{x} + \sqrt{y}")]
    [InlineData("op(\"Var\")(X)", @"\operatorname{Var}(X)")]
    [InlineData("mat(1, 2; 3, 4)", @"\begin{pmatrix}1 & 2 \\ 3 & 4\end{pmatrix}")]
    [InlineData("abs(x) \" if \" x > 0", @"|x|\text{ if }x \gt 0")]
    public void TypstReadsAsLatex(string typst, string latex)
    {
        var (node, unknown) = TypstReader.Read(typst);
        Assert.Empty(unknown);
        Assert.Equal(latex, node.ToLatex());
    }

    [Fact]
    public void UnknownTypstNamesAreReported()
    {
        var (node, unknown) = TypstReader.Read("foo + 1");
        Assert.Equal(["foo"], unknown);
        Assert.Contains("foo", node.ToLatex());
    }

    [Fact]
    public void Negative_coefficient_after_a_sign_merges_into_it()
    {
        // x - (-2)y reads x + 2y, and x + (-2)y reads x - 2y: no doubled sign
        var y = Expression.Variable("y");
        Assert.Equal("x + 2 y", new SubtractExpression(X, new MultiplyExpression(Expression.Constant(-2), y)).ToLatex());
        Assert.Equal("x - 2 y", new AddExpression(X, new MultiplyExpression(Expression.Constant(-2), y)).ToLatex());
    }

    [Fact]
    public void Negation_parenthesizes_only_sums_and_leading_minus()
    {
        var w = Expression.Variable("w");
        var pw = new MultiplyExpression(Expression.Pi, Expression.Abs(w));
        var neg = (Expression e) => new NegateExpression(e);
        string Ml(Expression e) => e.ToMathMl();
        const string Open = "<math xmlns=\"http://www.w3.org/1998/Math/MathML\">";
        // a negated product, power and function need no parentheses
        Assert.Equal(@"-\pi \cdot \left|w\right|", neg(pw).ToLatex());
        Assert.Equal("-pi dot.op abs(w)", neg(pw).ToTypst());
        Assert.Equal(Open + "<mo>\u2212</mo><mi>\u03c0</mi><mo>\u22c5</mo><mrow><mo fence=\"true\">|</mo><mi>w</mi><mo fence=\"true\">|</mo></mrow></math>", Ml(neg(pw)));
        Assert.Equal(@"-x^{2}", neg(Expression.Pow(X, 2)).ToLatex());
        Assert.Equal("-x^2", neg(Expression.Pow(X, 2)).ToTypst());
        Assert.Equal(Open + "<mo>\u2212</mo><msup><mi>x</mi><mn>2</mn></msup></math>", Ml(neg(Expression.Pow(X, 2))));
        Assert.Equal(@"-\sin x", neg(Expression.Sin(X)).ToLatex());
        Assert.Equal("-sin x", neg(Expression.Sin(X)).ToTypst());
        Assert.Equal(Open + "<mo>\u2212</mo><mi>sin</mi><mo>\u2061</mo><mi>x</mi></math>", Ml(neg(Expression.Sin(X))));
        // a negated sum keeps its parentheses
        Assert.Equal(@"-\left(x + y\right)", neg(X + Y).ToLatex());
        Assert.Equal("-(x + y)", neg(X + Y).ToTypst());
        Assert.Equal(Open + "<mo>\u2212</mo><mrow><mo fence=\"true\">(</mo><mi>x</mi><mo>+</mo><mi>y</mi><mo fence=\"true\">)</mo></mrow></math>", Ml(neg(X + Y)));
        // so does an operand with a leading minus
        Assert.Equal(@"-\left(-x\right)", neg(neg(X)).ToLatex());
        Assert.Equal(@"-\left(-2 \cdot x\right)", neg(Expression.Constant(-2) * X).ToLatex());
    }

    [Fact]
    public void GrowingRecursiveMacroDoesNotExhaustTheMemory()
    {
        // every step doubles the argument, so only a bound on the inserted length ends it
        Assert.NotNull(LatexReader.Parse(@"\def\a#1{\a{#1#1}} \a{x}"));
    }

    [Theory]
    // \newcommand without parameters: \R becomes \mathbb{R}
    [InlineData(@"\newcommand{\R}{\mathbb{R}} x \in \R", @"x \in \mathbb{R}")]
    // one parameter, argument as a brace group
    [InlineData(@"\newcommand{\abs}[1]{\left|#1\right|} \abs{x+1}", @"\left|x+1\right|")]
    // an argument that is a single token, and two parameters in swapped order
    [InlineData(@"\newcommand{\sw}[2]{#2 + #1} \sw ab", @"b + a")]
    // optional first parameter with a default: [2] parameters, default x
    [InlineData(@"\newcommand{\pw}[2][2]{#2^{#1}} \pw{y} + \pw[3]{z}", @"y^{2} + z^{3}")]
    // \let copies a macro as it is then; a built-in target is inserted as written
    [InlineData(@"\newcommand{\a}{u} \let\b\a \renewcommand{\a}{v} \b", "u")]
    [InlineData(@"\let\old=\phi \renewcommand{\phi}{\old_0} \phi", @"\phi_0")]
    [InlineData(@"\let\p\pi \p r", @"\pi r")]
    // \def with #1 and a macro that uses another macro
    [InlineData(@"\def\half#1{\frac{#1}{2}} \newcommand{\hh}{\half{x}} \hh", @"\frac{x}{2}")]
    // \DeclareMathOperator becomes \operatorname; \renewcommand replaces the earlier meaning
    [InlineData(@"\DeclareMathOperator{\rank}{rank} \rank A", @"\operatorname{rank} A")]
    [InlineData(@"\newcommand{\q}{a} \renewcommand{\q}{b} \q", @"b")]
    public void UserMacrosAreExpanded(string withMacros, string expanded)
    {
        var (tree, unknown) = LatexReader.Read(withMacros);
        Assert.Empty(unknown);
        Assert.Equal(LatexReader.Parse(expanded).ToLatex(), tree.ToLatex());
    }

    [Fact]
    public void RecursiveMacroTerminatesAndUndefinedStaysUnknown()
    {
        // \r calls itself: the expansion stops at the budget instead of looping
        var tree = LatexReader.Parse(@"\newcommand{\r}{\r x} \r");
        Assert.NotNull(tree);
        // a macro used with fewer arguments than parameters is left as it is (reported unknown)
        Assert.Contains("m", LatexReader.Read(@"\newcommand{\m}[1]{#1} \m").Unknown);
    }

    [Theory]
    // a constant defined with #let, used by name and with the hash: it stays one unit under a superscript
    [InlineData("#let R = $RR$\nx in R^2", "x in RR^2")]
    [InlineData("#let R = $RR$\nx in #R", "x in RR")]
    // a function with a parameter: the body is expanded with the argument text
    [InlineData("#let norm(x) = $||x||$\nnorm(v + w) <= 1", "||v + w|| <= 1")]
    // two parameters, several definitions on one line separated by ;
    [InlineData("#let h = $1/2$; #let f(a, b) = $a^b + h$ f(x, 3)", "x^3 + 1/2")]
    public void TypstLetDefinitionsAreExpanded(string withLet, string expanded)
    {
        var (tree, unknown) = TypstReader.Read(withLet);
        Assert.Empty(unknown);
        Assert.Equal(TypstReader.Parse(expanded).ToLatex(), tree.ToLatex());
    }

    [Theory]
    // #for over range(a, b) (b excluded), the loop variable replaces the name and #name; #if separates the terms (no + after the last)
    [InlineData("#for k in range(1, 4) [x_k #if k < 3 [+]]", "x_1 + x_2 + x_3")]
    // range(n) starts at 0; the step may be negative; the variable inside a power and as #k
    [InlineData("#for k in range(3) [#k^2 + ]0", "0^2 + 1^2 + 2^2 + 0")]
    [InlineData("#for k in range(3, 0, -1) [k #if k > 1 [,]]", "3 , 2 , 1")]
    // numeric #let constants as bounds and in comparisons; else branch with $ ... $ and {} bodies
    [InlineData("#let n = 3\n#for k in range(1, n) [k ]", "1 2")]
    [InlineData("#let n = 3\n#if n == 3 [a] else [b]", "a")]
    [InlineData("#if 2 >= 3 {a} else $b$", "b")]
    [InlineData("#if 1 != 1 [a]x", "x")]
    // else if chain and nested loops (2 x 2 terms)
    [InlineData("#if 5 < 3 [a] else #if 5 < 6 [b] else [c]", "b")]
    [InlineData("#for i in range(1, 3) [#for j in range(1, 3) [a_(i j) ]]", "a_(1 1) a_(1 2) a_(2 1) a_(2 2)")]
    public void TypstForAndIfAreExpanded(string withControl, string expanded)
    {
        var (tree, unknown) = TypstReader.Read(withControl);
        Assert.Empty(unknown);
        Assert.Equal(TypstReader.Parse(expanded).ToLatex(), tree.ToLatex());
    }

    [Fact]
    public void TypstConditionsAndConstantsAreComputed()
    {
        // k = 1..5: k = 2 (even, written 1 + 1) or k > 2 + 1 = 3, so the kept terms are x_2, x_4, x_5.
        const string source = "#for k in range(1, 6) [#if not (k != 1 + 1) or k > 2 + 1 and k <= 5 [+ x_k]]";
        Assert.Equal(TypstReader.Parse("+ x_2 + x_4 + x_5").ToString(), TypstReader.Parse(source).ToString());

        // n = 2 * 3 - 1 = 5 is shown as its value; range(n - 3) = 0, 1, joined without a space as Typst does.
        Assert.Equal(TypstReader.Parse("5 01").ToString(), TypstReader.Parse("#let n = 2 * 3 - 1\nn #for k in range(n - 3) [#k]").ToString());

        // Division and unknown names are still reported.
        Assert.Contains("#if", TypstReader.Read("#if 4 / 2 == 2 [a]").Unknown);
        Assert.Contains("#if", TypstReader.Read("#if y < 3 and 1 < 2 [a]").Unknown);
    }

    [Fact]
    public void TypstControlFlowThatCannotBeEvaluatedIsReportedAndCapped()
    {
        // a bound that is not an integer constant, or a condition on a variable: dropped and reported
        Assert.Contains("#for", TypstReader.Read("#for k in range(1, m) [k] x").Unknown);
        Assert.Contains("#if", TypstReader.Read("#if y < 3 [a] x").Unknown);
        // a zero step and a missing body are refused instead of looping
        Assert.Contains("#for", TypstReader.Read("#for k in range(1, 5, 0) [k]").Unknown);
        // 10 x 10 x 20 = 2000 iterations exceed the cap of 1000: expansion stops and says so
        var big = TypstReader.Read("#for a in range(10) [#for b in range(10) [#for c in range(20) [1 ]]]");
        Assert.Contains(big.Unknown, u => u.Contains("too many"));
        // a name that only starts with "for" is no loop
        Assert.Contains("#format", TypstReader.Read("#format").Unknown);
    }

    [Fact]
    public void TypstConstantStaysOneUnitAndRecursionStops()
    {
        // h = 1/2 squared: the superscript applies to the whole fraction (one unit, like Typst content), so the base of the
        // power is the fraction node and not just its denominator
        var power = TypstReader.Parse("#let h = $1/2$\nh^2");
        Assert.Equal(TypstReader.Parse("(1/2)^2").ToLatex(), power.ToLatex());
        // a self-referencing definition terminates (the depth is bounded)
        Assert.NotNull(TypstReader.Parse("#let q = $q + 1$\nq"));
    }
}
