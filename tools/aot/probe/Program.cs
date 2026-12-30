// NativeAOT probe: the libraries give the right results without a JIT compiler, and code written by ToCSharp gives the
// same bits as the interpreter. Exit code 1 on any wrong result. "write <directory>" writes the exported sources instead.
using System.Diagnostics;
using System.Runtime.CompilerServices;
using AotProbe.Generated;
using AxiomSharp.Audio;
using AxiomSharp.Core.Compilation;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.Realtime;
using AxiomSharp.SignalProcessing;
using AxiomSharp.Streaming;

var x = Expression.Variable("x");
var s = Expression.Variable("s");
var a = Expression.Variable("a");

// a fourth order low-pass, a function with elementary functions, and a recursion with tanh in the feedback
var lowPass = Butterworth.LowPass(4, (Rational)1 / 4).ToRecursion<double>();
var shaper = ((new FunctionExpression("sin", x) * new FunctionExpression("exp", -(x * x)))
    + (new FunctionExpression("tanh", 3 * x) / (1 + new FunctionExpression("sqrt", new FunctionExpression("abs", x)))))
    .Compile<double>(x);
Expression next = new FunctionExpression("tanh", x + (a * s));
var saturator = CompiledRecursion.Create<float>([x], [(s, next)], [next], [(a, 0.5)]);

(string Name, string Source)[] exports =
[
    ("LowPass", lowPass.ToCSharp("LowPass", "AotProbe.Generated")),
    ("Shaper", shaper.ToCSharp("Shaper", "AotProbe.Generated")),
    ("Saturator", saturator.ToCSharp("Saturator", "AotProbe.Generated")),
];

if (args is ["write", var directory])
{
    foreach (var (name, source) in exports)
    {
        File.WriteAllText(Path.Combine(directory, name + ".cs"), source);
    }

    return 0;
}

int failures = 0;
void Check(bool passed, string what)
{
    Console.WriteLine($"{(passed ? "ok  " : "FAIL")} {what}");
    failures += passed ? 0 : 1;
}

Check(!RuntimeFeature.IsDynamicCodeSupported, "running without a JIT compiler");
foreach (var (name, source) in exports)
{
    using var reader = new StreamReader(typeof(Program).Assembly.GetManifestResourceStream(name)!);
    Check(reader.ReadToEnd().ReplaceLineEndings("\n") == source, $"Generated/{name}.cs is the current export");
}

// exact arithmetic: 1/1 + 1/2 + ... + 1/10
var harmonic = Enumerable.Range(1, 10).Aggregate(Rational.Zero, (sum, k) => sum + ((Rational)1 / k));
Check(harmonic == (Rational)7381 / 2520, "Rational harmonic sum H_10 = 7381/2520");

// input: a deterministic sequence in [-1, 1)
const int samples = 4096;
double[] input = new double[samples];
uint seed = 1;
for (int i = 0; i < samples; i++)
{
    seed = unchecked((seed * 1664525) + 1013904223);
    input[i] = (seed / 2147483648.0) - 1;
}

float[] floatInput = [.. input.Select(v => (float)v)];

// filter: interpreter, exported class and block processor
double[] interpreted = new double[samples];
double[] exported = new double[samples];
double[] blocks = new double[samples];
var running = lowPass.Start();
var generated = new LowPass();
running.Process(input, interpreted);
generated.Process(input, exported);
lowPass.Start().AsBlockProcessor().Process(input, blocks);
Check(SameBits(interpreted, exported), "LowPass: exported code = interpreter, bit by bit");
Check(SameBits(interpreted, blocks), "LowPass: block processor = interpreter, bit by bit");

// unit DC gain: the step response settles at 1
running.Reset();
double last = 0;
for (int i = 0; i < 1000; i++)
{
    last = running.Next(1);
}

Check(Math.Abs(last - 1) < 1e-12, "LowPass: step response settles at 1");

double[] values = new double[samples];
double[] generatedValues = new double[samples];
var invoke = shaper;
for (int i = 0; i < samples; i++)
{
    values[i] = invoke.Invoke(input[i]);
    generatedValues[i] = Shaper.Evaluate(input[i]);
}

Check(SameBits(values, generatedValues), "Shaper: exported code = interpreter, bit by bit");
Check(Math.Abs(shaper.Invoke(0.5) - ((Math.Sin(0.5) * Math.Exp(-0.25)) + (Math.Tanh(1.5) / (1 + Math.Sqrt(0.5))))) < 1e-15, "Shaper(0.5)");

float[] saturated = new float[samples];
float[] generatedSaturated = new float[samples];
var saturating = saturator.Start();
var saturatorClass = new Saturator();
saturating.Process(floatInput, saturated);
saturatorClass.Process(floatInput, generatedSaturated);
Check(saturated.AsSpan().SequenceEqual(generatedSaturated), "Saturator (float): exported code = interpreter");

// audio: a WAV round trip and a 2:1 resampling of a constant signal
var tone = ToneGenerator.Sine(48000, 480, 1000);
var read = Wav.Read<double>(Wav.ToBytes(tone, SampleFormat.Float64));
Check(read.SampleRate == 48000 && SameBits(tone[0], read[0]), "WAV float64 round trip");
var resampler = new Resampler<double>(ResampleFilter.Design(48000, 24000));
double[] ones = [.. Enumerable.Repeat(1.0, 4800)];
double[] half = new double[resampler.OutputCount(ones.Length)];
int written = resampler.Process(ones, half);
Check(written > 1200 && Math.Abs(half[1200] - 1) < 1e-4, "resampler keeps a constant signal");

// real time: the low-pass on a dedicated thread against the simulated device and clock
var clock = new SimulatedClock();
var driver = new RealtimeDriver<double>([lowPass.Start().AsBlockProcessor()], 48000, 64, clock);
var device = new SimulatedRealtimeDevice<double>([input], 48000, 64, clock);
using (var runner = new RealtimeRunner<double>(driver, device))
{
    runner.Start();
    bool ended = runner.WaitForEnd(TimeSpan.FromSeconds(30));
    runner.Stop();
    Check(ended && SameBits(device.Output(0), Reference(lowPass, input))
        && driver.Statistics.Count == samples / 64, "Realtime runner = block processing, bit by bit");
}

// time per sample, best of 20 runs
Console.WriteLine();
Time("LowPass   (order 4, double)", () => running.Process(input, interpreted), () => generated.Process(input, exported));
Time("Shaper    (sin, exp, tanh)", () =>
{
    for (int i = 0; i < samples; i++)
    {
        values[i] = invoke.Invoke(input[i]);
    }
}, () =>
{
    for (int i = 0; i < samples; i++)
    {
        generatedValues[i] = Shaper.Evaluate(input[i]);
    }
});
Time("Saturator (tanh, float)", () => saturating.Process(floatInput, saturated), () => saturatorClass.Process(floatInput, generatedSaturated));

Console.WriteLine(failures == 0 ? "probe passed" : $"probe FAILED: {failures}");
return failures == 0 ? 0 : 1;

static double[] Reference(CompiledRecursion<double> recursion, double[] signal)
{
    var result = new double[signal.Length];
    recursion.Start().Process(signal, result);
    return result;
}

static bool SameBits(ReadOnlySpan<double> left, ReadOnlySpan<double> right) =>
    System.Runtime.InteropServices.MemoryMarshal.AsBytes(left).SequenceEqual(System.Runtime.InteropServices.MemoryMarshal.AsBytes(right));

static void Time(string name, Action interpreter, Action exported) =>
    Console.WriteLine($"time {name}: interpreter {Measure(interpreter):F1} ns, exported {Measure(exported):F1} ns per sample");

static double Measure(Action block)
{
    double best = double.MaxValue;
    for (int run = 0; run < 20; run++)
    {
        var watch = Stopwatch.StartNew();
        for (int i = 0; i < 100; i++)
        {
            block();
        }

        best = Math.Min(best, watch.Elapsed.TotalNanoseconds / (100 * 4096));
    }

    return best;
}
