using System.Runtime.CompilerServices;
using AxiomSharp.AlgebraicStructures.CategoryTheory;
using Xunit;

namespace AxiomSharp.AlgebraicStructures.Tests;

/// <summary>Edge cases of <see cref="SetConstructions.Pushout"/> and <see cref="SetConstructions.Limit"/>.</summary>
public class SetLimitTests
{
    [Fact]
    public void APushoutWithALongChainOfIdentificationsDoesNotOverflow()
    {
        // every element of A is glued to the single point of B, so the quotient has one class
        var elements = Enumerable.Range(0, 200_000).Cast<object>().ToList();
        var c = SetObject.Finite("c", "c", elements);
        var a = SetObject.Finite("a", "a", elements);
        var b = SetObject.Finite("b", "b", new object[] { 0 });
        var p = SetConstructions.Pushout(new SetMorphism("f", c, a, x => x), new SetMorphism("g", c, b, _ => 0));
        Assert.Single(p.PushoutObject.Elements!);
    }

    [Fact]
    public void APushoutTestsMembershipWithoutScanningTheElementList()
    {
        // a membership test per element by scanning the list would need about n^2/2 = 2 000 000 comparisons per set;
        // by hash there are a few per element
        const int n = 2_000;
        var count = new StrongBox<int>();
        var elements = Enumerable.Range(0, n).Select(i => new Counted(i, count)).ToList();
        var c = SetObject.Finite("c", "c", elements);
        var a = SetObject.Finite("a", "a", elements);
        var b = SetObject.Finite("b", "b", elements);
        var p = SetConstructions.Pushout(new SetMorphism("f", c, a, x => x), new SetMorphism("g", c, b, x => x));
        Assert.Equal(n, p.PushoutObject.Elements!.Count);
        Assert.InRange(count.Value, 0, 50 * n);
        Assert.False(a.Contains(new Counted(n, count)));
        Assert.True(a.Contains(new Counted(n - 1, count)));
    }

    private sealed class Counted(int value, StrongBox<int> comparisons)
    {
        private readonly int _value = value;

        public override bool Equals(object? obj)
        {
            comparisons.Value++;
            return obj is Counted other && other._value == _value;
        }

        public override int GetHashCode() => _value;
    }

    [Fact]
    public void ALimitRejectsMorphismsThatAreNoCone()
    {
        // h is constantly 0, but the second leg sends every point to 5, so h after the first leg differs from the second
        var one = SetObject.Finite("o", "o", new object[] { 1, 2 });
        var two = SetObject.Finite("t", "t", new object[] { 0, 5 });
        var limit = SetConstructions.Limit([one, two], new SetMorphism("h", one, two, _ => 0));
        Assert.Throws<ArgumentException>(() => limit.UniversalMorphism(one,
            [new SetMorphism("i", one, one, x => x), new SetMorphism("j", one, two, _ => 5)]));
    }
}
