using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Tests.Core.Expressions;

/// <summary>Symbols: identity by object, structured names, rendering, kinds (stage B1).</summary>
public class SymbolTests
{
    [Fact]
    public void OutVar_captures_the_name_of_the_csharp_variable()
    {
        var scope = new SymbolScope();
        scope.Variable(out var speed);
        scope.Variables(out var a, out var b);
        scope.Scalar(out var s);
        scope.Vector(3, out var v);
        scope.Matrix(2, 2, out var M);

        Assert.Equal("speed", speed.Name);
        Assert.Equal(["a", "b"], new[] { a.Name, b.Name });
        Assert.Equal(["s", "v", "M"], new[] { s.Name, v.Name, M.Name });
        Assert.Equal(SymbolKind.Vector(3), v.Kind);
        Assert.Equal(SymbolKind.Matrix(2, 2), M.Kind);
    }

    [Fact]
    public void Same_name_different_symbol_are_different_variables()
    {
        var scope = new SymbolScope();
        scope.Variable(out var x);
        var x2 = new SymbolScope().Variable("x");

        Assert.NotEqual(x, x2);
        Assert.Equal(x, x);
        Assert.NotEqual(x, Expression.Variable("x"));
        Assert.Equal(Expression.Variable("x"), Expression.Variable("x"));   // shared symbol of the name
        Assert.NotEqual(x + 1, x2 + 1);
        Assert.Equal(x + 1, x + 1);
    }

    [Fact]
    public void Rendering_disambiguates_equal_names()
    {
        var scope = new SymbolScope();
        scope.Variable(out var x);
        var other = new SymbolScope().Variable("x");
        var f = x + other * other;

        // the first symbol keeps its name, the second gets (2)
        Assert.Equal("(x + (x_(2) * x_(2)))", f.ToString());
        Assert.Equal("x + x_{(2)} \\cdot x_{(2)}", f.ToLatex());
        Assert.Equal("x", x.ToString());      // alone it is plain
    }

    [Fact]
    public void Evaluate_binds_by_symbol_or_by_name()
    {
        var scope = new SymbolScope();
        scope.Variable(out var x);
        var x2 = new SymbolScope().Variable("x");
        var f = x - x2;

        Assert.Equal(3, f.Evaluate(x.Is(5), x2.Is(2)));                // by symbol: distinct values
        Assert.Equal(0, f.Evaluate(("x", 4)));                          // by name: every symbol named x
        Assert.Throws<ArgumentException>(() => f.Evaluate(x.Is(5)));    // x2 unbound
    }

    [Fact]
    public void Substitute_by_symbol_leaves_the_homonym()
    {
        var scope = new SymbolScope();
        scope.Variable(out var x);
        var x2 = new SymbolScope().Variable("x");
        var f = x + x2;

        Assert.Equal((Expression)7 + x2, f.Substitute(x, 7));      // only the symbol x is replaced
        Assert.Equal(x + 7, f.Substitute(x2, 7));
        Assert.Throws<AmbiguousSymbolException>(() => f.Substitute("x", 1));
    }

    [Fact]
    public void SymbolNamed_resolves_a_name_against_the_expression()
    {
        var scope = new SymbolScope();
        scope.Variable(out var p);
        var q = Expression.Variable("q");
        var f = p * q;

        Assert.Same(((VariableExpression)p).Symbol, f.SymbolNamed("p"));
        Assert.Null(f.SymbolNamed("zzz"));
        var p2 = new SymbolScope().Variable("p");
        Assert.Throws<AmbiguousSymbolException>(() => (p * p2).SymbolNamed("p"));
    }

    [Fact]
    public void Unnamed_symbols_are_allowed_and_distinct()
    {
        var scope = new SymbolScope();
        var u = scope.Unnamed();
        var w = scope.Unnamed();
        Assert.NotEqual(u, w);
        Assert.StartsWith("#", u.ToString());
        Assert.Equal(5, (u + 2).Evaluate(u.Is(3)));
    }

    [Theory]
    [InlineData("alpha", "\\alpha")]
    [InlineData("alpha_1", "\\alpha_{1}")]
    [InlineData("x1", "x_{1}")]
    [InlineData("x_{i,j}", "x_{i,j}")]
    [InlineData("T_max", "T_{\\mathrm{max}}")]
    [InlineData("v'", "v^{\\prime}")]
    [InlineData("E^*", "E^{*}")]
    [InlineData("x^(k)", "x^{(k)}")]
    [InlineData("x_i^2", "x_{i}^{2}")]
    [InlineData("speed", "\\mathrm{speed}")]
    [InlineData("omega_{max,1}", "\\omega_{\\mathrm{max},1}")]
    public void Structured_names_render_to_latex(string name, string latex)
    {
        Assert.Equal(latex, new SymbolScope().Variable(name).ToLatex());
    }

    [Fact]
    public void Structured_name_parts_and_display_overrides()
    {
        var s = Symbol.Create("x_{i,j}^(k)");
        Assert.Equal("x", s.Base);
        Assert.Equal(["i", "j"], s.Subscripts.ToArray());
        Assert.Equal(["(k)"], s.Superscripts.ToArray());

        Assert.Equal("\\hat{x}_{1}", Symbol.Create("x_1", Accent.Hat).ToLatex());
        Assert.Equal("\\mathbf{v}", Symbol.Create("v", style: SymbolStyle.Bold).ToLatex());
        Assert.Equal("\\mathbb{R}", Symbol.Create("R", style: SymbolStyle.Blackboard).ToLatex());
        Assert.Equal("\\mathcal{L}", Symbol.Create("L", style: SymbolStyle.Calligraphic).ToLatex());
        Assert.Equal("\\mathrm{e}", Symbol.Create("e", style: SymbolStyle.Upright).ToLatex());
        Assert.Equal("\\Omega_{0}", Symbol.Create("omega_0".Replace("omega", "Omega")).ToLatex());
        Assert.Equal("\\mathfrak{g}", Symbol.Create("g", latex: "\\mathfrak{g}").ToLatex());
        Assert.Equal("<mi>g</mi>", Symbol.Create("g", mathMl: "<mi>g</mi>").ToMathMl());
    }

    [Theory]
    [InlineData("x", "<mi>x</mi>")]
    [InlineData("alpha_1", "<msub><mi>α</mi><mn>1</mn></msub>")]
    [InlineData("x_{i,j}", "<msub><mi>x</mi><mrow><mi>i</mi><mo>,</mo><mi>j</mi></mrow></msub>")]
    [InlineData("T_max", "<msub><mi>T</mi><mi mathvariant=\"normal\">max</mi></msub>")]
    [InlineData("E^*", "<msup><mi>E</mi><mo>*</mo></msup>")]
    [InlineData("x_i^2", "<msubsup><mi>x</mi><mi>i</mi><mn>2</mn></msubsup>")]
    [InlineData("v'", "<msup><mi>v</mi><mo>′</mo></msup>")]
    public void Structured_names_render_to_mathml(string name, string mathMl)
    {
        Assert.Equal(mathMl, Symbol.Create(name).ToMathMl());
    }

    [Fact]
    public void Indexed_family_gives_stable_members()
    {
        var scope = new SymbolScope();
        var a = scope.Indexed("a");
        Assert.Same(((VariableExpression)a[1, 2]).Symbol, ((VariableExpression)a[1, 2]).Symbol);
        Assert.Equal(a[1, 2], a[1, 2]);
        Assert.NotEqual(a[1, 2], a[2, 1]);
        Assert.Equal("a_{1,2}", a[1, 2].Name);
        Assert.Equal("a_{i,j}", a[Var.New("i"), Var.New("j")].ToLatex().Replace(" ", ""));
        Assert.Equal("a_{1}", a[1].ToLatex());
    }

    [Fact]
    public void Compile_binds_parameters_by_symbol()
    {
        var scope = new SymbolScope();
        scope.Variable(out var x);
        var x2 = new SymbolScope().Variable("x");
        var f = (x * 10 + x2).Compile(x, x2);
        Assert.Equal(32, f.Invoke(3, 2));
    }

    [Fact]
    public void Calculus_style_differentiation_of_a_scope_variable_keeps_working()
    {
        // by-name and by-symbol conveniences resolve against the symbols in the expression
        var scope = new SymbolScope();
        scope.Variable(out var t);
        var f = t * t + 3 * t;
        Assert.Equal(10, f.Evaluate(t.Is(2)));
        Assert.Equal(10, f.Evaluate(("t", 2)));
    }

    #region Kinds

    [Fact]
    public void Kind_inference_scalar_from_constant_context()
    {
        var scope = new SymbolScope();
        scope.Variable(out var x);
        scope.Variable(out var y);
        var r = KindInference.Infer(x + y, Expression.Constant(new Rational(5)));   // x + y = 5

        Assert.True(r.IsConsistent);
        Assert.Equal(SymbolKind.Scalar, r.KindOf(x));
        Assert.Equal(SymbolKind.Scalar, r.KindOf(y));
        Assert.Equal(KindOrigin.Inferred, r.Kinds[((VariableExpression)x).Symbol].Origin);
        Assert.Contains("scalar", r.Kinds[((VariableExpression)x).Symbol].Reason);
    }

    [Fact]
    public void Kind_inference_matrix_times_unknown_equals_vector()
    {
        var scope = new SymbolScope();
        scope.Matrix(2, 2, out var A);
        scope.Vector(2, out var b);
        scope.Variable(out var v);
        var r = KindInference.Infer(A * v, b);   // A v = b

        Assert.True(r.IsConsistent);
        Assert.Equal(SymbolKind.Vector(2), r.KindOf(v));
        Assert.Contains("matrix[2×2]", r.Kinds[((VariableExpression)v).Symbol].Reason);
    }

    [Fact]
    public void Kind_inference_reports_conflicts_with_place()
    {
        var scope = new SymbolScope();
        scope.Vector(3, out var v);
        scope.Variable(out var s);
        var r = KindInference.Infer(v + 2);        // vector + scalar
        Assert.False(r.IsConsistent);
        Assert.Contains("addition", r.Conflicts[0].Message);

        var r2 = KindInference.Infer(Expression.Function("sin", v));   // sin of a vector
        Assert.False(r2.IsConsistent);

        scope.Vector(2, out var w);
        Assert.False(KindInference.Infer(v + w).IsConsistent);     // dimension mismatch
        Assert.False(KindInference.Infer(v * w).IsConsistent);     // vector * vector has no meaning
        Assert.Throws<InvalidOperationException>(() => KindInference.Infer(v / v).ThrowIfInconsistent());
        Assert.True(KindInference.Infer(v / 2 + v).IsConsistent);  // scalar denominator
        Assert.True(KindInference.Infer(s * v).IsConsistent);
    }

    [Fact]
    public void Kind_inference_defaults_to_scalar_and_reports_it()
    {
        var scope = new SymbolScope();
        scope.Variable(out var x);
        var r = KindInference.Infer(x * x);
        Assert.Equal(SymbolKind.Scalar, r.KindOf(x));
        Assert.Equal(KindOrigin.Defaulted, r.Kinds[((VariableExpression)x).Symbol].Origin);
    }

    [Fact]
    public void Kind_inference_leaves_ambiguity_open()
    {
        var scope = new SymbolScope();
        scope.Matrix(2, 2, out var A);
        scope.Variable(out var x);
        var r = KindInference.Infer(A * x);            // x could be a vector or a matrix
        Assert.Contains(((VariableExpression)x).Symbol, r.Ambiguous);
        Assert.Equal(SymbolKind.Unknown, r.KindOf(x));
    }

    #endregion
}
