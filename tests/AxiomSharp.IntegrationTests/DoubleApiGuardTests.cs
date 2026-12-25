using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Xunit;

namespace AxiomSharp.IntegrationTests;

/// <summary>
/// Guards the rule "computations are exact, double only at the very end": every public member of the libraries that
/// takes or returns <see cref="double"/>, <see cref="float"/> or <see cref="Complex"/> (or returns a record holding only such data) needs an exact sibling or a
/// line with a reason in <c>DoubleApiAllowlist.txt</c>.
/// </summary>
/// <remarks>
/// An <em>exact sibling</em> is a public member of the same type (or of its registered counterpart type) with the same
/// name, or the name followed by <c>Exact</c>, whose signature has no machine floating-point type. Conversion operators,
/// <c>ToDouble</c>/<c>FromDouble</c> and record <c>Deconstruct</c> are exempt: converting is their purpose.
/// </remarks>
public class DoubleApiGuardTests
{
    // double-based types whose exact siblings live in another type
    private static readonly Dictionary<string, string[]> Counterparts = new()
    {
        ["AxiomSharp.AdvancedFunctions.SpecialFunctions"] = ["AxiomSharp.AdvancedFunctions.RationalSpecialFunctions"],
        ["AxiomSharp.Control.KalmanFilter"] = ["AxiomSharp.Control.RationalKalmanFilter"],
    };

    private const BindingFlags Declared = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly Lazy<Assembly[]> Libraries = new(() => Directory
        .GetFiles(AppContext.BaseDirectory, "AxiomSharp*.dll")
        .Select(Path.GetFileNameWithoutExtension)
        .Where(n => !n!.EndsWith("Tests", StringComparison.Ordinal) && n != "AxiomSharp.Analyzers" && n != "AxiomSharp.Generators")
        .Select(n => Assembly.Load(n!))
        .ToArray());

    private static bool IsFloating(Type t)
    {
        if (t == typeof(double) || t == typeof(float) || t == typeof(Complex))
        {
            return true;
        }

        if (t.HasElementType)
        {
            return IsFloating(t.GetElementType()!);
        }

        return t.IsGenericType && t.GetGenericArguments().Any(IsFloating);
    }

    private static IEnumerable<Type> Signature(MemberInfo member) => member switch
    {
        MethodInfo m => m.GetParameters().Select(p => p.ParameterType).Append(m.ReturnType),
        ConstructorInfo c => c.GetParameters().Select(p => p.ParameterType),
        PropertyInfo p => p.GetIndexParameters().Select(x => x.ParameterType).Append(p.PropertyType),
        FieldInfo f => [f.FieldType],
        _ => [],
    };

    // a record of our own whose data (apart from counts, flags and names) is all floating point, such as sampled results
    private static bool IsFloatingRecord(Type t)
    {
        if (t.Assembly.GetName().Name?.StartsWith("AxiomSharp", StringComparison.Ordinal) != true || t.GetMethod("<Clone>$") is null)
        {
            return false;
        }

        var data = t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(p => p.PropertyType)
            .Where(p => !(p.IsPrimitive && p != typeof(double) && p != typeof(float)) && !p.IsEnum && p != typeof(string))
            .ToArray();
        return data.Length > 0 && data.All(IsFloating);
    }

    private static bool UsesFloating(MemberInfo member) =>
        Signature(member).Any(IsFloating) || (member is MethodInfo m && IsFloatingRecord(m.ReturnType));

    private static IEnumerable<MemberInfo> Members(Type type)
    {
        foreach (var member in type.GetMembers(Declared))
        {
            bool relevant = member switch
            {
                MethodInfo m => !m.IsSpecialName
                    ? m.Name is not ("Deconstruct" or "ToDouble" or "FromDouble") && !m.IsDefined(typeof(CompilerGeneratedAttribute))
                    : m.Name.StartsWith("op_", StringComparison.Ordinal) && m.Name is not ("op_Implicit" or "op_Explicit"),
                ConstructorInfo or PropertyInfo or FieldInfo => true,
                _ => false,
            };
            if (relevant)
            {
                yield return member;
            }
        }
    }

    private static bool HasExactSibling(Type type, MemberInfo member, ILookup<string, Type> byName)
    {
        var owners = new List<Type> { type };
        if (Counterparts.TryGetValue(type.FullName!, out var others))
        {
            owners.AddRange(others.SelectMany(n => byName[n]));
        }

        if (member is ConstructorInfo)
        {
            return owners.Any(o => o.GetConstructors().Any(c => c.GetParameters().Length > 0 && !UsesFloating(c)));
        }

        return owners
            .SelectMany(o => o.GetMember(member.Name).Concat(o.GetMember(member.Name + "Exact")))
            .Any(s => !UsesFloating(s));
    }

    private static string Id(Type type, MemberInfo member) =>
        $"{type.FullName}.{(member is ConstructorInfo ? "ctor" : member.Name)}";

    private static SortedSet<string> Offenders()
    {
        var types = Libraries.Value.SelectMany(a => a.GetExportedTypes())
            .Where(t => !typeof(Delegate).IsAssignableFrom(t) && !t.IsEnum)
            .Where(t => !t.Name.Contains('<')) // compiler-emitted extension blocks; their methods are on the outer class
            .ToArray();
        var byName = types.ToLookup(t => t.FullName!);
        var result = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var type in types)
        {
            foreach (var member in Members(type))
            {
                if (UsesFloating(member) && !HasExactSibling(type, member, byName))
                {
                    result.Add(Id(type, member));
                }
            }
        }

        return result;
    }

    // "Namespace.Type.Member | reason", "Namespace.Type.* | reason" or "Namespace.* | reason"; # starts a comment.
    // A "net10:" or "net11:" prefix limits an entry to that framework.
#if NET11_0_OR_GREATER
    private const string Framework = "net11:", Other = "net10:";
#else
    private const string Framework = "net10:", Other = "net11:";
#endif

    private static List<(string Pattern, string Reason)> Allowlist() =>
        File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "DoubleApiAllowlist.txt"))
            .Select(l => l.Trim())
            .Where(l => l.Length > 0 && l[0] != '#' && !l.StartsWith(Other, StringComparison.Ordinal))
            .Select(l => l.StartsWith(Framework, StringComparison.Ordinal) ? l[Framework.Length..] : l)
            .Select(l => l.Split('|', 2))
            .Select(p => (p[0].Trim(), p.Length > 1 ? p[1].Trim() : ""))
            .ToList();

    private static bool Matches(string pattern, string id) =>
        pattern.EndsWith(".*", StringComparison.Ordinal)
            ? id.StartsWith(pattern[..^1], StringComparison.Ordinal)
            : id == pattern;

    [Fact]
    public void EveryDoubleMemberHasAnExactSiblingOrAReason()
    {
        var allowed = Allowlist();
        var missing = Offenders().Where(id => !allowed.Any(a => Matches(a.Pattern, id))).ToList();
        Assert.True(missing.Count == 0,
            "Public double/float/Complex members without an exact sibling (add one, or a line with a reason to " +
            $"DoubleApiAllowlist.txt):{Environment.NewLine}{string.Join(Environment.NewLine, missing)}");
    }

    [Fact]
    public void AllowlistHasReasonsAndNoStaleEntries()
    {
        var offenders = Offenders();
        var allowed = Allowlist();
        Assert.Empty(allowed.Where(a => a.Reason.Length == 0).Select(a => a.Pattern));
        Assert.Empty(allowed.Where(a => !offenders.Any(id => Matches(a.Pattern, id))).Select(a => a.Pattern));
    }

    [Fact]
    public void ReflectsOverAllLibraries() => Assert.True(Libraries.Value.Length >= 25, $"{Libraries.Value.Length}");
}
