using AxiomSharp.Core.Algebra;
using AxiomSharp.Core.NumberSystems;
namespace AxiomSharp.Tests.Core.Algebra;

public class PowerSeriesTests
{
    private static readonly PowerSeries<Rational> X = PowerSeries.X;

    [Fact]
    public void LazySequence_ComputesEachTermOnce()
    {
        int calls = 0;
        var squares = new LazySequence<int>(n => { calls++; return n * n; });
        Assert.Equal(100, squares[10]);
        Assert.Equal(100, squares[10]);
        Assert.Equal(11, calls);   // terms 0..10, the second read is memoised
        Assert.Equal(11, squares.ComputedCount);
        Assert.Equal([0, 1, 4, 9], squares.Take(4));
    }

    [Fact]
    public void LazySequence_GeneratorSeesEarlierTerms()
    {
        // a_n = a_{n-1} + a_{n-2}: Fibonacci from the span of earlier terms
        var fib = new LazySequence<long>((n, a) => n < 2 ? n : a[n - 1] + a[n - 2]);
        Assert.Equal(12586269025L, fib[50]);
    }

    [Fact]
    public void LazySequence_SelfDependencyThrows()
    {
        LazySequence<int>? s = null;
        s = new LazySequence<int>(n => n == 0 ? 1 : s![n]);
        Assert.Equal(1, s[0]);
        Assert.Throws<InvalidOperationException>(() => s[1]);
    }

    [Fact]
    public void LazySequence_ParallelReadersAgree()
    {
        var s = new LazySequence<Rational>((n, a) => n == 0 ? 1 : a[n - 1] / n);   // 1/n!
        var values = new Rational[64];
        Parallel.For(0, 64, i => values[i] = s[200 - i]);
        for (int i = 0; i < 64; i++)
        {
            Assert.Equal(s[200 - i], values[i]);
        }
    }

    [Fact]
    public void Reciprocal_TimesSeries_IsOne()
    {
        // 1/(1 - x) = sum x^n, and (1 - x) * 1/(1 - x) = 1
        var g = (1 - X).Reciprocal();
        Assert.All(g.Coefficients.Take(10), c => Assert.Equal(Rational.One, c));
        Assert.Equal(Polynomial.Of(1), ((1 - X) * g).Truncate(8));
    }

    [Fact]
    public void Derivative_And_Integral_AreInverse()
    {
        var f = X.Exp() * (1 + X).Sqrt();
        Assert.Equal((f - f[0]).Truncate(8), f.Derivative().Integral().Truncate(8));
        var h = f - 1;   // log(exp h) = h needs h_0 = 0
        Assert.Equal(h.Truncate(8), h.Exp().Log().Truncate(8));
    }

    [Fact]
    public void ExpOfSum_IsProductOfExps()
    {
        // e^(a+b) = e^a e^b for a_0 = b_0 = 0
        var a = X + X * X;
        var b = 3 * X.Pow(3);
        Assert.Equal((a + b).Exp().Truncate(10), (a.Exp() * b.Exp()).Truncate(10));
    }

    [Fact]
    public void SineAndCosine_FromCoupledFix()
    {
        // sin = ∫cos, cos = 1 - ∫sin: sin^2 + cos^2 = 1
        PowerSeries<Rational>? cos = null;
        var sin = PowerSeries.Fix(s => (cos ??= 1 - s.Integral()).Integral());
        Assert.Equal(new Rational(-1, 6), sin[3]);
        Assert.Equal(Polynomial.Of(1), (sin * sin + cos! * cos!).Truncate(10));
    }

    [Fact]
    public void Preconditions_AreChecked()
    {
        Assert.Throws<ArgumentException>(() => X.Reciprocal());
        Assert.Throws<ArgumentException>(() => (1 + X).Exp());
        Assert.Throws<ArgumentException>(() => X.Log());
        Assert.Throws<ArgumentException>(() => (2 + X).Sqrt());
    }

    [Fact]
    public void OverFiniteField_RingOperationsWork_DivisionByCharacteristicFails()
    {
        // over GF(7): 1/(1 - x)^2 = sum (n+1) x^n mod 7; the integral divides by 7 at x^7
        var f7 = WitnessField<GF<P7>, ElementField<GF<P7>>>.Instance;
        var x = PowerSeries.XOver(f7);
        var g = (x.Constant(1) - x).Pow(-2);
        Assert.Equal((GF<P7>)0, g[6]);
        Assert.Equal((GF<P7>)2, g[8]);
        var integral = g.Integral();
        Assert.Equal((GF<P7>)1, integral[1]);
        Assert.Throws<InvalidOperationException>(() => integral[7]);
    }
}
