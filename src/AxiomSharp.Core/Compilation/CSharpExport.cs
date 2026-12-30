#nullable enable

using System.Globalization;
using System.Text;

namespace AxiomSharp.Core.Compilation;

/// <summary>The bound scalar program of an IEEE engine with its constants written as C# expressions.</summary>
// Type: the C# name of the number type; Constants: one expression per constant register.
internal sealed record ExportedProgram(string Type, Instruction[] Code, string[] Constants, int Parameters, int[] Outputs)
{
    // float and double implement these only explicitly, so the values are written out
    public required string Zero { get; init; }

    public required string One { get; init; }

    public required string MinusOne { get; init; }

    public required string HalfPi { get; init; }
}

/// <summary>
/// Writes a bound program as the source text of one self-contained C# file. Every instruction is the statement that the
/// interpreter executes, so constants, rounding and special values are those of the compiled function.
/// </summary>
internal static class CSharpExport
{
    /// <summary>Above this the file is large and the JIT compiler needs long for the method.</summary>
    public const int MaxInstructions = 10_000;

    private const string Span = "global::System.Span";
    private const string ReadOnlySpan = "global::System.ReadOnlySpan";

    private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const",
        "continue", "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern",
        "false", "finally", "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface",
        "internal", "is", "lock", "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
        "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed", "short", "sizeof",
        "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true", "try", "typeof", "uint", "ulong",
        "unchecked", "unsafe", "ushort", "using", "virtual", "void", "volatile", "while", "__arglist", "__makeref",
        "__reftype", "__refvalue",
    };

    // not keywords everywhere, but no type may have these names
    private static readonly HashSet<string> ReservedTypeNames = new(StringComparer.Ordinal)
    {
        "dynamic", "file", "nint", "notnull", "nuint", "record", "required", "scoped", "unmanaged", "var",
    };

    // every name the generated members use besides the temporaries t0, t1, ...
    private static readonly string[] MemberNames =
    [
        "Evaluate", "Next", "Process", "Reset", "arguments", "results", "inputs", "outputs", "input", "output", "i",
        "offset", "Flush", "EvenPow", "OddRootPow", "Sign", "Kronecker", "ArcCot",
    ];

    /// <summary>A static class with one method <c>Evaluate</c>.</summary>
    public static string Function(ExportedProgram program, IReadOnlyList<string> parameters, string className, string? namespaceName)
    {
        CheckNames(className, namespaceName);
        var names = new Names(className, program);
        string t = program.Type;
        var arguments = parameters.Select(names.Take).ToArray();
        var body = new StringBuilder();
        var results = Statements(body, program, arguments, "        ");
        var code = Header(namespaceName);
        code.Append($"/// <summary>A compiled function of {parameters.Count} argument(s) with {program.Outputs.Length} result(s) in {t}.</summary>\n");
        code.Append($"public static class {Escape(className)}\n{{\n");
        if (program.Outputs.Length == 1)
        {
            code.Append("    /// <summary>The value of the function.</summary>\n");
            code.Append($"    public static {t} Evaluate({string.Join(", ", arguments.Select(a => $"{t} {a}"))})\n    {{\n");
            code.Append(body);
            code.Append($"        return {results[0]};\n    }}\n");
        }
        else
        {
            code.Append("    /// <summary>All results for one set of arguments; both spans may be the same memory.</summary>\n");
            code.Append($"    public static void Evaluate({ReadOnlySpan}<{t}> arguments, {Span}<{t}> results)\n    {{\n");
            Require(code, $"arguments.Length != {arguments.Length} || results.Length != {program.Outputs.Length}",
                $"Expected {arguments.Length} argument(s) and room for {program.Outputs.Length} result(s).");
            for (int i = 0; i < arguments.Length; i++)
            {
                code.Append($"        {t} {arguments[i]} = arguments[{i}];\n");
            }

            code.Append(body);
            for (int i = 0; i < results.Length; i++)
            {
                code.Append($"        results[{i}] = {results[i]};\n");
            }

            code.Append("    }\n");
        }

        Helpers(code, program, flush: null);
        return code.Append("}\n").ToString();
    }

    /// <summary>A sealed partial class with the state of one running recursion.</summary>
    // program: the step from inputs, parameters and states to outputs and next states; variables: the names of its arguments;
    // parameters, initial (already flushed) and smallest (normal number): C# expressions
    public static string Recursion(ExportedProgram program, IReadOnlyList<string> variables, int inputCount, string[] parameters,
        string[] initial, int outputCount, string smallest, string className, string? namespaceName)
    {
        CheckNames(className, namespaceName);
        var names = new Names(className, program);
        string t = program.Type;
        var all = variables.Select(names.Take).ToArray();
        var inputs = all[..inputCount];
        var properties = all[inputCount..(inputCount + parameters.Length)];
        var states = all[(inputCount + parameters.Length)..];
        var fields = states.Select(s => names.Take("_" + s.TrimStart('@'))).ToArray();

        var code = Header(namespaceName);
        code.Append($"/// <summary>\n/// A compiled recursion in {t} with {inputCount} input(s) and {outputCount} output(s). One instance is for one thread.\n");
        code.Append("/// A state below the smallest normal number is set to zero.\n/// </summary>\n");
        code.Append($"public sealed partial class {Escape(className)}\n{{\n");
        for (int i = 0; i < fields.Length; i++)
        {
            code.Append($"    private {t} {fields[i]};\n");
        }

        for (int i = 0; i < properties.Length; i++)
        {
            code.Append("\n    /// <summary>A parameter. Set it between calls on the thread that runs the recursion; there are no ramps.</summary>\n");
            code.Append($"    public {t} {properties[i]} {{ get; set; }} = {parameters[i]};\n");
        }

        code.Append($"\n    /// <summary>A new instance at the initial state.</summary>\n    public {Escape(className)}() => Reset();\n");
        code.Append("\n    /// <summary>Returns to the initial state; parameters keep their values.</summary>\n    public void Reset()\n    {\n");
        for (int i = 0; i < fields.Length; i++)
        {
            code.Append($"        {fields[i]} = {initial[i]};\n");
        }

        code.Append("    }\n");

        var body = new StringBuilder();
        for (int i = 0; i < states.Length; i++)
        {
            body.Append($"        {t} {states[i]} = {fields[i]};\n");
        }

        var results = Statements(body, program, all, "        ");
        for (int i = 0; i < fields.Length; i++)
        {
            body.Append($"        {fields[i]} = Flush({results[outputCount + i]});\n");
        }

        code.Append("\n    /// <summary>Processes one sample.</summary>\n");
        if (outputCount == 1)
        {
            code.Append($"    public {t} Next({string.Join(", ", inputs.Select(a => $"{t} {a}"))})\n    {{\n");
            code.Append(body);
            code.Append($"        return {results[0]};\n    }}\n");
        }
        else
        {
            code.Append($"    public void Next({ReadOnlySpan}<{t}> inputs, {Span}<{t}> outputs)\n    {{\n");
            Require(code, $"inputs.Length != {inputCount} || outputs.Length != {outputCount}",
                $"Expected {inputCount} input(s) and room for {outputCount} output(s).");
            for (int i = 0; i < inputCount; i++)
            {
                code.Append($"        {t} {inputs[i]} = inputs[{i}];\n");
            }

            code.Append(body);
            for (int i = 0; i < outputCount; i++)
            {
                code.Append($"        outputs[{i}] = {results[i]};\n");
            }

            code.Append("    }\n");
        }

        if (inputCount <= 1 && outputCount == 1)
        {
            code.Append("\n    /// <summary>A block of samples; the spans are the same memory or do not overlap");
            code.Append(inputCount == 0 ? ". The input is empty.</summary>\n" : ".</summary>\n");
            code.Append($"    public void Process({ReadOnlySpan}<{t}> input, {Span}<{t}> output)\n    {{\n");
            Require(code, inputCount == 0 ? "input.Length != 0" : "input.Length != output.Length", "Input and output differ in length.");
            Require(code, "global::System.MemoryExtensions.Overlaps(input, output, out int offset) && offset != 0",
                "Input and output overlap partially; use the same memory or separate memory.");
            code.Append("        for (int i = 0; i < output.Length; i++)\n        {\n");
            code.Append($"            output[i] = Next({(inputCount == 0 ? "" : "input[i]")});\n        }}\n    }}\n");
        }

        Helpers(code, program, fields.Length == 0 ? null : smallest);
        return code.Append("}\n").ToString();
    }

    private static StringBuilder Header(string? namespaceName)
    {
        var code = new StringBuilder("// <auto-generated>Written by AxiomSharp from a compiled function.</auto-generated>\n#nullable enable\n\n");
        if (namespaceName is not null)
        {
            code.Append($"namespace {string.Join('.', namespaceName.Split('.').Select(Escape))};\n\n");
        }

        return code;
    }

    private static void Require(StringBuilder code, string condition, string message)
        => code.Append($"        if ({condition})\n        {{\n            throw new global::System.ArgumentException(\"{message}\");\n        }}\n\n");

    // one statement per instruction; returns what holds each output at the end
    private static string[] Statements(StringBuilder code, ExportedProgram program, string[] arguments, string indent)
    {
        if (program.Code.Length > MaxInstructions)
        {
            throw new NotSupportedException(
                $"The program has {program.Code.Length} instructions; C# source is written for at most {MaxInstructions}.");
        }

        string t = program.Type;
        int constants = program.Constants.Length, first = constants + program.Parameters;
        var declared = new HashSet<int>();
        string Value(int register) => register < constants ? program.Constants[register]
            : register < first ? arguments[register - constants]
            : $"t{register - first}";

        // float is rounded after every operation, also where the runtime could keep more digits
        string Round(string expression) => t == "float" ? $"(float)({expression})" : expression;

        foreach (var i in program.Code)
        {
            string a = Value(i.A);
            string B() => Value(i.B);
            string C() => Value(i.C);
            string Product() => Round($"{a} * {B()}");
            string Minus(string x) => Round($"-{x}");
            string Call(string name, params string[] values) => $"{t}.{name}({string.Join(", ", values)})";
            string One() => program.One;
            var expression = i.Op switch
            {
                Op.Add => Round($"{a} + {B()}"),
                Op.Sub => Round($"{a} - {B()}"),
                Op.Mul => Product(),
                Op.Div => Round($"{a} / {B()}"),
                Op.MulAdd => Round($"{Product()} + {C()}"),
                Op.MulSub => Round($"{Product()} - {C()}"),
                Op.NegMulAdd => Round($"{C()} - {Product()}"),
                Op.Fma => Call("FusedMultiplyAdd", a, B(), C()),
                Op.Fms => Call("FusedMultiplyAdd", a, B(), Minus(C())),
                Op.Fnma => Call("FusedMultiplyAdd", Minus(a), B(), C()),
                Op.Neg => Minus(a),
                Op.Square => Round($"{a} * {a}"),
                Op.Cube => Round($"{Round($"{a} * {a}")} * {a}"),
                Op.Reciprocal => Round($"{One()} / {a}"),
                Op.Pow => Call("Pow", a, B()),
                Op.RootPow when i.C == 0 => Call("Pow", Call("Abs", a), B()),
                Op.RootPow => $"OddRootPow({a}, {B()})",
                Op.EvenPow => $"EvenPow({a}, {B()})",
                Op.Sign => $"Sign({a})",
                Op.Kronecker => $"Kronecker({a})",
                Op.Acot => $"ArcCot({a})",
                Op.Cot => Round($"{One()} / {Call("Tan", a)}"),
                Op.Sec => Round($"{One()} / {Call("Cos", a)}"),
                Op.Csc => Round($"{One()} / {Call("Sin", a)}"),
                Op.Coth => Round($"{One()} / {Call("Tanh", a)}"),
                Op.Sech => Round($"{One()} / {Call("Cosh", a)}"),
                Op.Csch => Round($"{One()} / {Call("Sinh", a)}"),
                Op.Sqrt or Op.Cbrt or Op.Abs or Op.Floor or Op.Ceiling or Op.Exp or Op.Log or Op.Log10 or Op.Log2 or Op.Sin
                    or Op.Cos or Op.Tan or Op.Asin or Op.Acos or Op.Atan or Op.Sinh or Op.Cosh or Op.Tanh or Op.Asinh
                    or Op.Acosh or Op.Atanh => Call(i.Op.ToString(), a),
                _ => throw new NotSupportedException($"The operation {i.Op} has no C# form."),
            };
            code.Append(indent).Append(declared.Add(i.D) ? $"{t} " : "").Append($"{Value(i.D)} = {expression};\n");
        }

        return [.. program.Outputs.Select(Value)];
    }

    // only what the program uses
    private static void Helpers(StringBuilder code, ExportedProgram program, string? flush)
    {
        string t = program.Type;
        bool Uses(Op op) => program.Code.Any(i => i.Op == op);
        string zero = program.Zero, one = program.One, minusOne = program.MinusOne;
        void Add(string signature, string expression) => code.Append($"\n    private static {t} {signature}\n        => {expression};\n");

        if (flush is not null)
        {
            Add($"Flush({t} x)", $"{t}.Abs(x) < {flush} && x != {zero} ? {zero} : x");
        }

        if (Uses(Op.EvenPow))
        {
            Add($"EvenPow({t} x, {t} exponent)", $"x < {zero} ? {t}.NaN : {t}.Pow(x, exponent)");
        }

        if (program.Code.Any(i => i.Op == Op.RootPow && i.C != 0))
        {
            Add($"OddRootPow({t} x, {t} exponent)", $"{t}.CopySign({t}.Pow({t}.Abs(x), exponent), x)");
        }

        if (Uses(Op.Sign))
        {
            Add($"Sign({t} x)", $"{t}.IsNaN(x) ? x : x > {zero} ? {one} : x < {zero} ? {minusOne} : {zero}");
        }

        if (Uses(Op.Kronecker))
        {
            Add($"Kronecker({t} x)", $"{t}.IsNaN(x) ? x : x == {zero} ? {one} : {zero}");
        }

        if (Uses(Op.Acot))
        {
            string sum = $"{t}.Atan({Cast($"{one} / x")}) + (x < {zero} ? {t}.Pi : {zero})";
            Add($"ArcCot({t} x)", $"x == {zero} ? {program.HalfPi} : {Cast(sum)}");
        }

        string Cast(string expression) => t == "float" ? $"(float)({expression})" : expression;
    }

    private static void CheckNames(string className, string? namespaceName)
    {
        ArgumentNullException.ThrowIfNull(className);
        if (!IsIdentifier(className) || Keywords.Contains(className) || ReservedTypeNames.Contains(className)
            || MemberNames.Contains(className))
        {
            throw new ArgumentException($"'{className}' cannot be the name of the generated class.", nameof(className));
        }

        if (namespaceName is not null && !namespaceName.Split('.').All(IsIdentifier))
        {
            throw new ArgumentException($"'{namespaceName}' is not a namespace name.", nameof(namespaceName));
        }
    }

    private static string Escape(string name) => Keywords.Contains(name) ? "@" + name : name;

    private static bool IsIdentifier(string name)
        => name.Length > 0 && (name[0] == '_' || IsLetter(name[0])) && name.All(IsPart);

    private static bool IsLetter(char c) => char.IsLetter(c) || char.GetUnicodeCategory(c) == UnicodeCategory.LetterNumber;

    private static bool IsPart(char c) => IsLetter(c) || char.GetUnicodeCategory(c) is UnicodeCategory.DecimalDigitNumber
        or UnicodeCategory.ConnectorPunctuation or UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark;

    // distinct identifiers, in the order of the requests, so that the text depends on the program only
    private sealed class Names
    {
        private readonly HashSet<string> _taken = new(MemberNames, StringComparer.Ordinal);

        public Names(string className, ExportedProgram program)
        {
            _taken.Add(className);
            for (int i = 0; i < program.Code.Length; i++)
            {
                _taken.Add($"t{i}");
            }
        }

        public string Take(string name)
        {
            var clean = new StringBuilder();
            foreach (var c in name)
            {
                if (IsPart(c))
                {
                    clean.Append(c);
                }
                else if (char.GetNumericValue(c) is var digit and >= 0 and <= 9 && digit == Math.Floor(digit))
                {
                    clean.Append((int)digit); // subscripts and superscripts
                }
                else if (clean.Length > 0 && clean[^1] != '_')
                {
                    clean.Append('_');
                }
            }

            var text = clean.ToString().TrimEnd('_');
            if (name.StartsWith('_'))
            {
                text = "_" + text.TrimStart('_');
            }

            if (text.Length == 0)
            {
                text = "p";
            }
            else if (!IsIdentifier(text))
            {
                text = "_" + text;
            }

            var unique = text;
            for (int i = 2; !_taken.Add(unique); i++)
            {
                unique = $"{text}_{i}";
            }

            return Escape(unique);
        }
    }
}
