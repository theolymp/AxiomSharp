namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/articles/symbols.md (symbols, names, identity, kinds).</summary>
public class SymbolExamples
{
    [Fact]
    public void VariablesKnowTheirName()
    {
        #region Names
        var x = Var.New();                          // name "x" is taken from the declaration
        var n = Var.New(Domain.Naturals);           // with a domain: n ∈ ℕ

        var scope = new SymbolScope(Domain.Reals);  // a scope supplies a default domain
        var t = scope.Variable();                   // t ∈ ℝ
        scope.Variable(out var y);                  // the same without the source generator
        scope.Variables(out var a, out var b);      // several at once: "a" and "b"
        var v0 = scope.Variable("v_0");             // explicit name (descriptors, generated code)
        var (p, q) = scope.Variables("p", "q");     // explicit names, deconstructed
        var anonymous = scope.Unnamed();            // symbols do not need a name
        #endregion

        Assert.Equal("x", x.Name);
        Assert.Equal("n", n.Name);
        Assert.Equal(Domain.Naturals, n.Symbol.Domain);
        Assert.Equal("t", t.Name);
        Assert.Equal(Domain.Reals, t.Symbol.Domain);
        Assert.Equal("y", y.Name);
        Assert.Equal(["a", "b"], new[] { a.Name, b.Name });
        Assert.Equal("v_0", v0.Name);
        Assert.Equal(["p", "q"], new[] { ((VariableExpression)p).Name, ((VariableExpression)q).Name });
        Assert.StartsWith("#", anonymous.ToString());
    }

    [Fact]
    public void AlgorithmsKeepEqualNamesApart()
    {
        #region EqualNames
        var x = new SymbolScope().Variable("x", Domain.Reals);
        var p = new SymbolScope().Variable("x", Domain.PositiveReals);   // a parameter with the same name

        var shifted = (x - p - 1).Solve(x);                              // x = p + 1
        var inverse = (1 / x - p).Solve(x);                              // x = 1/p
        #endregion

        Assert.Equal(new Rational(4), Assert.Single(shifted.Solutions).Evaluate(p.Is(3)));
        Assert.Equal(new Rational(1, 3), Assert.Single(inverse.Solutions).Evaluate(p.Is(3)));
        Assert.Equal(p.Symbol, Assert.Single(shifted.Solutions[0].GetSymbols()));
    }

    [Fact]
    public void IdentityIsTheSymbolNotTheName()
    {
        #region Identity
        var scope = new SymbolScope();
        scope.Variable(out var x);                  // one x ...
        var other = new SymbolScope().Variable("x");  // ... and a different x

        bool same = x == other;                      // false: equal names, different symbols
        var f = x + other * other;
        string text = f.ToString();                  // the second x is disambiguated
        string latex = f.ToLatex();

        // bind by symbol (explicit) or by name (short form: every symbol called "x")
        Rational byObject = f.Evaluate(x.Is(1), other.Is(2));   // 1 + 2*2 = 5
        Rational byName = f.Evaluate(("x", 2));                   // 2 + 2*2 = 6

        // replace one symbol only
        var g = f.Substitute(x, 7);                  // 7 + x_(2)*x_(2)
        #endregion

        Assert.False(same);
        Assert.Equal("(x + (x_(2) * x_(2)))", text);
        Assert.Equal("x + x_{(2)} \\cdot x_{(2)}", latex);
        Assert.Equal(new Rational(5), byObject);
        Assert.Equal(new Rational(6), byName);
        Assert.Equal((Expression)7 + other * other, g);
        Assert.Throws<AmbiguousSymbolException>(() => f.Substitute("x", 1));   // a name alone is ambiguous here
    }

    [Fact]
    public void Scopes()
    {
        #region Scopes
        using var scope = SymbolScope.Begin(Domain.Reals);
        var x = Var.New();                          // x ∈ ℝ, registered with the scope
        var f = Var.Get("x") * 2;                   // by name: the x of this scope
        var y = scope.GetOrAdd("y");                // reuse or declare
        // scope.Variable("x") would throw: the scope already has an x

        using (var inner = SymbolScope.Begin())
        {
            var shadow = inner.Variable("x");       // a new x that shadows the outer one
            var g = x + shadow;                     // renders as x + x_(2)
        }
        #endregion

        Assert.Equal(new Rational(6), f.Evaluate(x.Is(3)));
        Assert.Equal(Domain.Reals, x.Symbol.Domain);
        Assert.Same(y, scope.Find("y"));
        Assert.Throws<ArgumentException>(() => scope.Variable("x"));
        Assert.Same(scope, SymbolScope.Current);
    }

    [Fact]
    public void SharedSymbolsByName()
    {
        #region Shared
        // Expression.Variable("x") is the shared symbol of the name: independent formulas agree on x.
        var f = Expression.Variable("x") + 1;
        var g = Expression.Variable("x") * 2;
        var (x, y) = Expression.Variables("x", "y");        // short form, also shared

        Rational v = (f * g).Evaluate(("x", 3));            // 4 * 6 = 24
        #endregion

        Assert.Equal(x, Expression.Variable("x"));
        Assert.Equal(new Rational(24), v);
        Assert.NotEqual(x, y);
    }

    [Fact]
    public void StructuredNames()
    {
        #region Structured
        var scope = new SymbolScope();

        // readable name syntax: Greek names, indices, primes, superscripts
        string a = scope.Variable("alpha_1").ToLatex();      // \alpha_{1}
        string b = scope.Variable("x_{i,j}").ToLatex();      // x_{i,j}
        string c = scope.Variable("T_max").ToLatex();        // T_{\mathrm{max}}
        string d = scope.Variable("E^*").ToLatex();          // E^{*}
        string m = Symbol.Create("alpha_1").ToMathMl();      // <msub><mi>α</mi><mn>1</mn></msub>

        // accents, styles, explicit display names
        string e = Symbol.Create("x", Accent.Hat).ToLatex();                          // \hat{x}
        string f = Symbol.Create("v", style: SymbolStyle.Bold).ToLatex();             // \mathbf{v}
        string g = Symbol.Create("g", latex: @"\mathfrak{g}").ToLatex();              // given verbatim

        // indexed families: a[1, 2] is the same variable every time
        var coefficients = scope.Indexed("a");
        var a12 = coefficients[1, 2];                          // a_{1,2}
        var i = Var.New();
        var ai = coefficients[i, 2];                           // a_{i,2}: symbolic index
        var member = ai.Substitute(i, 1);                      // the member a_{1,2} itself
        #endregion

        Assert.Equal("\\alpha_{1}", a);
        Assert.Equal("x_{i,j}", b);
        Assert.Equal("T_{\\mathrm{max}}", c);
        Assert.Equal("E^{*}", d);
        Assert.Equal("<msub><mi>α</mi><mn>1</mn></msub>", m);
        Assert.Equal("\\hat{x}", e);
        Assert.Equal("\\mathbf{v}", f);
        Assert.Equal("\\mathfrak{g}", g);
        Assert.Equal(a12, coefficients[1, 2]);
        Assert.IsType<IndexedExpression>(ai);
        Assert.Same(a12, member);
        Assert.Equal("a_{1,2}", a12.Name);
    }

    [Fact]
    public void VariableListsEverywhere()
    {
        #region VariableList
        var (x, y) = Expression.Variables("x", "y");
        var f = x * x * y + y;

        // explicit: build the list, pass it
        var g1 = AxiomSharp.Calculus.DifferentialCalculus.Gradient(f, VariableList.Of(x, y));

        // short forms: params, collection expression, tuple (a single variable converts implicitly)
        var g2 = AxiomSharp.Calculus.DifferentialCalculus.Gradient(f, x, y);
        var g3 = AxiomSharp.Calculus.DifferentialCalculus.Gradient(f, [x, y]);
        var g4 = AxiomSharp.Calculus.DifferentialCalculus.Gradient(f, (x, y));
        var gx = AxiomSharp.Calculus.DifferentialCalculus.Gradient(f, x);

        // by name (the shared symbols of the names), e.g. for parsed formulas
        var system = new AxiomSharp.Core.Solving.EquationSolver().SolveSystem([x + y - 3, x - y - 1], ["x", "y"]);
        #endregion

        // d/dx = 2xy, d/dy = x^2 + 1
        Rational[] expected = [4, 5];
        foreach (var g in new[] { g1, g2, g3, g4 })
        {
            Assert.Equal(expected, g.Select(e => e.Evaluate(("x", 2), ("y", 1))).ToArray());
        }

        Assert.Single(gx);
        Assert.NotNull(system);
        Assert.Throws<ArgumentException>(() => VariableList.Of(x, x));   // duplicates are rejected
        Assert.Equal(2, ((VariableList)(x, y)).Count);
    }

    [Fact]
    public void TypedVariablesInAllModules()
    {
        #region TypedVariables
        var x = Expression.Variable("x");
        var f = x * x;

        // explicit: the variable by name
        var byName = AxiomSharp.Calculus.NumericalIntegration.SimpsonsRule(f, "x", 0, 3, 10);

        // short form: the typed variable, in every module (integration, solving, limits, transforms, ...)
        var typed = AxiomSharp.Calculus.NumericalIntegration.SimpsonsRule(f, x, 0, 3, 10);
        var roots = new AxiomSharp.Core.Solving.EquationSolver().Solve(f - 4, x);          // x = -2 and 2
        var area = AxiomSharp.Calculus.IntegralApplications.AreaCalculations.AreaUnderCurve(f, x, 0, 3);    // 9
        var factored = AxiomSharp.AlgebraicStructures.MultivariatePolynomials.Factor(f - 1, x);   // (x - 1)(x + 1)
        #endregion

        Assert.Equal(byName.Value, typed.Value);   // Simpson's rule is exact up to degree 3: 9
        Assert.Equal(2, roots.Solutions.Length);
        Assert.Equal(new Rational(9), area);
        Assert.Equal(new Rational(0), factored.Evaluate(x.Is(1)));
        Assert.Equal(new Rational(3), factored.Evaluate(x.Is(2)));   // (2 - 1)(2 + 1)
    }

    [Fact]
    public void KindsAndInference()
    {
        #region Kinds
        var scope = new SymbolScope();
        scope.Matrix(2, 2, out var A);           // declared: 2x2 matrix
        scope.Vector(2, out var b);              // declared: vector of dimension 2
        scope.Variable(out var v);               // nothing declared

        // A v = b makes v a vector of dimension 2 – with the reason
        var result = KindInference.Infer(A * v, b);
        SymbolKind kind = result.KindOf(v);

        // x + y = 5 makes x and y scalars
        scope.Variables(out var x, out var y);
        var scalars = KindInference.Infer(x + y, 5);

        // misuse is a reported conflict, not a wrong answer
        var conflict = KindInference.Infer(b + 1);   // vector + scalar
        #endregion

        Assert.Equal(SymbolKind.Vector(2), kind);
        Assert.Contains("matrix[2×2]", result.Kinds[((VariableExpression)v).Symbol].Reason);
        Assert.Equal(SymbolKind.Scalar, scalars.KindOf(x));
        Assert.Equal(SymbolKind.Scalar, scalars.KindOf(y));
        Assert.False(conflict.IsConsistent);
    }
}
