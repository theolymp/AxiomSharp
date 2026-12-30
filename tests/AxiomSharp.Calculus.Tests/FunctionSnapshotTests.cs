using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>
/// Pins the printed forms (text, LaTeX, derivative) of function nodes by name, so that introducing typed members and
/// name constants cannot change any output.
/// </summary>
public class FunctionSnapshotTests
{
    private static readonly string[] Names =
    [
        "sin", "cos", "tan", "cot", "sec", "csc", "asin", "acos", "atan", "acot", "arcsin", "sinh", "cosh", "tanh", "coth",
        "sech", "csch", "arsinh", "arcosh", "artanh", "exp", "ln", "sqrt", "cbrt", "log10", "log2", "abs", "sign", "sgn", "floor",
        "ceil", "kronecker", "heaviside", "step", "delta", "rect", "gamma", "lngamma", "loggamma", "Gamma", "digamma", "factorial",
        "zeta", "erf", "erfc", "erfi", "InverseErf", "ei", "Ei", "si", "Si", "ci", "Ci", "cin", "li", "lambertw", "lambertwm",
        "EllipticK", "EllipticE", "besselj0", "besselj1", "besseli0", "polygamma1",
    ];

    private static string Line(string name)
    {
        var x = Expression.Variable("x");
        var f = Expression.Function(name, x);
        return $"{name} | {f} | {f.ToLatex()} | {SymbolicDifferentiation.Differentiate(f, "x")}";
    }

    [Fact]
    public void OutputDoesNotChange()
    {
        var actual = string.Join("\n", Names.Select(Line));
        if (Environment.GetEnvironmentVariable("AXIOM_SNAPSHOT") is { } path)
        {
            File.WriteAllText(path, actual);
        }

        // a checkout with CRLF line ends carries them into the raw string literal
        Assert.Equal(Expected.ReplaceLineEndings("\n"), actual);
    }

    private const string Expected = """
        sin | sin(x) | \sin x | cos(x)
        cos | cos(x) | \cos x | (-sin(x))
        tan | tan(x) | \tan x | (1 / (cos(x)^2))
        cot | cot(x) | \cot x | (-(1 / (sin(x)^2)))
        sec | sec(x) | \sec x | (sec(x) * tan(x))
        csc | csc(x) | \csc x | (-(csc(x) * cot(x)))
        asin | asin(x) | \arcsin x | (1 / ((1 - (x^2))^(1/2)))
        acos | acos(x) | \arccos x | (-(1 / ((1 - (x^2))^(1/2))))
        atan | atan(x) | \arctan x | (1 / (1 + (x^2)))
        acot | acot(x) | \operatorname{acot} x | (-(1 / (1 + (x^2))))
        arcsin | arcsin(x) | \arcsin x | (1 / ((1 - (x^2))^(1/2)))
        sinh | sinh(x) | \sinh x | cosh(x)
        cosh | cosh(x) | \cosh x | sinh(x)
        tanh | tanh(x) | \tanh x | (1 / (cosh(x)^2))
        coth | coth(x) | \coth x | (-(1 / (sinh(x)^2)))
        sech | sech(x) | \operatorname{sech} x | (-(sech(x) * tanh(x)))
        csch | csch(x) | \operatorname{csch} x | (-(csch(x) * coth(x)))
        arsinh | arsinh(x) | \operatorname{arsinh} x | (1 / (((x^2) + 1)^(1/2)))
        arcosh | arcosh(x) | \operatorname{arcosh} x | (1 / (((x^2) - 1)^(1/2)))
        artanh | artanh(x) | \operatorname{artanh} x | (1 / (1 - (x^2)))
        exp | exp(x) | e^{x} | exp(x)
        ln | ln(x) | \ln x | (1 / x)
        sqrt | sqrt(x) | \sqrt{x} | (1 / (2 * (x^(1/2))))
        cbrt | cbrt(x) | \sqrt[3]{x} | (1 / (3 * (x^(2/3))))
        log10 | log10(x) | \log_{10} x | (1 / (x * ln(10)))
        log2 | log2(x) | \log_{2} x | (1 / (x * ln(2)))
        abs | abs(x) | \left|x\right| | sgn(x)
        sign | sign(x) | \operatorname{sign} x | 0
        sgn | sgn(x) | \operatorname{sgn} x | 0
        floor | floor(x) | \lfloor x \rfloor | 0
        ceil | ceil(x) | \lceil x \rceil | 0
        kronecker | kronecker(x) | \delta\left[x\right] | kronecker'(x)
        heaviside | heaviside(x) | u\left(x\right) | delta(x)
        step | step(x) | u\left(x\right) | delta(x)
        delta | delta(x) | \delta\left(x\right) | delta'(x)
        rect | rect(x) | \operatorname{rect} x | (delta((x + 1/2)) - delta((x - 1/2)))
        gamma | gamma(x) | \Gamma\left(x\right) | (gamma(x) * digamma(x))
        lngamma | lngamma(x) | \ln\Gamma x | digamma(x)
        loggamma | loggamma(x) | \operatorname{loggamma} x | digamma(x)
        Gamma | Gamma(x) | \Gamma\left(x\right) | (gamma(x) * digamma(x))
        digamma | digamma(x) | \psi\left(x\right) | polygamma1(x)
        factorial | factorial(x) | x! | (gamma((x + 1)) * digamma((x + 1)))
        zeta | zeta(x) | \zeta\left(x\right) | zeta'(x)
        erf | erf(x) | \operatorname{erf} x | ((2 / (pi^(1/2))) * exp((-(x^2))))
        erfc | erfc(x) | \operatorname{erfc} x | (-((2 / (pi^(1/2))) * exp((-(x^2)))))
        erfi | erfi(x) | \operatorname{erfi} x | ((2 / (pi^(1/2))) * exp((x^2)))
        InverseErf | InverseErf(x) | \operatorname{erf}^{-1}\left(x\right) | (1/2 * ((pi^(1/2)) * exp((InverseErf(x)^2))))
        ei | ei(x) | \operatorname{Ei}\left(x\right) | (exp(x) / x)
        Ei | Ei(x) | \operatorname{Ei}\left(x\right) | (exp(x) / x)
        si | si(x) | \operatorname{Si}\left(x\right) | (sin(x) / x)
        Si | Si(x) | \operatorname{Si}\left(x\right) | (sin(x) / x)
        ci | ci(x) | \operatorname{Ci}\left(x\right) | (cos(x) / x)
        Ci | Ci(x) | \operatorname{Ci}\left(x\right) | (cos(x) / x)
        cin | cin(x) | \operatorname{Cin}\left(x\right) | ((1 - cos(x)) / x)
        li | li(x) | \operatorname{li}\left(x\right) | (1 / ln(x))
        lambertw | lambertw(x) | W_{0}\left(x\right) | (exp((-lambertw(x))) / (1 + lambertw(x)))
        lambertwm | lambertwm(x) | W_{-1}\left(x\right) | (exp((-lambertwm(x))) / (1 + lambertwm(x)))
        EllipticK | EllipticK(x) | K\left(x\right) | ((EllipticE(x) / (x * (1 - (x^2)))) - (EllipticK(x) / x))
        EllipticE | EllipticE(x) | E\left(x\right) | ((EllipticE(x) - EllipticK(x)) / x)
        besselj0 | besselj0(x) | J_{0}\left(x\right) | (-besselj1(x))
        besselj1 | besselj1(x) | J_{1}\left(x\right) | (1/2 * (besselj0(x) - besselj2(x)))
        besseli0 | besseli0(x) | I_{0}\left(x\right) | besseli1(x)
        polygamma1 | polygamma1(x) | \psi^{\left(1\right)}\left(x\right) | polygamma2(x)
        """;
}
