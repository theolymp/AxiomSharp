using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

public class BinomialBesideRadicalResidueTests
{
    private static readonly VariableExpression Z = Expression.Variable("z");

    // All residues of a rational function whose denominator degree exceeds the numerator degree by two or more add up to 0,
    // and the residues of z^(n-1) f(z), with n the denominator degree, add up to 1 (the value of z^n f(z) at infinity).
    [Theory]
    [InlineData("1/((z - 2^(1/3))*(z^3 - 2))", 3)]
    [InlineData("1/((z - 3^(1/2))*(z^3 + 2))", 4)]
    [InlineData("1/((z - 2^(1/3))*(z^6 - 2))", 7)]
    [InlineData("1/((z - 2^(1/4))*(z^4 + 2))", 5)]
    [InlineData("1/((z - 5^(1/2))*(z^4 - 5))", 5)]
    public void BinomialFactorsSplitInTheFieldOfTheRadicals(string function, int poles)
    {
        var f = Expression.Parse(function);
        var residues = ComplexAnalysis.ResidueCalculus.Residues(f, Z);
        Assert.Equal(poles, residues.Count);
        var context = EvaluationContext.Empty.WithDigits(40);
        double re = 0, im = 0;
        foreach (var r in residues)
        {
            re += r.Residue.Real.Evaluate(context).ToDouble();
            im += r.Residue.Imaginary.Evaluate(context).ToDouble();
        }

        Assert.Equal(0, re, 1e-12);
        Assert.Equal(0, im, 1e-12);

        // z^(n-1) f(z) behaves like 1/z at infinity
        var degree = residues.Sum(r => r.Order);
        var moments = ComplexAnalysis.ResidueCalculus.Residues(Expression.Parse($"z^{degree - 1}*({function})"), Z);
        double total = moments.Sum(r => r.Residue.Real.Evaluate(context).ToDouble());
        Assert.Equal(1, total, 1e-12);
    }
}
