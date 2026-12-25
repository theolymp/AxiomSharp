using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Xunit;

namespace AxiomSharp.IntegrationTests;

/// <summary>
/// Guards the internals against exact values that decide something after a detour through <c>double</c>: a line in <c>src</c>
/// that casts, rounds or compares a <c>ToDouble()</c> result needs a line with a reason in <c>DoubleCastAllowlist.txt</c>.
/// The scan is textual and line by line; a result stored in a variable first is not seen.
/// </summary>
public class DoubleCastGuardTests
{
    private static readonly Regex Dangerous = new(string.Join('|',
        @"\((?:int|long|uint|ulong|BigInteger)\)[^;]*ToDouble\(",
        @"(?:(?:Math|double)\.(?:Floor|Ceiling|Round|Truncate)|new BigInteger)\([^;]*ToDouble\(",
        @"ToDouble\([^()]*\)\)*\s(?:<=|>=|==|!=|<|>)\s",
        @"\s(?:<=|>=|==|!=|<|>)\s(?:-|Math\.Abs\()?[\w.]*ToDouble\("), RegexOptions.Compiled);

    [Fact]
    public void EveryCastRoundingOrComparisonOfADoubleConversionIsAllowed()
    {
        var allowed = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "DoubleCastAllowlist.txt"))
            .Where(l => l.Length > 0 && l[0] != '#')
            .Select(l => l.Split(" | "))
            .ToList();
        Assert.All(allowed, a => Assert.True(a.Length == 3 && a[2].Length > 0, $"'{string.Join(" | ", a)}' needs file | code | reason"));

        var used = new bool[allowed.Count];
        var violations = new List<string>();
        var source = SourceDirectory();
        foreach (var file in Directory.EnumerateFiles(source, "*.cs", SearchOption.AllDirectories))
        {
            var name = Path.GetRelativePath(source, file).Replace('\\', '/');
            if (name.Split('/').Any(part => part is "bin" or "obj"))
            {
                continue;
            }

            foreach (var line in File.ReadLines(file))
            {
                var code = line.Split("//")[0];
                if (!Dangerous.IsMatch(code))
                {
                    continue;
                }

                int entry = allowed.FindIndex(a => a[0] == name && code.Contains(a[1], StringComparison.Ordinal));
                if (entry < 0)
                {
                    violations.Add($"{name} | {code.Trim()}");
                }
                else
                {
                    used[entry] = true;
                }
            }
        }

        Assert.True(violations.Count == 0, "Decide exactly, or add a line with a reason:\n" + string.Join('\n', violations));
        var stale = allowed.Where((_, i) => !used[i]).Select(a => $"{a[0]} | {a[1]}").ToList();
        Assert.True(stale.Count == 0, "Stale allowlist lines:\n" + string.Join('\n', stale));
    }

    // the build output may lie outside the repository, so start from this source file
    private static string SourceDirectory([CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "src"));
}
