using System.Numerics;
using AxiomSharp.Core.NumberSystems;
using AxiomSharp.NumberTheory;

namespace AxiomSharp.NumberTheory.Tests;

public class DirichletCharacterTests
{
    [Fact]
    public void DirichletCharactersAreOrthogonalHomomorphisms()
    {
        foreach (var n in new[] { 1, 2, 4, 5, 8, 9, 12, 15, 16, 21 })
        {
            var group = new DirichletGroup(n);
            var units = Enumerable.Range(0, n).Where(a => BigInteger.GreatestCommonDivisor(a, n) == 1).ToArray();
            var all = group.Characters.ToArray();
            Assert.Equal(units.Length, all.Length);
            Assert.Equal(all.Length, all.Distinct().Count());
            foreach (var chi in all)
            {
                foreach (var a in units)
                {
                    foreach (var b in units) { Assert.Equal(chi[a] * chi[b], chi[(long)a * b]); }
                }

                var sum = units.Aggregate(CyclotomicNumber.Zero, (s, a) => s + chi[a]);
                Assert.Equal(chi.IsPrincipal ? CyclotomicNumber.Of(units.Length) : CyclotomicNumber.Zero, sum);
                if (chi.IsPrimitive)
                {
                    // |tau(chi)|^2 = n and tau_a = conj(chi(a)) tau_1 for primitive characters.
                    var tau = chi.GaussSum();
                    Assert.Equal(CyclotomicNumber.Of(n), tau.AbsSquared);
                    for (var a = 0; a < n; a++) { Assert.Equal(chi[a].Conjugate() * tau, chi.GaussSum(a)); }
                }
            }
        }

        var mod8 = new DirichletGroup(8).Characters.Select(c => c.Conductor).Order().ToArray();
        Assert.Equal([1, 4, 8, 8], mod8);
    }

    [Fact]
    public void ConductorsAndGaussSumsMatchTheDefinitions()
    {
        foreach (var n in new[] { 4, 8, 9, 12, 15, 16, 18, 24 })
        {
            var units = Enumerable.Range(1, n).Where(a => BigInteger.GreatestCommonDivisor(a, n) == 1).ToArray();
            foreach (var chi in new DirichletGroup(n).Characters)
            {
                var conductor = Enumerable.Range(1, n).First(d => n % d == 0
                    && units.Where(a => (a - 1) % d == 0).All(a => chi[a] == CyclotomicNumber.One));
                Assert.Equal(conductor, chi.Conductor);
                for (var a = 0; a < n; a++)
                {
                    var sum = units.Aggregate(CyclotomicNumber.Zero, (s, x) => s + chi[x] * CyclotomicNumber.RootOfUnity(a * x % n, n));
                    Assert.Equal(sum, chi.GaussSum(a));
                }
            }
        }
    }
}
