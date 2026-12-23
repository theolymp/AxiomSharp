using System.Collections;
using System.Reflection;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using Xunit;

namespace AxiomSharp.Docs.Tests;

/// <summary>
/// Many algorithms identify a variable by its name. Every public static function that takes formulas and a variable is therefore called
/// twice, with shared variables and with those of a <see cref="SymbolScope"/>: the results must have the same values.
/// </summary>
public class OwnSymbolTests
{
    // numbers its integration constants C1, C2, ... on purpose
    private static readonly string[] Excluded = ["CalculusExtensions.IntegrateStrict"];

    private static readonly Dictionary<string, Rational> Point = new()
    {
        ["x"] = new(3, 2),
        ["y"] = new(5, 7),
        ["t"] = new(2, 3),
        ["u"] = new(4, 3),
        ["C"] = 1,
        ["C1"] = 1,
        ["C2"] = 2,
    };

    private static Expression[] First(VariableExpression x, VariableExpression y)
        => [x * x - 3 * x + 2, (x * x - 1) / (x + 1), x * x * y - y, Expression.Sin(x) * y, Expression.Exp(2 * x) * x, x * x * x + y * y * x];

    private static Expression[] Further(VariableExpression x, VariableExpression y) => [x, Expression.Exp(x), x * y + 1];

    [Fact]
    public void Own_symbols_give_the_same_values_as_shared_ones()
    {
        using var scope = new SymbolScope();
        VariableExpression[] own = [scope.Variable("x", Domain.Reals), scope.Variable("y", Domain.Reals)];
        VariableExpression[] shared = [Expression.Variable("x"), Expression.Variable("y")];
        var different = new List<string>();
        int compared = 0;
        foreach (var method in Candidates())
        {
            var parameters = method.GetParameters();
            int second = parameters.Count(p => p.ParameterType == typeof(Expression)) > 1 ? 3 : 1;
            for (int i = 0; i < 6; i++)
            {
                for (int j = 0; j < second; j++)
                {
                    string a = Call(method, parameters, shared, i, j), b = Call(method, parameters, own, i, j);
                    compared++;
                    if (a != b)
                    {
                        different.Add($"{method.DeclaringType!.Name}.{method.Name} [{i}, {j}]: {a} <> {b}");
                    }
                }
            }
        }
        Assert.True(compared > 1000, $"only {compared} calls");
        Assert.True(different.Count == 0, string.Join("\n", different.Take(20)));
    }

    private static IEnumerable<MethodInfo> Candidates()
    {
        static bool Known(ParameterInfo p) => p.HasDefaultValue || p.ParameterType == typeof(Expression) || p.ParameterType == typeof(Expression[])
            || p.ParameterType == typeof(VariableExpression) || p.ParameterType == typeof(int) || p.ParameterType == typeof(Rational);
        string[] other = ["Tests", "Analyzers", "Generators"];
        return Directory.GetFiles(AppContext.BaseDirectory, "AxiomSharp.*.dll").Where(f => !other.Any(Path.GetFileName(f)!.Contains)).Order()
            .SelectMany(f => Assembly.LoadFrom(f).GetExportedTypes()).Where(t => !t.ContainsGenericParameters)
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly))
            .Where(m => !m.IsSpecialName && !m.ContainsGenericParameters && !Excluded.Contains($"{m.DeclaringType!.Name}.{m.Name}")
                && m.GetParameters() is { Length: <= 5 } ps && ps.All(Known)
                && ps.Any(p => p.ParameterType == typeof(Expression)) && ps.Any(p => p.ParameterType == typeof(VariableExpression)));
    }

    private static string Call(MethodInfo method, ParameterInfo[] parameters, VariableExpression[] v, int i, int j)
    {
        int formulas = 0, variables = 0;
        object? Argument(ParameterInfo p)
        {
            if (p.ParameterType == typeof(Expression))
            {
                return formulas++ == 0 ? First(v[0], v[1])[i] : Further(v[0], v[1])[j];
            }

            if (p.ParameterType == typeof(Expression[]))
            {
                return new[] { Further(v[0], v[1])[j], First(v[0], v[1])[i] };
            }

            if (p.ParameterType == typeof(VariableExpression))
            {
                return v[Math.Min(variables++, 1)];
            }

            if (p.HasDefaultValue)
            {
                return p.DefaultValue;
            }

            return p.ParameterType == typeof(int) ? 2 : (object)Rational.One;
        }
        try { return Show(method.Invoke(null, [.. parameters.Select(Argument)]), 0); }
        catch (TargetInvocationException e) { return e.InnerException!.GetType().Name; }
    }

    // the value of a result: formulas at a fixed point, records by their properties
    private static string Show(object? o, int depth)
    {
        switch (o)
        {
            case null: return "null";
            case Expression e:
                try { return Math.Round(e.Evaluate(Point).ToDouble(), 7).ToString(System.Globalization.CultureInfo.InvariantCulture); }
                catch (Exception) { return e.ToString(); }
            case string or bool or int or double or Rational or Enum: return o.ToString()!;
            case IEnumerable s: return depth > 2 ? "" : $"[{string.Join(", ", s.Cast<object?>().Take(12).Select(x => Show(x, depth + 1)))}]";
        }
        if (depth > 1 || o.GetType().Namespace?.StartsWith("AxiomSharp", StringComparison.Ordinal) != true)
        {
            return "";
        }

        return $"{{{string.Join("; ", o.GetType().GetProperties().Where(p => p.GetIndexParameters().Length == 0).Select(p =>
        {
            try { return $"{p.Name} = {Show(p.GetValue(o), depth + 1)}"; }
            catch (TargetInvocationException) { return p.Name; }
        }))}}}";
    }
}
