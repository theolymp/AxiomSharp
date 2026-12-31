using System.Buffers.Binary;
using System.Reflection;
using System.Reflection.Emit;
using Xunit;

namespace AxiomSharp.IntegrationTests;

/// <summary>
/// Static fields of two types must not need each other. CoreCLR may initialise a type as late as the first access to a static
/// field, the runtime in the browser already does it at the first call of a method; in a circle one of them sees null.
/// </summary>
public class StaticInitializationTests
{
    private static readonly Dictionary<short, OpCode> Codes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null)!).ToDictionary(c => c.Value);

    [Fact]
    public void StaticInitialisersDoNotFormACircle()
    {
        var needs = Directory
            .GetFiles(AppContext.BaseDirectory, "AxiomSharp*.dll")
            .Select(Path.GetFileNameWithoutExtension)
            .Where(n => !n!.EndsWith("Tests", StringComparison.Ordinal) && n != "AxiomSharp.Analyzers" && n != "AxiomSharp.Generators")
            .SelectMany(n => Assembly.Load(n!).GetTypes())
            .Where(t => t.TypeInitializer is not null)
            .ToDictionary(t => t, Needed);

        Assert.True(needs.Count > 100, "The library has many types with static fields."); // the scan found them
        Assert.Equal([], Circles(needs));
    }

    [Fact]
    public void ACircleIsFound()
    {
        var needs = new[] { typeof(First), typeof(Second) }.ToDictionary(t => t, Needed);
        Assert.Single(Circles(needs));
    }

    // the shape that broke in the browser: only a method is called in one direction
    private static class First
    {
        internal static readonly string Name = Second.Text(1);
    }

    private static class Second
    {
        internal static readonly int Length = First.Name.Length;

        internal static string Text(int n) => n.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private static List<string> Circles(Dictionary<Type, HashSet<Type>> needs)
    {
        var found = new List<string>();
        var done = new HashSet<Type>();
        var path = new List<Type>();
        void Visit(Type type)
        {
            if (path.IndexOf(type) is >= 0 and var start)
            {
                found.Add(string.Join(" -> ", path.Skip(start).Append(type).Select(t => t.FullName)));
                return;
            }

            if (!needs.TryGetValue(type, out var next) || !done.Add(type))
            {
                return;
            }

            path.Add(type);
            foreach (var other in next)
            {
                Visit(other);
            }

            path.RemoveAt(path.Count - 1);
        }

        foreach (var type in needs.Keys)
        {
            Visit(type);
        }

        return found;
    }

    // the types whose static fields, methods or constructors the static initialiser uses directly
    private static HashSet<Type> Needed(Type type)
    {
        var il = type.TypeInitializer!.GetMethodBody()!.GetILAsByteArray()!;
        var result = new HashSet<Type>();
        var arguments = type.IsGenericType ? type.GetGenericArguments() : null;
        for (var i = 0; i < il.Length;)
        {
            var code = il[i] == 0xFE ? Codes[(short)(0xFE00 | il[i + 1])] : Codes[il[i]];
            i += code.Size;
            var operand = il.AsSpan(i);
            if (code == OpCodes.Call || code == OpCodes.Newobj || code == OpCodes.Ldsfld || code == OpCodes.Ldsflda)
            {
                var member = type.Module.ResolveMember(BinaryPrimitives.ReadInt32LittleEndian(operand), arguments, null)!;
                if (member.DeclaringType is { } owner)
                {
                    owner = owner.IsGenericType ? owner.GetGenericTypeDefinition() : owner;
                    if (owner != type)
                    {
                        result.Add(owner);
                    }
                }
            }

            i += code.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + 4 * BinaryPrimitives.ReadInt32LittleEndian(operand),
                _ => 4,
            };
        }

        return result;
    }
}
