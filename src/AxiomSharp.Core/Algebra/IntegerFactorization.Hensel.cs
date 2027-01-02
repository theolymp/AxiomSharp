using System.Numerics;
using AxiomSharp.Core.Solving;

namespace AxiomSharp.Core.Algebra;

internal static partial class IntegerFactorization
{
    // Lifts F = u_1 ... u_r (mod p), monic and pairwise coprime, to monic U_i with F = U_1 ... U_r (mod p^k) by splitting
    // the list in halves and lifting the two products.
    private static List<BigInteger[]> HenselLift(BigInteger[] f, List<int[]> factors, int p, int k)
    {
        if (factors.Count == 1)
        {
            return [Mod(f, BigInteger.Pow(p, k))];
        }

        int half = factors.Count / 2;
        var left = factors.GetRange(0, half);
        var right = factors.GetRange(half, factors.Count - half);
        var g = left.Aggregate(new int[] { 1 }, (acc, u) => MulP(acc, u, p));
        var h = right.Aggregate(new int[] { 1 }, (acc, u) => MulP(acc, u, p));
        var (gk, hk) = HenselLiftTwo(f, g, h, p, k);
        var result = HenselLift(gk, left, p, k);
        result.AddRange(HenselLift(hk, right, p, k));
        return result;
    }

    // Quadratic lifting: from f = g h and s g + t h = 1 (mod m), h monic, to the same modulo any divisor of m^2.
    private static (BigInteger[] G, BigInteger[] H) HenselLiftTwo(BigInteger[] f, int[] g0, int[] h0, int p, int k)
    {
        var (s0, t0) = BezoutP(g0, h0, p);
        var (g, h, s, t) = (Big(g0), Big(h0), Big(s0), Big(t0));
        var exponents = new Stack<int>();
        for (int e = k; e > 1; e = (e + 1) / 2)
        {
            exponents.Push(e);
        }

        foreach (var exponent in exponents)
        {
            var m = BigInteger.Pow(p, exponent);
            WorkBudget.Current?.Charge(SearchStage.Factorisation, f.Length * (1 + (int)(m.GetBitLength() / 64)));
            var error = Mod(Sub(f, Mul(g, h)), m);
            var (q, r) = DivRemMonic(MulMod(s, error, m), h, m);
            g = Mod(Add(g, Add(Mul(t, error), Mul(q, g))), m);
            h = Mod(Add(h, r), m);
            if (exponent == k)
            {
                break;
            }

            var b = Mod(Sub(Add(Mul(s, g), Mul(t, h)), [BigInteger.One]), m);
            var (c, d) = DivRemMonic(MulMod(s, b, m), h, m);
            s = Mod(Sub(s, d), m);
            t = Mod(Sub(t, Add(Mul(t, b), Mul(c, g))), m);
        }

        return (g, h);
    }

    // a = q b + r (mod m) with a monic b
    private static (BigInteger[] Quotient, BigInteger[] Remainder) DivRemMonic(BigInteger[] a, BigInteger[] b, BigInteger m)
    {
        int db = b.Length - 1;
        if (a.Length - 1 < db)
        {
            return ([], a);
        }

        var r = (BigInteger[])a.Clone();
        var q = new BigInteger[a.Length - db];
        for (int i = a.Length - 1; i >= db; i--)
        {
            var c = ModP(r[i], m);
            q[i - db] = c;
            if (c.IsZero)
            {
                continue;
            }

            for (int j = 0; j <= db; j++)
            {
                r[i - db + j] -= c * b[j];
            }
        }

        return (Trim(q), Mod(r[..db], m));
    }
}
