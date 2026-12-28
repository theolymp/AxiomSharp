using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumberTheory;

namespace AxiomSharp.NumberTheory.Tests;

public class BinaryQuadraticFormTests
{
    private static IEnumerable<BinaryQuadraticForm> SmallForms(int r)
    {
        for (var a = -r; a <= r; a++)
        {
            for (var b = -r; b <= r; b++)
            {
                for (var c = -r; c <= r; c++) { yield return new(a, b, c); }
            }
        }
    }

    [Fact]
    public void ReductionIsProperAndCanonicalUnderTransforms()
    {
        var transforms = new FormTransform[] { new(1, 3, 0, 1), new(0, -1, 1, 0), new(2, 1, 1, 1), new(1, 0, -4, 1), new(3, 5, 4, 7) };
        foreach (var f in SmallForms(4))
        {
            var (g, m) = f.Reduce();
            Assert.Equal(BigInteger.One, m.Determinant);
            Assert.Equal(g, f.Apply(m));
            Assert.True(g.IsReduced, $"{f} -> {g}");
            foreach (var t in transforms)
            {
                var h = f.Apply(t);
                var e = f.EquivalenceTo(h);
                Assert.True(e is not null, $"{f} !~ {h}");
                Assert.Equal(h, f.Apply(e!.Value));
                if (f.Discriminant <= 0) { Assert.Equal(g, h.Reduce().Form); }
            }
        }
    }

    [Fact]
    public void RepresentationMatchesSearch()
    {
        var forms = new BinaryQuadraticForm[] { new(1, 0, 1), new(2, 1, 3), new(1, 1, -1), new(3, 0, -2), new(1, 5, 4), new(1, 2, 1), new(0, 0, 0) };
        foreach (var f in forms)
        {
            for (var n = -30; n <= 30; n++)
            {
                var found = f.Represent(n);
                if (found is { } s) { Assert.Equal(n, f[s.X, s.Y]); }
                var brute = false;
                for (var x = -60; x <= 60 && !brute; x++)
                {
                    for (var y = -60; y <= 60; y++) { if (f[x, y] == n) { brute = true; break; } }
                }

                Assert.True(!brute || found is not null, $"{f} represents {n}");
            }
        }
    }

    [Fact]
    public void ClassGroups()
    {
        // h(-3) = h(-4) = 1, h(-23) = 3, h(-84) = 4 (Klein group), h(-47) = 5, h(-56) = 4 (cyclic).
        Assert.Equal(1, BinaryQuadraticForm.ClassGroupOf(-3).ClassNumber);
        Assert.Empty(BinaryQuadraticForm.ClassGroupOf(-4).Invariants);
        Assert.Equal([3L], BinaryQuadraticForm.ClassGroupOf(-23).Invariants);
        Assert.Equal([2L, 2L], BinaryQuadraticForm.ClassGroupOf(-84).Invariants);
        Assert.Equal([4L], BinaryQuadraticForm.ClassGroupOf(-56).Invariants);
        Assert.Equal([5L], BinaryQuadraticForm.ClassGroupOf(-47).Invariants);
        for (var d = -3; d >= -600; d--)
        {
            if (((d % 4) + 4) % 4 > 1) { continue; }
            var group = BinaryQuadraticForm.ClassGroupOf(d);
            Assert.Equal(group.ClassNumber, group.Invariants.Aggregate(1L, (a, b) => a * b));
            var one = BinaryQuadraticForm.Principal(d).Reduce().Form;
            foreach (var f in group.Forms.Take(6))
            {
                Assert.Equal(one, f.Compose(f.Inverse()));
                Assert.Equal(f, f.Compose(one));
                foreach (var g in group.Forms.Take(4))
                {
                    var p = f.Compose(g);
                    Assert.Contains(p, group.Forms);
                    Assert.Equal(p, g.Compose(f));
                }
            }
        }
    }
}
