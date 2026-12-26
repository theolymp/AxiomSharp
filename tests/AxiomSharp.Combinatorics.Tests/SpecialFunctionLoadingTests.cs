using System.Reflection;
using System.Runtime.Loader;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Combinatorics.Tests;

/// <summary>Special functions are found without any earlier use of the module that defines them.</summary>
public class SpecialFunctionLoadingTests
{
    // own copies of the assemblies, as in a process that has just started
    private sealed class FreshContext() : AssemblyLoadContext(nameof(FreshContext), isCollectible: true)
    {
        protected override Assembly? Load(AssemblyName assemblyName) => assemblyName.Name!.StartsWith("AxiomSharp.", StringComparison.Ordinal)
            ? LoadFromAssemblyPath(Path.Combine(AppContext.BaseDirectory, assemblyName.Name + ".dll"))
            : null;
    }

    [Fact]
    public void Gamma_is_known_before_its_module_is_used()
    {
        var (context, number, evaluation) = Fresh();
        var five = Activator.CreateInstance(number, 5);
        Assert.DoesNotContain(context.Assemblies, a => a.GetName().Name == "AxiomSharp.AdvancedFunctions");
        var value = evaluation.GetType().GetMethod(nameof(EvaluationContext.CallFunction))!.Invoke(evaluation, ["gamma", five]);
        Assert.Equal("24", value!.ToString());                                                   // 4!
    }

    [Fact]
    public void A_function_of_the_user_survives_the_loading()
    {
        var (context, number, evaluation) = Fresh();
        var core = number.Assembly;
        var registry = core.GetType(typeof(FunctionRegistry).FullName!)!;
        var signature = registry.GetMethod(nameof(FunctionRegistry.Register))!;

        // x -> |x| under the name zeta, taken from the table itself
        object?[] lookup = ["abs", null];
        Assert.Equal(true, registry.GetMethod(nameof(FunctionRegistry.TryGet))!.Invoke(null, lookup));
        signature.Invoke(null, ["zeta", lookup[1]]);
        var call = evaluation.GetType().GetMethod(nameof(EvaluationContext.CallFunction))!;
        call.Invoke(evaluation, ["gamma", Activator.CreateInstance(number, 5)]);
        Assert.Contains(context.Assemblies, a => a.GetName().Name == "AxiomSharp.AdvancedFunctions");
        Assert.Equal("7", call.Invoke(evaluation, ["zeta", Activator.CreateInstance(number, -7)])!.ToString());
    }

    private static (FreshContext Context, Type Number, object Evaluation) Fresh()
    {
        var context = new FreshContext();
        var core = context.LoadFromAssemblyName(typeof(Rational).Assembly.GetName());
        var number = core.GetType(typeof(Rational).FullName!)!;
        var evaluation = core.GetType(typeof(EvaluationContext).FullName!)!
            .GetProperty(nameof(EvaluationContext.Empty), BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!;
        return (context, number, evaluation);
    }
}
