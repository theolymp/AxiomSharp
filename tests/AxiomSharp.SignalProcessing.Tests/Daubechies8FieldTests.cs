using System.Numerics;

namespace AxiomSharp.SignalProcessing.Tests;

public class Daubechies8FieldTests
{
    // Best basis takes a number of the Daubechies-8 field to be 0 exactly when all 24 coefficients are. That needs the tower to have
    // degree 24: the cubic 20y^3+10y^2+4y+1 has no rational root (a root is -1/d with d dividing 20), and none of the three radicands is a
    // square below its root, which is proved by one prime p and a reduction mod p of the field under which the radicand is a non-residue.
    [Fact]
    public void TheDaubechies8TowerHasDegree24()
    {
        foreach (var d in new[] { 1, 2, 4, 5, 10, 20 })
        {
            // 20y^3+10y^2+4y+1 at y = -1/d, times d^3
            Assert.NotEqual(0, -20 + 10 * d - 4 * d * d + d * d * d);
        }

        var proved = new bool[3];
        for (long p = 101; p < 20000 && proved.Contains(false); p += 2)
        {
            if (Enumerable.Range(3, (int)Math.Sqrt(p)).Any(f => p % f == 0 && f < p))
            {
                continue;
            }

            long Mod(long a) => ((a % p) + p) % p;
            long Inverse(long a) => (long)BigInteger.ModPow(a, p - 2, p);
            List<long> Roots(long a) => [.. Enumerable.Range(1, (int)p - 1).Select(r => (long)r).Where(r => r * r % p == a)];
            foreach (var y in Enumerable.Range(0, (int)p).Select(v => (long)v).Where(v => Mod(20 * v * v % p * v + 10 * v * v + 4 * v + 1) == 0))
            {
                // q = y^2 + y/2 + 1/5 and p' = 1/2 + y
                var q = Mod(y * y + y * Inverse(2) + Inverse(5));
                var half = Mod(Inverse(2) + y);
                var sm = q * Mod(1 + half + q) % p;
                if (sm == 0)
                {
                    continue;
                }

                proved[0] |= Roots(sm).Count == 0;
                foreach (var m in Roots(sm))
                {
                    var u2 = Mod(4 * (2 * q + 1 + half + 2 * m));
                    var sn = u2 * Mod(u2 - 4) % p;
                    if (sn == 0)
                    {
                        continue;
                    }

                    proved[1] |= Roots(sn).Count == 0;
                    var sv = Mod(y * y - y);
                    proved[2] |= Roots(sn).Count > 0 && sv != 0 && Roots(sv).Count == 0;
                }
            }
        }

        Assert.Equal([true, true, true], proved);
    }
}
