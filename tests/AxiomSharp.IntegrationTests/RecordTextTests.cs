using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using Xunit;

namespace AxiomSharp.IntegrationTests;

/// <summary>
/// The text a record generates prints a collection as its type name. Every public record with such a property therefore
/// writes its own <c>ToString</c> or <c>PrintMembers</c>.
/// </summary>
public class RecordTextTests
{
    [Fact]
    public void NoPublicRecordPrintsACollectionAsItsTypeName()
    {
        var offenders = Directory
            .GetFiles(AppContext.BaseDirectory, "AxiomSharp*.dll")
            .Select(Path.GetFileNameWithoutExtension)
            .Where(n => !n!.EndsWith("Tests", StringComparison.Ordinal) && n != "AxiomSharp.Analyzers" && n != "AxiomSharp.Generators")
            .SelectMany(n => Assembly.Load(n!).GetExportedTypes())
            .Where(t => PrintMembers(t) is not null && IsGenerated(t.GetMethod("ToString", Type.EmptyTypes)!))
            .Select(t => (Type: t, Properties: CollectionsPrinted(t).ToList()))
            .Where(x => x.Properties.Count > 0)
            .Select(x => $"{x.Type.Assembly.GetName().Name}: {x.Type.FullName} [{string.Join(", ", x.Properties)}]")
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.True(offenders.Count == 0, $"{offenders.Count} records:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
    }

    private static MethodInfo? PrintMembers(Type type)
        => type.GetMethod("PrintMembers", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, [typeof(System.Text.StringBuilder)]);

    private static bool IsGenerated(MethodInfo method) => method.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false);

    // the generated PrintMembers of each level prints the public fields and properties of that level
    private static IEnumerable<string> CollectionsPrinted(Type type)
    {
        for (var level = type; level is not null && PrintMembers(level) is { } print && IsGenerated(print); level = level.BaseType)
        {
            const BindingFlags Declared = BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly;
            var members = level.GetProperties(Declared)
                .Where(p => p.GetIndexParameters().Length == 0 && p.CanRead && p.GetMethod!.GetBaseDefinition().DeclaringType == p.DeclaringType)
                .Select(p => (p.Name, Type: p.PropertyType))
                .Concat(level.GetFields(Declared).Select(f => (f.Name, Type: f.FieldType)));
            foreach (var (name, member) in members)
            {
                if (PrintsAsTypeName(member))
                {
                    yield return name;
                }
            }
        }
    }

    private static bool PrintsAsTypeName(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type.IsGenericType && typeof(ITuple).IsAssignableFrom(type))
        {
            return type.GetGenericArguments().Any(PrintsAsTypeName);
        }

        if (type == typeof(string) || !typeof(IEnumerable).IsAssignableFrom(type))
        {
            return false;
        }

        // a sequence type of this library with a text of its own is fine
        var text = type.IsInterface || type.IsArray ? null : type.GetMethod("ToString", Type.EmptyTypes);
        return text is null || text.DeclaringType!.Assembly.GetName().Name?.StartsWith("AxiomSharp", StringComparison.Ordinal) != true;
    }
}
