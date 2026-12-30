using AxiomSharp.SignalProcessing;
using AxiomSharp.Core.Expressions;
using AxiomSharp.Core.Compilation;
using AxiomSharp.Streaming;

namespace AxiomSharp.Docs.Tests;

/// <summary>Samples for docs/modules/streaming.md.</summary>
public class StreamingExamples
{
    [Fact]
    public void Conversions()
    {
        #region SampleFormats
        float[] samples = [0.5f, -1f, 1f];
        var bytes = new byte[2 * samples.Length];
        SampleConvert.Encode<float>(samples, SampleFormat.Int16, bytes);       // 16384, -32768, 32767 (saturated)
        var integers = new int[3];
        SampleConvert.DecodeIntegers(bytes, SampleFormat.Int16, integers);
        var back = new float[3];
        SampleConvert.Decode<float>(bytes, SampleFormat.Int16, back);          // 0.5, -1, 32767/32768
        #endregion

        Assert.Equal([16384, -32768, 32767], integers);
        Assert.Equal([0.5f, -1f, 32767f / 32768], back);
    }

    [Fact]
    public void Dithered()
    {
        #region Dither
        var samples = new float[1000];
        Array.Fill(samples, 0.25f / 32768);                                     // a quarter of a step
        var pcm = new short[1000];
        SampleConvert.ToInt16<float>(samples, pcm);                             // all 0
        SampleConvert.ToInt16<float>(samples, pcm, new Dither(DitherKind.Triangular, seed: 1));
        var mean = pcm.Average(v => (double)v);                                 // about 0.25
        #endregion

        Assert.Equal(0.25, mean, 0.1);
    }

    [Fact]
    public async Task Pipeline()
    {
        var x = Expression.Variable("x");
        var s = Expression.Variable("s");
        var recursion = CompiledRecursion.Create<float>([x], [(s, (s + x) / 2)], [(s + x) / 2]);
        #region Pipeline
        var processor = recursion.Start().AsBlockProcessor();
        var pipeline = new BlockPipeline<float>(processor, SampleFormat.Int16, SampleFormat.Float32);
        var source = new MemoryStream([0x00, 0x40, 0x00, 0x40]);              // 0.5, 0.5
        var target = new MemoryStream();
        await pipeline.RunAsync(source, target);                              // 0.25, 0.375
        #endregion

        var result = new float[2];
        SampleConvert.Decode<float>(target.ToArray(), SampleFormat.Float32, result);
        Assert.Equal([0.25f, 0.375f], result);
    }

    [Fact]
    public void RecursionAsProcessor()
    {
        #region RecursionProcessor
        var x = Expression.Variable("x");
        var s = Expression.Variable("s");
        var sum = CompiledRecursion.Create<double>([x], [(s, s + x)], [s + x]).Start(); // running sum
        double[] output = sum.AsBlockProcessor().Run([1.0, 2, 3]);                   // 1, 3, 6
        #endregion

        Assert.Equal([1.0, 3, 6], output);
    }
}
