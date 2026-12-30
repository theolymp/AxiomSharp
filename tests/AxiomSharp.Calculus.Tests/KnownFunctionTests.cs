using System.Reflection;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Every unary member of <see cref="Fn"/> against independent values, the difference quotient and compiled code.</summary>
public class KnownFunctionTests
{
    private static readonly Expression X = Expression.Variable("x");

    // member, numeric point, value there (standard constants), a point with a rational value and that value
    public static TheoryData<string, string, double, string?, string?> Values => new()
    {
        { "Cot", "1", 0.6420926159343308, null, null },
        { "Sec", "1", 1.8508157176809255, "0", "1" },
        { "Csc", "1", 1.1883951057781212, null, null },
        { "Acot", "1", Math.PI / 4, null, null },
        { "Asec", "2", Math.PI / 3, "1", "0" },
        { "Acsc", "2", Math.PI / 6, null, null },
        { "Coth", "1", 1.3130352854993312, null, null },
        { "Sech", "1", 0.6480542736638854, "0", "1" },
        { "Csch", "1", 0.8509181282393216, null, null },
        { "Asinh", "1", 0.881373587019543, "0", "0" },          // ln(1 + √2)
        { "Acosh", "2", 1.3169578969248166, "1", "0" },         // ln(2 + √3)
        { "Atanh", "1/2", 0.5493061443340549, "0", "0" },       // ln(3)/2
        { "Acoth", "2", 0.5493061443340549, null, null },
        { "Asech", "1/2", 1.3169578969248166, "1", "0" },
        { "Acsch", "-1", -0.881373587019543, null, null },
        { "Cbrt", "2", 1.2599210498948732, "8", "2" },
        { "Log10", "2", 0.3010299956639812, "1000", "3" },
        { "Log2", "3", 1.584962500721156, "8", "3" },
        { "Round", "8/3", 3, "5/2", "2" },                      // a half goes to the even neighbour
        { "Fraction", "7/4", 0.75, "-1/4", "3/4" },
        { "Heaviside", "1/3", 1, "-1", "0" },
        { "Delta", "1/3", 0, "-2", "0" },
        { "Rect", "1/4", 1, "2", "0" },
        { "Kronecker", "1/3", 0, "0", "1" },
        { "Gamma", "1/2", 1.772453850905516, "5", "24" },       // √π and 4!
        { "LnGamma", "5", 3.1780538303479458, "1", "0" },       // ln 24
        { "Digamma", "1", -0.5772156649015329, null, null },    // -γ
        { "Factorial", "1/2", 0.886226925452758, "5", "120" },  // √π/2
        { "Zeta", "2", 1.6449340668482264, "0", "-1/2" },       // π²/6
        { "Erf", "1", 0.8427007929497149, "0", "0" },
        { "Erfc", "1", 0.15729920705028513, "0", "1" },
        { "Erfi", "1", 1.6504257587975428, "0", "0" },
        { "InverseErf", "1/2", 0.4769362762044699, "0", "0" },
        { "Ei", "1", 1.8951178163559368, null, null },
        { "Li", "2", 1.0451637801174928, "0", "0" },
        { "Si", "1", 0.946083070367183, "0", "0" },
        { "Ci", "1", 0.33740392290096816, null, null },
        { "Cin", "1", 0.2398117420005647, "0", "0" },           // γ - Ci(1)
        { "EllipticK", "1/2", 1.685750354812596, null, null },
        { "EllipticE", "1/2", 1.4674622093394272, null, null },
    };

    private static Expression Build(string member, Expression argument)
        => (Expression)typeof(Fn).GetMethod(member, [typeof(Expression)])!.Invoke(null, [argument])!;

    private static Rational Q(string text)
    {
        var parts = text.Split('/');
        return new Rational(int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture),
            parts.Length > 1 ? int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture) : 1);
    }

    [Theory]
    [MemberData(nameof(Values))]
    public void ValueLatexDerivativeAndCompiledCode(string member, string point, double value, string? exactPoint, string? exact)
    {
        var f = Build(member, X);
        var at = Q(point);
        var node = Assert.IsType<FunctionExpression>(f);
        Assert.Contains(node.FunctionName, KnownFunctions.Names);
        Assert.True(FunctionRegistry.Contains(node.FunctionName), node.FunctionName);
        Assert.Equal(value, f.Evaluate(X.Is(at)).ToDouble(), 1e-12);
        if (exactPoint is not null)
        {
            Assert.Equal(Q(exact!), f.Evaluate(X.Is(Q(exactPoint))));
        }

        Assert.NotEmpty(f.ToLatex());

        var derivative = SymbolicDifferentiation.Differentiate(f, "x");
        if (!derivative.ToString().Contains('\''))
        {
            var context = EvaluationContext.For(new Dictionary<string, Rational>()).WithDigits(40);
            var h = new Rational(1, 1_000_000_000);
            Rational At(Expression e, Rational v) => e.Evaluate(context.With("x", v));
            var quotient = (At(f, at + h) - At(f, at - h)) / (2 * h);
            Assert.Equal(quotient.ToDouble(), At(derivative, at).ToDouble(), 1e-9);
        }

        try
        {
            var compiled = f.Compile<double>(X).Invoke(at.ToDouble());
            Assert.Equal(value, compiled, 1e-9);
        }
        catch (NotSupportedException)
        {
            // no floating-point version of this function
        }
    }

    [Fact]
    public void EveryUnaryMemberBuildsAKnownName()
    {
        foreach (var method in typeof(Fn).GetMethods(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
        {
            var parameters = method.GetParameters();
            if (parameters.Length == 1 && parameters[0].ParameterType == typeof(Expression) && !method.IsSpecialName
                && method.Invoke(null, [X]) is FunctionExpression node)
            {
                Assert.Contains(node.FunctionName, KnownFunctions.Names);
            }
        }
    }

    [Fact]
    public void SpellingsAreRecognisedWithoutRenamingNodes()
    {
        var f = Expression.Function("arctan", X);
        Assert.Equal("atan", KnownFunctions.Canonical("ArcTan"));
        Assert.Equal("own", KnownFunctions.Canonical("own"));
        Assert.True(KnownFunctions.Is(f, KnownFunctions.Atan));
        Assert.False(KnownFunctions.Is(f, KnownFunctions.Asin));
        Assert.False(KnownFunctions.Is(X, KnownFunctions.Atan));
        Assert.Equal("arctan(x)", f.ToString());
        Assert.NotEqual(Fn.Atan(X), f);
        var incomplete = new MultiArgFunctionExpression("EllipticE", [X, X]);
        Assert.True(KnownFunctions.Is(incomplete, KnownFunctions.EllipticE, 2));
        Assert.False(KnownFunctions.Is(incomplete, KnownFunctions.EllipticE));
    }

    [Fact]
    public void SeveralArguments()
    {
        static double V(Expression f) => f.Evaluate(X.Is(Rational.Half)).ToDouble();
        Assert.Equal(Math.PI / 4, V(Fn.Atan2(X, X)), 1e-12);
        Assert.Equal(new Rational(1, 12), Fn.Beta(2, 3).Evaluate());                      // 1!·2!/4!
        Assert.Equal(1.3862943611198906, V(Fn.Hypergeometric2F1(1, 1, 2, X)), 1e-12);     // 2 ln 2
        Assert.Equal(Math.Sqrt(Math.E), V(Fn.Hypergeometric1F1(1, 1, X)), 1e-12);
        Assert.Equal(0.938469807240813, V(Fn.BesselJ(0, X)), 1e-12);                      // J0(1/2)
        Assert.Equal("besselj0(x)", Fn.BesselJ(0, X).ToString());
        // J0 and J1 at 1/2 give J-1 = -J1 = -0.242268457674874
        Assert.Equal(-0.242268457674874, V(Fn.BesselJ(-1, X)), 1e-12);
        Assert.Equal("polygamma1(x)", Fn.Polygamma(1, X).ToString());
        Assert.Equal(Math.PI * Math.PI / 2, V(Fn.Polygamma(1, X)), 1e-12);
        Assert.Equal(Fn.Digamma(X), Fn.Polygamma(0, X));
        Assert.Throws<ArgumentOutOfRangeException>(() => Fn.Polygamma(-1, X));
        // for k = 0 the integrals are the amplitude, and Π(0; φ, 0) = φ
        Assert.Equal(0.5, V(Fn.EllipticF(X, 0)), 1e-12);
        Assert.Equal(0.5, V(Fn.EllipticE(X, 0)), 1e-12);
        Assert.Equal(0.5, V(Fn.EllipticPi(0, X, 0)), 1e-12);
    }

    [Fact]
    public void RegisteredFunctionsOfSeveralArguments()
    {
        FunctionRegistry.Register("knownfunctiontestsum", 2, (x, _) => x[0] + x[1]);
        Assert.Equal(5, new MultiArgFunctionExpression("knownFunctionTestSum", [2, 3]).Evaluate());
        Assert.Throws<NotSupportedException>(() => new MultiArgFunctionExpression("knownfunctiontestsum", [1, 2, 3]).Evaluate());
    }

    // Zeta and Kronecker have no derivative rule; orders and parameters of functions of several arguments have none either
    private static readonly string[] WithoutRule = ["Zeta", "Kronecker"];

    [Fact]
    public void DerivativeOfEveryMemberMatchesTheDifferenceQuotient()
    {
        var members = typeof(Fn).GetMethods(BindingFlags.Public | BindingFlags.Static).Where(m => !m.IsSpecialName);
        var checkedMembers = 0;
        foreach (var method in members)
        {
            var parameters = method.GetParameters();
            double at = method.Name is "Asec" or "Acsc" or "Acoth" or "Acosh" ? 1.7 : method.Name is "LambertWm1" ? -0.2 : 0.6;
            for (int position = 0; position < parameters.Length; position++)
            {
                if (parameters[position].ParameterType != typeof(Expression) || IsParameterOrOrder(method.Name, parameters.Length, position))
                {
                    continue;
                }

                var arguments = parameters.Select((p, i) => i == position ? X
                    : p.ParameterType == typeof(int) ? (object)(method.Name == "Root" ? 3 : 2)
                    : p.ParameterType == typeof(Expression) ? Other(method.Name, i)
                    : (object)Rational.Half).ToArray();
                var f = (Expression)method.Invoke(null, arguments)!;
                var derivative = f.Differentiate(X);
                if (WithoutRule.Contains(method.Name))
                {
                    var error = Assert.Throws<NotSupportedException>(() => derivative.Evaluate(X.Is(Rational.Half)));
                    Assert.Contains("derivative without a rule", error.Message);
                    continue;
                }

                var point = new Rational((int)Math.Round(at * 10), 10);
                var h = new Rational(1, 1_000_000_000);
                Rational At(Expression e, Rational v) =>
                    e.Evaluate(EvaluationContext.For(new Dictionary<string, Rational> { ["x"] = v }).WithDigits(40));
                var quotient = ((At(f, point + h) - At(f, point - h)) / (2 * h)).ToDouble();
                var value = At(derivative, point).ToDouble();
                Assert.True(Math.Abs(quotient - value) <= 1e-9 * Math.Max(1, Math.Abs(quotient)),
                    $"{method.Name}, argument {position}: {derivative} = {value}, quotient {quotient}");
                checkedMembers++;
            }
        }

        Assert.True(checkedMembers > 75, $"only {checkedMembers} checked");

        // orders and parameters are refused, not treated as constants
        Assert.Throws<NotSupportedException>(() => Fn.BesselJ(X, X).Differentiate(X));
        Assert.Throws<NotSupportedException>(() => Fn.Polygamma(X, 2).Differentiate(X));
        Assert.Throws<NotSupportedException>(() => Fn.Hypergeometric2F1(X, 1, 2, X).Differentiate(X));
    }

    private static bool IsParameterOrOrder(string name, int count, int position) =>
        name.StartsWith("Bessel", StringComparison.Ordinal) && position == 0
        || name is "Polygamma" && position == 0
        || name.StartsWith("Hypergeometric", StringComparison.Ordinal) && position < count - 1;

    private static Expression Other(string name, int position) => name switch
    {
        "Hypergeometric1F1" or "Hypergeometric2F1" => position + 1,
        "BesselJ" or "BesselY" or "BesselI" or "BesselK" or "Polygamma" when position == 0 => 2,
        "EllipticPi" => position == 0 ? new Rational(1, 3) : new Rational(1, 2),
        _ => new Rational(7, 10),
    };

    [Theory]
    [InlineData("Gamma", @"\Gamma\left(x\right)")]
    [InlineData("Digamma", @"\psi\left(x\right)")]
    [InlineData("Zeta", @"\zeta\left(x\right)")]
    [InlineData("InverseErf", @"\operatorname{erf}^{-1}\left(x\right)")]
    [InlineData("Si", @"\operatorname{Si}\left(x\right)")]
    [InlineData("Li", @"\operatorname{li}\left(x\right)")]
    [InlineData("Factorial", @"x!")]
    [InlineData("Log10", @"\log_{10} x")]
    public void LatexInTheUsualNotation(string member, string latex) =>
        Assert.Equal(latex, ((Expression)typeof(Fn).GetMethod(member, [typeof(Expression)])!.Invoke(null, [X])!).ToLatex());

    [Fact]
    public void LatexOfSeveralArguments()
    {
        Assert.Equal(@"\mathrm{B}\left(x, 2\right)", Fn.Beta(X, 2).ToLatex());
        Assert.Equal(@"J_{2}\left(x\right)", Fn.BesselJ(2, X).ToLatex());
        Assert.Equal(@"K_{x}\left(x\right)", Fn.BesselK(X, X).ToLatex());
        Assert.Equal(@"\psi^{\left(1\right)}\left(x\right)", Fn.Polygamma(1, X).ToLatex());
        Assert.Equal(@"{}_{1}F_{1}\left(1; 2; x\right)", Fn.Hypergeometric1F1(1, 2, X).ToLatex());
        Assert.Equal(@"{}_{2}F_{1}\left(1, 2; 3; x\right)", Fn.Hypergeometric2F1(1, 2, 3, X).ToLatex());
        Assert.Equal(@"\left(x + 1\right)!", Fn.Factorial(X + 1).ToLatex());
        Assert.Equal(@"\left(\Gamma\left(x\right)\right)^{2}", Expression.Pow(Fn.Gamma(X), 2).ToLatex());
    }
}
