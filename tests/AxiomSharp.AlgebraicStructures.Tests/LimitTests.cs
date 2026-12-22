using AxiomSharp.AlgebraicStructures.CategoryTheory;

namespace AxiomSharp.AlgebraicStructures.Tests;

/// <summary>Pullbacks and equalizers in the category of sets.</summary>
public sealed class LimitTests
{
    // Pullback of f(a) = a mod 3 : Z -> Z and g(b) = b mod 3 : Z -> Z. The pullback is {(a, b) : a = b mod 3}.
    // Cone h1(x) = x, h2(x) = x + 3 satisfies f(h1(x)) = x mod 3 = (x + 3) mod 3 = g(h2(x)).
    // The factorization of x = 4 is (4, 7): 4 mod 3 = 1 = 7 mod 3.

    private static (SetObject X, SetObject A, SetObject B, SetObject C, SetObject P) PullbackObjects()
    {
        var x = new SetObject("X", "integers", typeof(int));
        var a = new SetObject("A", "integers", typeof(int));
        var b = new SetObject("B", "integers", typeof(int));
        var c = new SetObject("C", "residues mod 3", typeof(int));
        var p = new SetObject("P", "fibre product", typeof(object));
        return (x, a, b, c, p);
    }

    private static Pullback<SetObject, SetMorphism> SetPullback(SetObject a, SetObject b, SetObject p)
    {
        var p1 = new SetMorphism("p1", p, a, pair => ((ValueTuple<object, object>)pair).Item1);
        var p2 = new SetMorphism("p2", p, b, pair => ((ValueTuple<object, object>)pair).Item2);
        return new Pullback<SetObject, SetMorphism>(p, a, b, p1, p2,
            (x, h1, h2) => new SetMorphism($"<{h1.Id}, {h2.Id}>", x, p, n => (h1.Function(n), h2.Function(n))));
    }

    [Fact]
    public void PullbackFactorsConeThroughFibreProduct()
    {
        var (x, a, b, _, p) = PullbackObjects();
        var pb = SetPullback(a, b, p);
        var h1 = new SetMorphism("h1", x, a, n => (int)n);
        var h2 = new SetMorphism("h2", x, b, n => (int)n + 3);

        var u = pb.UniversalMorphism(x, [h1, h2]);

        Assert.Equal(((object)4, (object)7), u.Function(4));
        Assert.Equal(2, pb.Projections.Count());
    }

    [Fact]
    public void PullbackRejectsMalformedCones()
    {
        var (x, a, b, _, p) = PullbackObjects();
        var pb = SetPullback(a, b, p);
        var h1 = new SetMorphism("h1", x, a, n => (int)n);
        var h2 = new SetMorphism("h2", x, b, n => (int)n + 3);

        Assert.Throws<ArgumentException>(() => pb.UniversalMorphism(x, [h1]));
        Assert.Throws<ArgumentException>(() => pb.UniversalMorphism(x, [h2, h1]));
        Assert.Throws<ArgumentException>(() => pb.UniversalMorphism(p, [h1, h2]));
    }

    [Fact]
    public void PullbackWithoutPairingThrows()
    {
        var (x, a, b, _, p) = PullbackObjects();
        var p1 = new SetMorphism("p1", p, a, pair => ((ValueTuple<object, object>)pair).Item1);
        var p2 = new SetMorphism("p2", p, b, pair => ((ValueTuple<object, object>)pair).Item2);
        var pb = new Pullback<SetObject, SetMorphism>(p, a, b, p1, p2);
        var h1 = new SetMorphism("h1", x, a, n => (int)n);
        var h2 = new SetMorphism("h2", x, b, n => (int)n + 3);

        Assert.Throws<NotSupportedException>(() => pb.UniversalMorphism(x, [h1, h2]));
    }

    [Fact]
    public void EqualizerFactorsCone()
    {
        // f(a) = 2a and g(a) = 3a on Z agree exactly at a = 0, so the equalizer is E = {0} with inclusion e(0) = 0.
        // A cone u(x) = 0 (x in Z) equalizes f and g: f(u(x)) = 0 = g(u(x)).
        var x = new SetObject("X", "integers", typeof(int));
        var a = new SetObject("A", "integers", typeof(int));
        var e = new SetObject("E", "zero", typeof(int));
        var incl = new SetMorphism("e", e, a, n => n);
        var eq = new Equalizer<SetObject, SetMorphism>(e, a, incl,
            (v, u) => new SetMorphism($"factor({u.Id})", v, e, n => u.Function(n)));

        var u = new SetMorphism("u", x, a, _ => 0);
        var factored = eq.UniversalMorphism(x, [u]);

        Assert.Equal(0, factored.Function(5));
        Assert.Equal(u.Function(5), incl.Function(factored.Function(5)));
        Assert.Single(eq.Projections);
    }

    [Fact]
    public void EqualizerRejectsMalformedConesAndMissingFactorization()
    {
        var x = new SetObject("X", "integers", typeof(int));
        var a = new SetObject("A", "integers", typeof(int));
        var e = new SetObject("E", "zero", typeof(int));
        var incl = new SetMorphism("e", e, a, n => n);
        var u = new SetMorphism("u", x, a, _ => 0);
        var withFactor = new Equalizer<SetObject, SetMorphism>(e, a, incl,
            (v, m) => new SetMorphism($"factor({m.Id})", v, e, n => m.Function(n)));
        var withoutFactor = new Equalizer<SetObject, SetMorphism>(e, a, incl);

        Assert.Throws<ArgumentException>(() => withFactor.UniversalMorphism(x, [u, u]));
        Assert.Throws<ArgumentException>(() => withFactor.UniversalMorphism(a, [u]));
        Assert.Throws<NotSupportedException>(() => withoutFactor.UniversalMorphism(x, [u]));
    }
}
