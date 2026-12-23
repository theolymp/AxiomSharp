#nullable enable

using System.CommandLine;
using AxiomSharp.Calculus;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Statistics;
using AxiomSharp.Visualization;
using Spectre.Console;
using CalculusOps = AxiomSharp.Calculus.DifferentialCalculus;

namespace AxiomSharp.InteractiveTools;

/// <summary>
/// Interactive command-line tools for mathematical computation with AxiomSharp.
/// Provides a rich, user-friendly interface for mathematical analysis, plotting, and computation.
/// </summary>
public class Program
{
    public static async Task<int> Main(string[] args)
    {
        var rootCommand = new RootCommand("AxiomSharp Interactive Mathematical Tools");

        // Add all subcommands
        rootCommand.AddCommand(CreateCalculatorCommand());
        rootCommand.AddCommand(CreatePlotterCommand());
        rootCommand.AddCommand(CreateStatisticsCommand());
        rootCommand.AddCommand(CreateSolverCommand());
        rootCommand.AddCommand(CreateReplCommand());

        return await rootCommand.InvokeAsync(args);
    }

    /// <summary>
    /// Interactive mathematical calculator with expression evaluation and simplification.
    /// </summary>
    private static Command CreateCalculatorCommand()
    {
        var calcCommand = new Command("calc", "Interactive mathematical calculator");

        var expressionArgument = new Argument<string?>("expression",
            "Mathematical expression to evaluate (optional - starts REPL if not provided)");
        calcCommand.AddArgument(expressionArgument);

        var simplifyOption = new Option<bool>("--simplify", "Simplify the expression before evaluation");
        var expandOption = new Option<bool>("--expand", "Expand the expression before evaluation");
        var derivativeOption = new Option<string?>("--derivative", "Compute derivative with respect to variable");
        calcCommand.AddOption(simplifyOption);
        calcCommand.AddOption(expandOption);
        calcCommand.AddOption(derivativeOption);

        calcCommand.SetHandler(async (expression, simplify, expand, derivative) =>
        {
            if (string.IsNullOrEmpty(expression))
            {
                await StartCalculatorREPL();
            }
            else
            {
                await ProcessCalculatorExpression(expression, simplify, expand, derivative);
            }
        }, expressionArgument, simplifyOption, expandOption, derivativeOption);

        return calcCommand;
    }

    /// <summary>
    /// Function plotting and visualization tools.
    /// </summary>
    private static Command CreatePlotterCommand()
    {
        var plotCommand = new Command("plot", "Plot mathematical functions");

        var functionArgument = new Argument<string>("function", "Function to plot (e.g., 'sin(x)', 'x^2 + 2*x + 1')");
        var variableOption = new Option<string>("--var", () => "x", "Variable name");
        var minOption = new Option<double>("--min", () => -10.0, "Minimum x value");
        var maxOption = new Option<double>("--max", () => 10.0, "Maximum x value");
        var outputOption = new Option<string>("--output", "Output file name (PNG or HTML)");
        var interactiveOption = new Option<bool>("--interactive", "Generate interactive HTML plot");
        var widthOption = new Option<int>("--width", () => 800, "Plot width in pixels");
        var heightOption = new Option<int>("--height", () => 600, "Plot height in pixels");

        plotCommand.AddArgument(functionArgument);
        plotCommand.AddOption(variableOption);
        plotCommand.AddOption(minOption);
        plotCommand.AddOption(maxOption);
        plotCommand.AddOption(outputOption);
        plotCommand.AddOption(interactiveOption);
        plotCommand.AddOption(widthOption);
        plotCommand.AddOption(heightOption);

        plotCommand.SetHandler(async (function, variable, min, max, output, interactive, width, height) =>
        {
            await GeneratePlot(function, variable, min, max, output, interactive, width, height);
        }, functionArgument, variableOption, minOption, maxOption, outputOption, interactiveOption, widthOption, heightOption);

        return plotCommand;
    }

    /// <summary>
    /// Statistical analysis tools.
    /// </summary>
    private static Command CreateStatisticsCommand()
    {
        var statsCommand = new Command("stats", "Statistical analysis tools");

        var dataOption = new Option<string[]>("--data", "Data values (space-separated numbers)")
        {
            IsRequired = true,
            AllowMultipleArgumentsPerToken = true
        };
        var fileOption = new Option<string?>("--file", "Read data from file (one number per line)");
        var histogramOption = new Option<bool>("--histogram", "Generate histogram");
        var summaryOption = new Option<bool>("--summary", () => true, "Show summary statistics");

        statsCommand.AddOption(dataOption);
        statsCommand.AddOption(fileOption);
        statsCommand.AddOption(histogramOption);
        statsCommand.AddOption(summaryOption);

        statsCommand.SetHandler(async (data, file, histogram, summary) =>
        {
            await PerformStatisticalAnalysis(data, file, histogram, summary);
        }, dataOption, fileOption, histogramOption, summaryOption);

        return statsCommand;
    }

    /// <summary>
    /// Equation solver tools.
    /// </summary>
    private static Command CreateSolverCommand()
    {
        var solverCommand = new Command("solve", "Solve mathematical equations");

        var equationArgument = new Argument<string>("equation",
            "Equation to solve (e.g., 'x^2 + 2*x - 3 = 0')");
        var variableOption = new Option<string>("--var", () => "x", "Variable to solve for");
        var methodOption = new Option<string>("--method", () => "auto",
            "Solving method: auto, numeric, symbolic");
        var rangeOption = new Option<string?>("--range",
            "Search range for numeric solutions (format: 'min,max')");

        solverCommand.AddArgument(equationArgument);
        solverCommand.AddOption(variableOption);
        solverCommand.AddOption(methodOption);
        solverCommand.AddOption(rangeOption);

        solverCommand.SetHandler(async (equation, variable, method, range) =>
        {
            await SolveEquation(equation, variable, method, range);
        }, equationArgument, variableOption, methodOption, rangeOption);

        return solverCommand;
    }

    /// <summary>
    /// Interactive REPL (Read-Eval-Print Loop) for mathematical exploration.
    /// </summary>
    private static Command CreateReplCommand()
    {
        var replCommand = new Command("repl", "Start interactive mathematical REPL");

        replCommand.SetHandler(async () =>
        {
            await StartMathematicalREPL();
        });

        return replCommand;
    }

    private static async Task ProcessCalculatorExpression(string expression, bool simplify, bool expand, string? derivative)
    {
        try
        {
            AnsiConsole.MarkupLine($"[cyan]Evaluating:[/] {expression}");

            var parser = new ExpressionParser();
            var expr = parser.Parse(expression);

            AnsiConsole.MarkupLine($"[yellow]Parsed Expression:[/] {expr}");

            if (derivative != null)
            {
                var variable = new VariableExpression(derivative);
                var derivativeExpr = CalculusOps.Differentiate(expr, variable);
                AnsiConsole.MarkupLine($"[green]Derivative d/d{derivative}:[/] {derivativeExpr}");
                expr = derivativeExpr;
            }

            if (expand)
            {
                expr = expr.Expand();
                AnsiConsole.MarkupLine($"[blue]Expanded:[/] {expr}");
            }

            if (simplify)
            {
                expr = expr.Simplify();
                AnsiConsole.MarkupLine($"[magenta]Simplified:[/] {expr}");
            }

            // Try to evaluate if possible
            var variables = expr.GetVariables();
            if (variables.Count == 0)
            {
                var result = expr.Evaluate(new Dictionary<string, Rational>());
                AnsiConsole.MarkupLine($"[green]Result:[/] {result}");
            }
            else
            {
                AnsiConsole.MarkupLine($"[orange1]Variables found:[/] {string.Join(", ", variables)}");
                AnsiConsole.MarkupLine("[orange1]Provide values to evaluate numerically[/]");
            }
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine($"[red]Error:[/] {ex.Message}");
        }

        await Task.CompletedTask;
    }

    private static async Task StartCalculatorREPL()
    {
        AnsiConsole.Write(
            new FigletText("AxiomSharp Calculator")
                .LeftJustified()
                .Color(Color.Cyan1));

        AnsiConsole.MarkupLine("[dim]Type expressions to evaluate, 'help' for commands, 'exit' to quit[/]");
        AnsiConsole.WriteLine();

        var parser = new ExpressionParser();
        var variables = new Dictionary<string, Rational>();

        while (true)
        {
            var input = AnsiConsole.Ask<string>("[cyan]calc>[/]");

            if (input.Equals("exit", StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            if (input.Equals("help", StringComparison.OrdinalIgnoreCase))
            {
                ShowCalculatorHelp();
                continue;
            }

            if (input.StartsWith("let ", StringComparison.OrdinalIgnoreCase))
            {
                await ProcessVariableAssignment(input, variables, parser);
                continue;
            }

            if (input.Equals("vars", StringComparison.OrdinalIgnoreCase))
            {
                ShowVariables(variables);
                continue;
            }

            try
            {
                var expr = parser.Parse(input);
                var simplified = expr.Simplify();

                AnsiConsole.MarkupLine($"[yellow]→[/] {simplified}");

                var exprVars = expr.GetVariables();
                var missingVars = exprVars.Where(v => !variables.ContainsKey(v)).ToList();

                if (missingVars.Count == 0)
                {
                    var result = simplified.Evaluate(variables);
                    AnsiConsole.MarkupLine($"[green]=[/] {result} [dim]({(double)result.ToDecimal():F6})[/]");
                }
                else
                {
                    AnsiConsole.MarkupLine($"[orange1]Missing variables:[/] {string.Join(", ", missingVars)}");
                }
            }
            catch (Exception ex)
            {
                AnsiConsole.MarkupLine($"[red]Error:[/] {ex.Message}");
            }
        }

        await Task.CompletedTask;
    }

    private static async Task GeneratePlot(string function, string variable, double min, double max,
        string? output, bool interactive, int width, int height)
    {
        try
        {
            AnsiConsole.MarkupLine($"[cyan]Plotting function:[/] {function}");
            AnsiConsole.MarkupLine($"[cyan]Variable:[/] {variable}, [cyan]Range:[/] [{min}, {max}]");

            var parser = new ExpressionParser();
            var expr = parser.Parse(function);
            var var = new VariableExpression(variable);

            if (interactive || (output != null && output.EndsWith(".html")))
            {
                using var interactivePlotter = new InteractivePlotter();
                var html = interactivePlotter.CreateInteractivePlot(expr, var, min, max, $"Plot of {function}");

                var fileName = output ?? $"plot_{DateTimeOffset.Now:yyyyMMdd_HHmmss}.html";
                await File.WriteAllTextAsync(fileName, html);
                AnsiConsole.MarkupLine($"[green]Interactive plot saved to:[/] {fileName}");
            }
            else
            {
                using var plotter = new PlottingEngine(width, height);
                var result = plotter.PlotFunction(expr, var, min, max);

                var fileName = output ?? $"plot_{DateTimeOffset.Now:yyyyMMdd_HHmmss}.png";
                plotter.SaveToFile(fileName);
                AnsiConsole.MarkupLine($"[green]Plot saved to:[/] {fileName}");
                AnsiConsole.MarkupLine($"[dim]Points plotted:[/] {result.PointCount}");
            }
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine($"[red]Error:[/] {ex.Message}");
        }
    }

    private static async Task PerformStatisticalAnalysis(string[] data, string? file, bool histogram, bool summary)
    {
        try
        {
            var values = new List<double>();

            if (file != null)
            {
                var lines = await File.ReadAllLinesAsync(file);
                values.AddRange(lines.Where(l => !string.IsNullOrWhiteSpace(l))
                                   .Select(double.Parse));
                AnsiConsole.MarkupLine($"[cyan]Loaded {values.Count} values from:[/] {file}");
            }
            else
            {
                values.AddRange(data.Select(double.Parse));
                AnsiConsole.MarkupLine($"[cyan]Analyzing {values.Count} data points[/]");
            }

            if (summary)
            {
                ShowStatisticalSummary(values.ToArray());
            }

            if (histogram)
            {
                using var plotter = new PlottingEngine(800, 400);
                var result = plotter.PlotHistogram(values);
                var fileName = $"histogram_{DateTimeOffset.Now:yyyyMMdd_HHmmss}.png";
                plotter.SaveToFile(fileName);
                AnsiConsole.MarkupLine($"[green]Histogram saved to:[/] {fileName}");
            }
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine($"[red]Error:[/] {ex.Message}");
        }
    }

    private static async Task SolveEquation(string equation, string variable, string method, string? range)
    {
        AnsiConsole.MarkupLine($"[cyan]Solving equation:[/] {equation}");
        AnsiConsole.MarkupLine($"[yellow]Note:[/] Full equation solving is complex - this is a simplified demonstration");

        try
        {
            // Parse the equation (simplified - assumes format like "x^2 + 2*x - 3 = 0")
            var parts = equation.Split('=');
            if (parts.Length != 2)
            {
                AnsiConsole.MarkupLine("[red]Equation must contain exactly one '=' sign[/]");
                return;
            }

            var parser = new ExpressionParser();
            var left = parser.Parse(parts[0].Trim());
            var right = parser.Parse(parts[1].Trim());
            var expr = left - right; // Move everything to left side

            AnsiConsole.MarkupLine($"[yellow]Equivalent to solving:[/] {expr} = 0");

            // For demonstration, show derivative (which could help with Newton's method)
            var var = new VariableExpression(variable);
            var derivative = CalculusOps.Differentiate(expr, var);
            AnsiConsole.MarkupLine($"[blue]Derivative:[/] {derivative}");

            AnsiConsole.MarkupLine("[orange1]Full numeric/symbolic solving would require more advanced algorithms[/]");
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine($"[red]Error:[/] {ex.Message}");
        }

        await Task.CompletedTask;
    }

    private static async Task StartMathematicalREPL()
    {
        AnsiConsole.Write(
            new FigletText("AxiomSharp REPL")
                .LeftJustified()
                .Color(Color.Green));

        AnsiConsole.MarkupLine("[dim]Mathematical exploration environment[/]");
        AnsiConsole.MarkupLine("[dim]Type 'help' for commands, 'exit' to quit[/]");
        AnsiConsole.WriteLine();

        var context = new REPLContext();

        while (true)
        {
            var input = AnsiConsole.Ask<string>("[green]axiom>[/]");

            if (input.Equals("exit", StringComparison.OrdinalIgnoreCase))
            {
                break;
            }

            await context.ProcessCommand(input);
        }
    }

    private static void ShowCalculatorHelp()
    {
        var table = new Table()
            .AddColumn("Command")
            .AddColumn("Description")
            .AddColumn("Example");

        table.AddRow("expression", "Evaluate mathematical expression", "2 + 3 * 4");
        table.AddRow("let var = expr", "Assign value to variable", "let x = 5");
        table.AddRow("vars", "Show all variables", "vars");
        table.AddRow("help", "Show this help", "help");
        table.AddRow("exit", "Exit calculator", "exit");

        AnsiConsole.Write(table);
    }

    private static async Task ProcessVariableAssignment(string input, Dictionary<string, Rational> variables, ExpressionParser parser)
    {
        try
        {
            // Parse "let x = 5" format
            var parts = input.Substring(4).Split('=');
            if (parts.Length == 2)
            {
                var varName = parts[0].Trim();
                var valueExpr = parser.Parse(parts[1].Trim());
                var value = valueExpr.Evaluate(variables);
                variables[varName] = value;
                AnsiConsole.MarkupLine($"[green]{varName} = {value}[/]");
            }
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine($"[red]Error:[/] {ex.Message}");
        }

        await Task.CompletedTask;
    }

    private static void ShowVariables(Dictionary<string, Rational> variables)
    {
        if (variables.Count == 0)
        {
            AnsiConsole.MarkupLine("[dim]No variables defined[/]");
            return;
        }

        var table = new Table()
            .AddColumn("Variable")
            .AddColumn("Value")
            .AddColumn("Decimal");

        foreach (var (name, value) in variables)
        {
            table.AddRow(name, value.ToString(), ((double)value.ToDecimal()).ToString("F6"));
        }

        AnsiConsole.Write(table);
    }

    private static void ShowStatisticalSummary(double[] values)
    {
        var rationals = values.Select(v => Rational.FromDouble(v)).ToArray();
        var mean = DescriptiveStatistics.Mean(rationals).ToDouble();
        var median = DescriptiveStatistics.Median(rationals).ToDouble();
        var stdDev = DescriptiveStatistics.StandardDeviation(rationals).ToDouble();
        var min = values.Min();
        var max = values.Max();

        var panel = new Panel(new Markup($@"
[cyan]Count:[/] {values.Length}
[cyan]Mean:[/] {mean:F6}
[cyan]Median:[/] {median:F6}
[cyan]Std Dev:[/] {stdDev:F6}
[cyan]Min:[/] {min:F6}
[cyan]Max:[/] {max:F6}
[cyan]Range:[/] {max - min:F6}
"))
        {
            Header = new PanelHeader("Statistical Summary"),
            Border = BoxBorder.Rounded
        };

        AnsiConsole.Write(panel);
    }
}

/// <summary>
/// Simple expression parser for the interactive tools.
/// In a full implementation, this would be more sophisticated.
/// </summary>
public class ExpressionParser
{
    public Expression Parse(string input)
    {
        // This is a simplified parser for demonstration
        // A full parser would handle precedence, parentheses, functions, etc.

        input = input.Replace(" ", "");

        // Handle simple cases
        if (double.TryParse(input, out var number))
        {
            return Expression.Constant(Rational.FromDouble(number));
        }

        if (input.Length == 1 && char.IsLetter(input[0]))
        {
            return Expression.Variable(input);
        }

        // Handle sin(x), cos(x), etc.
        if (input.StartsWith("sin(") && input.EndsWith(")"))
        {
            var arg = input.Substring(4, input.Length - 5);
            return Expression.Sin(Parse(arg));
        }

        if (input.StartsWith("cos(") && input.EndsWith(")"))
        {
            var arg = input.Substring(4, input.Length - 5);
            return Expression.Cos(Parse(arg));
        }

        // Handle x^2 format
        if (input.Contains("^"))
        {
            var parts = input.Split('^');
            if (parts.Length == 2)
            {
                return Expression.Pow(Parse(parts[0]), Parse(parts[1]));
            }
        }

        // Handle x*2 or 2*x format
        if (input.Contains("*"))
        {
            var parts = input.Split('*');
            if (parts.Length == 2)
            {
                return Parse(parts[0]) * Parse(parts[1]);
            }
        }

        // Handle x+2 format
        if (input.Contains("+"))
        {
            var parts = input.Split('+');
            if (parts.Length == 2)
            {
                return Parse(parts[0]) + Parse(parts[1]);
            }
        }

        // Default to variable
        return Expression.Variable(input);
    }
}

/// <summary>
/// Context for the REPL environment with persistent state.
/// </summary>
public class REPLContext
{
    private readonly Dictionary<string, Rational> _variables = new();
    private readonly List<Expression> _history = new();

    public async Task ProcessCommand(string input)
    {
        if (input.Equals("help", StringComparison.OrdinalIgnoreCase))
        {
            ShowREPLHelp();
            return;
        }

        if (input.Equals("history", StringComparison.OrdinalIgnoreCase))
        {
            ShowHistory();
            return;
        }

        if (input.Equals("vars", StringComparison.OrdinalIgnoreCase))
        {
            ShowVariables();
            return;
        }

        if (input.Equals("clear", StringComparison.OrdinalIgnoreCase))
        {
            _history.Clear();
            _variables.Clear();
            AnsiConsole.MarkupLine("[dim]History and variables cleared[/]");
            return;
        }

        try
        {
            var parser = new ExpressionParser();
            var expr = parser.Parse(input);
            _history.Add(expr);

            var simplified = expr.Simplify();
            AnsiConsole.MarkupLine($"[yellow]→[/] {simplified}");

            var variables = expr.GetVariables();
            var missingVars = variables.Where(v => !_variables.ContainsKey(v)).ToList();

            if (missingVars.Count == 0)
            {
                var result = simplified.Evaluate(_variables);
                AnsiConsole.MarkupLine($"[green]=[/] {result}");
            }
            else
            {
                AnsiConsole.MarkupLine($"[orange1]Undefined variables:[/] {string.Join(", ", missingVars)}");
            }
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine($"[red]Error:[/] {ex.Message}");
        }

        await Task.CompletedTask;
    }

    private void ShowREPLHelp()
    {
        var table = new Table()
            .AddColumn("Command")
            .AddColumn("Description");

        table.AddRow("expression", "Evaluate and simplify expression");
        table.AddRow("history", "Show expression history");
        table.AddRow("vars", "Show defined variables");
        table.AddRow("clear", "Clear history and variables");
        table.AddRow("help", "Show this help");
        table.AddRow("exit", "Exit REPL");

        AnsiConsole.Write(table);
    }

    private void ShowHistory()
    {
        if (_history.Count == 0)
        {
            AnsiConsole.MarkupLine("[dim]No expressions in history[/]");
            return;
        }

        for (int i = 0; i < _history.Count; i++)
        {
            AnsiConsole.MarkupLine($"[dim]{i + 1}:[/] {_history[i]}");
        }
    }

    private void ShowVariables()
    {
        if (_variables.Count == 0)
        {
            AnsiConsole.MarkupLine("[dim]No variables defined[/]");
            return;
        }

        foreach (var (name, value) in _variables)
        {
            AnsiConsole.MarkupLine($"[cyan]{name}[/] = {value}");
        }
    }
}
