using AxiomSharp.Core.Expressions;
using Xunit;

namespace AxiomSharp.Tests.Core;

public class SubstituteSharedTreeTests
{
    /// <summary>
    /// Once two symbols share a name anywhere in the process, resolving a name must check for ambiguity by walking
    /// the tree. A tree that reuses sub-expressions (each level uses the previous one twice: 2^40 paths, 41 distinct
    /// nodes) must be walked once per distinct node, otherwise the walk would outlast the test run.
    /// </summary>
    [Fact(Timeout = 20000)]
    public async Task Symbols_of_a_tree_with_shared_nodes_are_collected_in_linear_time()
    {
        var x = new SymbolScope().Variable("x");
        _ = new SymbolScope().Variable("x");           // a homonym: names are now ambiguous across scopes

        Expression e = x;
        for (int i = 0; i < 40; i++)
        {
            e = e + e;
        }

        var (count, named) = await Task.Run(() => (e.GetSymbols().Count, e.SymbolNamed("x")));
        Assert.Equal(1, count);
        Assert.Same(((VariableExpression)x).Symbol, named);
    }

    /// <summary>
    /// The ambiguity check of <c>Substitute(name, …)</c> runs once per call, not once per level of the tree:
    /// with a homonym in the process, a chain 3000 levels deep must still substitute quickly.
    /// </summary>
    [Fact(Timeout = 20000)]
    public async Task Substitution_by_name_checks_homonyms_once_per_call()
    {
        var x = new SymbolScope().Variable("x");
        _ = new SymbolScope().Variable("x");

        Expression e = x;
        for (int i = 1; i <= 3000; i++)
        {
            e = e + i;
        }

        var g = await Task.Run(() => e.Substitute("x", 0));
        Assert.Equal(new AxiomSharp.Core.NumberSystems.Rational(3000 * 3001 / 2), g.Evaluate());
    }
}
