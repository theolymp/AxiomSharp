#nullable enable

using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Core.Solving;
using Xunit;
using Domain = AxiomSharp.Core.Expressions.Domain;

namespace AxiomSharp.Tests.Core.Solving;

/// <summary>Domains and guards of the unknowns in <see cref="EquationSolver.SolveSystem(Expression[], VariableList)"/>.</summary>
public class SystemDomainTests
{
    private static readonly EquationSolver Solver = new();

    private static Rational Value(Expression e) => e.Evaluate(new Dictionary<string, Rational>());

    [Fact]
    public void AValueOutsideTheDomainDiscardsTheWholeTuple()
    {
        // x + y = 3, x - y = 5 gives x = 4, y = -1, and -1 is not a natural number
        var scope = new SymbolScope();
        scope.Variable(out var x);
        scope.Variable(out var y, Domain.Naturals);
        var r = Solver.SolveSystem([x + y - 3, x - y - 5], [x, y]);
        Assert.Empty(r.Solutions);
        Assert.Equal(new Rational(-1), Value(Assert.Single(r.Discarded).Solution));
    }

    [Fact]
    public void AnAllowedTupleIsKept()
    {
        // x + y = 3, x - y = 1 gives x = 2, y = 1
        var scope = new SymbolScope();
        scope.Natural(out var x);
        scope.Natural(out var y);
        var r = Solver.SolveSystem([x + y - 3, x - y - 1], [x, y]);
        Assert.Equal([new Rational(2), new Rational(1)], r.Solutions.Select(Value));
        Assert.Empty(r.Discarded);
    }

    [Theory]
    // x + y = 3 with x - y = 1 gives (2, 1), which violates x < y; x - y = -1 gives (1, 2), which satisfies it
    [InlineData(1, 0)]
    [InlineData(-1, 2)]
    public void AGuardRelatingTwoUnknownsIsChecked(int difference, int count)
    {
        var scope = new SymbolScope();
        scope.Real(out var x);
        scope.Real(out var y);
        x.Guard(x < y, "x below y");
        var r = Solver.SolveSystem([x + y - 3, x - y - difference], [x, y]);
        Assert.Equal(count, r.Solutions.Length);
        Assert.Empty(r.Requirements);
    }

    [Fact]
    public void ASymbolicTupleStatesWhatItNeeds()
    {
        // x = a, y = 2a with natural x and y needs a to be at least 0
        var scope = new SymbolScope();
        scope.Natural(out var x);
        scope.Natural(out var y);
        scope.Variable(out var a);
        var r = Solver.SolveSystem([x - a, y - 2 * a], [x, y]);
        Assert.Equal(2, r.Solutions.Length);
        Assert.NotEmpty(r.Requirements);
    }
}
