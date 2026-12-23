using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Calculus.Tests;

/// <summary>Simplification must not exchange a symbol for another one of the same name.</summary>
public class SymbolPreservationTests
{
    [Fact]
    public void Tidy_and_cancelling_keep_the_symbol_and_its_domain()
    {
        using var scope = new SymbolScope();
        scope.Variable(out var p, Domain.PositiveReals);
        scope.Variable(out var q, Domain.PositiveReals);
        foreach (var e in new[] { (p * p).Tidy(), (p * p + p - 3 * p).Tidy(), ((p * p - 1) / (p - 1)).Simplify(), ((p * p - q * q) / (p - q)).Simplify() })
        {
            Assert.All(e.GetSymbols(), s => Assert.True(s == p.Symbol || s == q.Symbol));
        }

        Assert.True(Assumptions.IsPositive((p * p).Tidy()));
    }

    [Fact]
    public void Different_symbols_of_the_same_name_do_not_cancel()
    {
        using var first = new SymbolScope();
        using var second = new SymbolScope();
        var a = first.Variable("a", Domain.PositiveReals);
        var b = second.Variable("a", Domain.Reals);
        Assert.Equal(2, ((a * a - 1) / (b - 1)).Simplify().GetSymbols().Count);
    }

    // u, dv and the functions of a product contain the same variable: own symbols and shared ones give the same values
    [Fact]
    public void Rules_with_two_functions_treat_the_variable_of_both_alike()
    {
        using var scope = new SymbolScope();
        var own = scope.Variable("x", Domain.PositiveReals);
        var shared = Expression.Variable("x");
        Expression[] Results(VariableExpression x) =>
        [
            IntegrationMethods.IntegrationByParts(x, Expression.Exp(x), x),            // (x - 1) e^x
            Integration.IntegrateByParts(x, Expression.Exp(x), x),
            IntegralTables.IntegrateByParts(x, Expression.Exp(x), x)!.Integral!,
            HigherDerivatives.LeibnizRule(x * x, Expression.Exp(x), x, 2),        // (x^2 + 4x + 2) e^x
        ];
        double[] expected = [Math.Exp(2), Math.Exp(2), Math.Exp(2), 14 * Math.Exp(2)];
        foreach (var x in new[] { shared, own })
        {
            foreach (var (value, e) in expected.Zip(Results(x)))
            {
                Assert.Equal(x.Symbol, Assert.Single(e.GetSymbols()));
                Assert.Equal(value, e.Evaluate(x.Is(2)).ToDouble(), 1e-9);
            }
        }
    }

    [Fact]
    public void Antiderivatives_keep_the_symbol()
    {
        using var scope = new SymbolScope();
        scope.Variable(out var x, Domain.PositiveReals);
        var f = x * x - 3 * x;
        Expression[] results =
        [
            Integration.Antiderivative(f, x), Antiderivatives.TryIntegrate(f, x)!, RischIntegration.Integrate(f, x).Antiderivative!,
            IntegralTables.LookupIntegral(f, x).Integral!, SpecialFunctionIntegrals.IntegrateByParts(f, x, x).Result,
        ];
        Assert.All(results, r => Assert.Equal(x.Symbol, Assert.Single(r.GetSymbols())));
        Assert.DoesNotContain("_(", IntegralTables.LookupIntegral(f, x).IntegralForm);   // no temporary names in the text
    }

    [Fact]
    public void Worked_solutions_name_the_original_symbols()
    {
        using var scope = new SymbolScope();
        scope.Variable(out var x, Domain.PositiveReals);
        scope.Variable(out var n, Domain.Integers);
        scope.Variable(out var z, Domain.Reals);
        var integral = Steps.Capture(() => (x * Expression.Exp(x)).Integrate(x));
        var transform = Steps.Capture(() => Transforms.ZTransform.Transform(n * n, n, z));      // z (z + 1) / (z - 1)^3
        Assert.NotEmpty(integral.Steps);
        foreach (var step in integral.Steps.Concat(transform.Steps))
        {
            Assert.DoesNotContain("(1)}", step.Formula ?? "");
            Assert.DoesNotContain("_(", step.Description + step.Formula);
            Assert.DoesNotContain("Euclid", step.Description);        // cancelling a fraction is one step
        }
        Assert.Equal(z.Symbol, Assert.Single(transform.Value.GetSymbols()));
        Assert.Equal(6, transform.Value.Evaluate(z.Is(2)).ToDouble(), 1e-12);
    }
}
