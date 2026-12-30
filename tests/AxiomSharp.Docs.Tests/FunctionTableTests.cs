using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomSharp.Docs.Tests;

/// <summary>The table "All functions of Fn" in docs/modules/core.md, <c>Fn</c> and the function registry agree.</summary>
public sealed class FunctionTableTests
{
    private static readonly Expression X = Expression.Variable("x"), Y = Expression.Variable("y"), N = Expression.Variable("n"),
        A = Expression.Variable("a"), B = Expression.Variable("b"), C = Expression.Variable("c"), K = Expression.Variable("k"),
        M = Expression.Variable("m"), Phi = Expression.Variable("phi");

    private const string Core = "Core", Special = "AdvancedFunctions", Steps = "Calculus";
    private const string All = @"$\mathbb{R}$", Positive = "$x > 0$", Unit = @"$-1 \le x \le 1$", NotZero = @"$x \ne 0$",
        Outside = @"$x \le -1$ or $x \ge 1$", Poles = @"$x \ne 0, -1, -2, \dots$";

    private static readonly (string Member, Expression Node, string Domain, string Package)[] Rows =
    [
        ("Sin", Fn.Sin(X), All, Core), ("Cos", Fn.Cos(X), All, Core), ("Tan", Fn.Tan(X), @"$x \ne \pi/2 + k\pi$", Core),
        ("Cot", Fn.Cot(X), @"$x \ne k\pi$", Core), ("Sec", Fn.Sec(X), @"$x \ne \pi/2 + k\pi$", Core), ("Csc", Fn.Csc(X), @"$x \ne k\pi$", Core),
        ("Asin", Fn.Asin(X), Unit, Core), ("Acos", Fn.Acos(X), Unit, Core), ("Atan", Fn.Atan(X), All, Core), ("Acot", Fn.Acot(X), All, Core),
        ("Asec", Fn.Asec(X), Outside, Core), ("Acsc", Fn.Acsc(X), Outside, Core), ("Atan2", Fn.Atan2(Y, X), "$(x, y) \\ne (0, 0)$", Core),
        ("Sinh", Fn.Sinh(X), All, Core), ("Cosh", Fn.Cosh(X), All, Core), ("Tanh", Fn.Tanh(X), All, Core),
        ("Coth", Fn.Coth(X), NotZero, Core), ("Sech", Fn.Sech(X), All, Core), ("Csch", Fn.Csch(X), NotZero, Core),
        ("Asinh", Fn.Asinh(X), All, Core), ("Acosh", Fn.Acosh(X), @"$x \ge 1$", Core), ("Atanh", Fn.Atanh(X), "$-1 < x < 1$", Core),
        ("Acoth", Fn.Acoth(X), "$x < -1$ or $x > 1$", Core), ("Asech", Fn.Asech(X), @"$0 < x \le 1$", Core), ("Acsch", Fn.Acsch(X), NotZero, Core),
        ("Exp", Fn.Exp(X), All, Core), ("Ln", Fn.Ln(X), Positive, Core), ("Log", Fn.Log(X), Positive, Core),
        ("Log10", Fn.Log10(X), Positive, Core), ("Log2", Fn.Log2(X), Positive, Core),
        ("Sqrt", Fn.Sqrt(X), @"$x \ge 0$", Core), ("Cbrt", Fn.Cbrt(X), All, Core), ("Root", Fn.Root(X, 3), @"$x \ge 0$", Core),
        ("Pow", Fn.Pow(X, Y), Positive, Core),
        ("Abs", Fn.Abs(X), All, Core), ("Sign", Fn.Sign(X), All, Core), ("Floor", Fn.Floor(X), All, Core), ("Ceiling", Fn.Ceiling(X), All, Core),
        ("Round", Fn.Round(X), All, Core), ("Fraction", Fn.Fraction(X), All, Core), ("Kronecker", Fn.Kronecker(X), All, Core),
        ("Heaviside", Fn.Heaviside(X), All, Steps), ("Delta", Fn.Delta(X), NotZero, Steps), ("Rect", Fn.Rect(X), All, Steps),
        ("LambertW", Fn.LambertW(X), @"$x \ge -1/e$", Core), ("LambertWm1", Fn.LambertWm1(X), @"$-1/e \le x < 0$", Core),
        ("Gamma", Fn.Gamma(X), Poles, Special), ("LnGamma", Fn.LnGamma(X), Positive, Special), ("Digamma", Fn.Digamma(X), Poles, Special),
        ("Polygamma", Fn.Polygamma(M, X), Poles, Special), ("Factorial", Fn.Factorial(X), @"$x \ne -1, -2, \dots$", Special),
        ("Beta", Fn.Beta(A, B), "$a, b > 0$", Special), ("Zeta", Fn.Zeta(X), @"$x \ne 1$", Special),
        ("Erf", Fn.Erf(X), All, Special), ("Erfc", Fn.Erfc(X), All, Special), ("Erfi", Fn.Erfi(X), All, Special),
        ("InverseErf", Fn.InverseErf(X), "$-1 < x < 1$", Special), ("Ei", Fn.Ei(X), NotZero, Special),
        ("Li", Fn.Li(X), @"$x > 0$, $x \ne 1$", Special), ("Si", Fn.Si(X), All, Special), ("Ci", Fn.Ci(X), Positive, Special),
        ("Cin", Fn.Cin(X), All, Special), ("PolyLog", Fn.PolyLog(2, X), @"$x \le 1$", Core),
        ("BesselJ", Fn.BesselJ(N, X), All, Special), ("BesselY", Fn.BesselY(N, X), Positive, Special),
        ("BesselI", Fn.BesselI(N, X), All, Special), ("BesselK", Fn.BesselK(N, X), Positive, Special),
        ("EllipticK", Fn.EllipticK(K), "$-1 < k < 1$", Special), ("EllipticE", Fn.EllipticE(K), @"$-1 \le k \le 1$", Special),
        ("EllipticF", Fn.EllipticF(Phi, K), @"$k^2 \sin^2\varphi < 1$", Special),
        ("EllipticPi", Fn.EllipticPi(N, Phi, K), @"$k^2 \sin^2\varphi < 1$, $n \sin^2\varphi < 1$", Special),
        ("Hypergeometric1F1", Fn.Hypergeometric1F1(A, C, X), All, Special),
        ("Hypergeometric2F1", Fn.Hypergeometric2F1(A, B, C, X), "$x < 1$", Special),
    ];

    [Fact]
    public void TheTableListsEveryMemberOfFn()
    {
        var members = typeof(Fn).GetMethods(BindingFlags.Public | BindingFlags.Static).Where(m => !m.IsSpecialName).Select(m => m.Name);
        Assert.Equal(members.Distinct().Order(StringComparer.Ordinal), Rows.Select(r => r.Member).Distinct().Order(StringComparer.Ordinal));
    }

    [Fact]
    public void EveryFunctionNodeIsKnownAndRegistered()
    {
        foreach (var (member, node, _, _) in Rows)
        {
            if (node is MultiArgFunctionExpression several)
            {
                Assert.True(KnownFunctions.Names.Contains(several.FunctionName), member);
                // PolyLog has its own evaluation in the module Core
                Assert.True(member == "PolyLog" || FunctionRegistry.TryGet(several.FunctionName, several.Args.Length, out _), member);
            }
            else if (node is FunctionExpression one && member is not ("Polygamma" or "PolyLog"))
            {
                Assert.True(KnownFunctions.Names.Contains(one.FunctionName), member);
                Assert.True(FunctionRegistry.TryGet(one.FunctionName, out _), member);
            }
        }
    }

    [Fact]
    public void TheDocumentationContainsTheTable()
    {
        var table = new StringBuilder("| Member of `Fn` | Written as | Real domain | Evaluated by |\n|---|---|---|---|\n");
        foreach (var (member, node, domain, package) in Rows)
        {
            table.Append($"| `{member}` | ${node.ToLatex().Replace("|", @"\vert ")}$ | {domain} | {package} |\n");
        }

        var page = File.ReadAllText(Path.Combine(Root(), "docs", "modules", "core.md")).Replace("\r\n", "\n");
        var expected = table.ToString();
        if (Environment.GetEnvironmentVariable("AXIOM_SNAPSHOT") is { } target)
        {
            File.WriteAllText(target, expected);
        }

        Assert.Contains(expected, page);
    }

    private static string Root([CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", ".."));
}
