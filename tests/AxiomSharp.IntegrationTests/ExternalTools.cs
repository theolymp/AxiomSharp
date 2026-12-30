using System.Diagnostics;

namespace AxiomSharp.IntegrationTests;

// tests that need a program which is not part of the build: skipped, visibly, when it is not on PATH
internal static class ExternalTools
{
    public static bool Exists(string name) => (Environment.GetEnvironmentVariable("PATH") ?? "")
        .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
        .Any(folder => File.Exists(Path.Combine(folder, name)) || File.Exists(Path.Combine(folder, name + ".exe")));

    // writes the files into a new folder, runs the commands there one after the other and returns what they printed
    public static string Run(IEnumerable<(string Name, string Text)> files, params (string Program, string Arguments)[] commands)
    {
        var folder = Directory.CreateTempSubdirectory("axiom-tools-");
        try
        {
            foreach (var (name, text) in files)
            {
                File.WriteAllText(Path.Combine(folder.FullName, name), text);
            }

            var output = new System.Text.StringBuilder();
            foreach (var (program, arguments) in commands)
            {
                using var process = Process.Start(new ProcessStartInfo(program, arguments)
                {
                    WorkingDirectory = folder.FullName,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                })!;
                var error = process.StandardError.ReadToEndAsync();
                output.Append(process.StandardOutput.ReadToEnd()).Append(error.GetAwaiter().GetResult());
                if (!process.WaitForExit(120_000))
                {
                    process.Kill(entireProcessTree: true);
                    Assert.Fail($"{program} did not finish: {output}");
                }

                Assert.True(process.ExitCode == 0, $"{program} {arguments} ended with {process.ExitCode}: {output}");
            }

            return output.ToString();
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}

[AttributeUsage(AttributeTargets.Method)]
internal sealed class ToolFactAttribute : FactAttribute
{
    public ToolFactAttribute(params string[] tools)
    {
        var missing = tools.Where(t => !ExternalTools.Exists(t)).ToArray();
        if (missing.Length > 0)
        {
            Skip = $"Not on PATH: {string.Join(", ", missing)}";
        }
    }
}
