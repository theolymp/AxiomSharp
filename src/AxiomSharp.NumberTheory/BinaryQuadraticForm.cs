using System.Numerics;
using AxiomSharp.Core.NumberSystems;

namespace AxiomSharp.NumberTheory;

/// <summary>A $2\times2$ integer matrix $\begin{pmatrix}p&amp;q\\r&amp;s\end{pmatrix}$ acting on the variables of a form: $(x,y)\mapsto(px+qy,\;rx+sy)$.</summary>
public readonly record struct FormTransform(BigInteger P, BigInteger Q, BigInteger R, BigInteger S)
{
    /// <summary>The identity.</summary>
    public static FormTransform Identity => new(1, 0, 0, 1);

    /// <summary>$ps-qr$ ($1$ for a proper equivalence).</summary>
    public BigInteger Determinant => P * S - Q * R;

    /// <summary>The inverse of a matrix of determinant $1$.</summary>
    public FormTransform Inverse() => Determinant.IsOne
        ? new(S, -Q, -R, P)
        : throw new InvalidOperationException("Only matrices of determinant 1 are inverted.");

    /// <summary>Matrix product.</summary>
    public static FormTransform operator *(FormTransform a, FormTransform b) => new(
        a.P * b.P + a.Q * b.R, a.P * b.Q + a.Q * b.S, a.R * b.P + a.S * b.R, a.R * b.Q + a.S * b.S);
}

/// <summary>
/// The integral binary quadratic form $f(x,y)=ax^2+bxy+cy^2$ with discriminant $D=b^2-4ac$.
/// Equivalence always means <b>proper</b> equivalence (determinant $+1$).
/// </summary>
/// <remarks>
/// Reduced forms: for $D&lt;0$, $a>0$: $|b|\le a\le c$, and $b\ge0$ if $|b|=a$ or $a=c$ (negative definite forms are the negatives);
/// for non-square $D>0$: $|\sqrt D-2|a||&lt;b&lt;\sqrt D$ (a cycle of reduced forms per class); for $D=s^2>0$: $(a,s,0)$ with
/// $0\le a&lt;s$; for $D=0$: $(g,0,0)$.
/// </remarks>
public sealed record BinaryQuadraticForm(BigInteger A, BigInteger B, BigInteger C)
{
    private const int CycleLimit = 1_000_000;
    private const long ClassGroupLimit = 100_000_000;

    /// <summary>$b^2-4ac$.</summary>
    public BigInteger Discriminant => B * B - 4 * A * C;

    /// <summary>$\gcd(a,b,c)$.</summary>
    public BigInteger Content => BigInteger.GreatestCommonDivisor(BigInteger.GreatestCommonDivisor(A, B), C);

    /// <summary>Whether the content is $1$.</summary>
    public bool IsPrimitive => Content.IsOne;

    /// <summary>The value $f(x,y)$.</summary>
    public BigInteger this[BigInteger x, BigInteger y] => A * x * x + B * x * y + C * y * y;

    /// <summary>The form $f(px+qy,\,rx+sy)$.</summary>
    public BinaryQuadraticForm Apply(FormTransform m) => new(
        this[m.P, m.R],
        2 * A * m.P * m.Q + B * (m.P * m.S + m.Q * m.R) + 2 * C * m.R * m.S,
        this[m.Q, m.S]);

    /// <summary>Whether the form satisfies the reduction conditions of its discriminant type.</summary>
    public bool IsReduced
    {
        get
        {
            var d = Discriminant;
            if (d.Sign < 0)
            {
                var f = A.Sign > 0 ? this : new BinaryQuadraticForm(-A, -B, -C);
                return BigInteger.Abs(f.B) <= f.A && f.A <= f.C && (f.B.Sign >= 0 || (BigInteger.Abs(f.B) != f.A && f.A != f.C));
            }

            var s = RationalMath.IntegerSqrt(d);
            if (s * s == d)
            {
                return s.IsZero ? B.IsZero && C.IsZero : C.IsZero && B == s && A.Sign >= 0 && A < s;
            }

            // sqrt(D) is irrational, so comparisons with it reduce to the integer part s.
            var two = 2 * BigInteger.Abs(A);
            return B.Sign > 0 && B <= s && two - B <= s && two + B > s;
        }
    }

    /// <summary>A reduced form properly equivalent to this one, with the matrix $M$ such that <c>Apply(M)</c> is the result.</summary>
    public (BinaryQuadraticForm Form, FormTransform Transform) Reduce()
    {
        var d = Discriminant;
        if (d.Sign < 0)
        {
            return ReduceDefinite();
        }

        var s = RationalMath.IntegerSqrt(d);
        if (s * s == d)
        {
            return ReduceSquare(s);
        }

        var f = this;
        var m = FormTransform.Identity;
        while (!f.IsReduced)
        {
            (f, var t) = f.Neighbour(s);
            m *= t;
        }

        return (f, m);
    }

    /// <summary>
    /// The cycle of reduced forms of this class for a non-square positive discriminant, starting with <see cref="Reduce"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The discriminant is negative or a square.</exception>
    /// <exception cref="NotSupportedException">The cycle is longer than $10^6$ (cycle lengths grow like $\sqrt D$).</exception>
    public IReadOnlyList<BinaryQuadraticForm> Cycle()
    {
        var d = Discriminant;
        var s = d.Sign > 0 ? RationalMath.IntegerSqrt(d) : BigInteger.Zero;
        if (d.Sign <= 0 || s * s == d)
        {
            throw new InvalidOperationException("Cycles exist for positive non-square discriminants only.");
        }

        var start = Reduce().Form;
        var list = new List<BinaryQuadraticForm> { start };
        for (var f = start.Neighbour(s).Form; f != start; f = f.Neighbour(s).Form)
        {
            if (list.Count >= CycleLimit)
            {
                throw new NotSupportedException("The cycle of reduced forms has more than 1000000 members.");
            }

            list.Add(f);
        }

        return list;
    }

    /// <summary>A matrix $M$ of determinant $1$ with <c>Apply(M) == other</c>, or <c>null</c> if the forms are not properly equivalent.</summary>
    /// <exception cref="NotSupportedException">An indefinite cycle is longer than $10^6$.</exception>
    public FormTransform? EquivalenceTo(BinaryQuadraticForm other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var d = Discriminant;
        if (d != other.Discriminant || Content != other.Content)
        {
            return null;
        }

        var (f, m) = Reduce();
        var (g, n) = other.Reduce();
        var s = d.Sign > 0 ? RationalMath.IntegerSqrt(d) : BigInteger.Zero;
        if (d.Sign > 0 && s * s != d)
        {
            var start = f;
            for (var steps = 0; f != g; steps++)
            {
                if (steps >= CycleLimit)
                {
                    throw new NotSupportedException("The cycle of reduced forms has more than 1000000 members.");
                }

                (f, var t) = f.Neighbour(s);
                m *= t;
                if (f == start)
                {
                    return null;
                }
            }
        }

        return f == g ? m * n.Inverse() : null;
    }

    /// <summary>
    /// The composition of two primitive forms of the same discriminant (Dirichlet: united forms), returned reduced.
    /// Negative discriminants require positive definite forms.
    /// </summary>
    public BinaryQuadraticForm Compose(BinaryQuadraticForm other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var d = Discriminant;
        if (d != other.Discriminant)
        {
            throw new ArgumentException("The forms must have the same discriminant.", nameof(other));
        }

        if (!IsPrimitive || !other.IsPrimitive)
        {
            throw new ArgumentException("Composition is defined for primitive forms.", nameof(other));
        }

        if (d.Sign < 0 && (A.Sign < 0 || other.A.Sign < 0))
        {
            throw new ArgumentException("For negative discriminants both forms must be positive definite.", nameof(other));
        }

        if (d.IsZero)
        {
            throw new NotSupportedException("Composition is not defined for discriminant 0.");
        }

        var f = WithCoprimeLeading(1);
        var g = other.WithCoprimeLeading(f.A);
        var modulus = BigInteger.Abs(g.A);
        // B = f.B + 2 f.A k with B = g.B (mod 2 g.A); both middle coefficients have the parity of D.
        var k = modulus.IsOne ? BigInteger.Zero
            : ModularArithmetic.Mod((g.B - f.B) / 2 * ModularArithmetic.ModInverse(ModularArithmetic.Mod(f.A, modulus), modulus)!.Value, modulus);
        var b = f.B + 2 * f.A * k;
        var a = f.A * g.A;
        return new BinaryQuadraticForm(a, b, (b * b - d) / (4 * a)).Reduce().Form;
    }

    /// <summary>The inverse class $(a,-b,c)$, reduced.</summary>
    public BinaryQuadraticForm Inverse() => new BinaryQuadraticForm(A, -B, C).Reduce().Form;

    /// <summary>The principal form of the discriminant $D\equiv0,1\pmod4$.</summary>
    public static BinaryQuadraticForm Principal(BigInteger discriminant)
    {
        var r = (int)ModularArithmetic.Mod(discriminant, 4);
        if (r > 1)
        {
            throw new ArgumentException("A discriminant is 0 or 1 modulo 4.", nameof(discriminant));
        }

        return new BinaryQuadraticForm(1, r, (r - discriminant) / 4);
    }

    /// <summary>
    /// All reduced primitive positive definite forms of the discriminant $D&lt;0$; their number is the class number $h(D)$.
    /// </summary>
    /// <exception cref="ArgumentException">$D$ is not a negative discriminant.</exception>
    /// <exception cref="NotSupportedException">$|D|>10^8$.</exception>
    public static IReadOnlyList<BinaryQuadraticForm> ReducedForms(BigInteger discriminant)
    {
        if (discriminant.Sign >= 0 || ModularArithmetic.Mod(discriminant, 4) > 1)
        {
            throw new ArgumentException("Expected a negative discriminant, 0 or 1 modulo 4.", nameof(discriminant));
        }

        if (-discriminant > ClassGroupLimit)
        {
            throw new NotSupportedException("Reduced forms are enumerated up to |D| = 100000000.");
        }

        long d = (long)discriminant;
        var result = new List<BinaryQuadraticForm>();
        for (long a = 1; 3 * a * a <= -d; a++)
        {
            for (var b = -a + 1; b <= a; b++)
            {
                var num = b * b - d;
                if (num % (4 * a) != 0)
                {
                    continue;
                }

                var c = num / (4 * a);
                if (c < a || (c == a && b < 0))
                {
                    continue;
                }

                var f = new BinaryQuadraticForm(a, b, c);
                if (f.IsPrimitive)
                {
                    result.Add(f);
                }
            }
        }

        return result;
    }

    /// <summary>The class group of a negative discriminant: its reduced forms and its cyclic decomposition.</summary>
    /// <exception cref="NotSupportedException">$|D|>10^8$.</exception>
    public static ClassGroup ClassGroupOf(BigInteger discriminant)
    {
        var forms = ReducedForms(discriminant);
        var h = forms.Count;
        var one = Principal(discriminant);
        var invariants = new List<long>();
        foreach (var (prime, exponent) in PrimeNumbers.PrimeFactorization((long)h))
        {
            // N_k = #{x : x^(p^k) = 1} = p^(sum_i min(k, e_i)), so log_p(N_k / N_(k-1)) factors have e_i >= k.
            var powers = forms.ToArray();
            var previous = 0;
            var atLeast = new List<int>();
            for (var k = 1; previous < exponent; k++)
            {
                var count = 0;
                for (var i = 0; i < powers.Length; i++)
                {
                    powers[i] = Power(powers[i], prime, one);
                    if (powers[i] == one)
                    {
                        count++;
                    }
                }

                var log = 0;
                for (var v = count; v > 1; v /= (int)prime)
                {
                    log++;
                }

                atLeast.Add(log - previous);
                previous = log;
            }

            for (var i = 0; i < atLeast[0]; i++)
            {
                long order = 1;
                foreach (var n in atLeast)
                {
                    if (n > i)
                    {
                        order *= prime;
                    }
                }

                while (invariants.Count <= i)
                {
                    invariants.Add(1);
                }

                invariants[i] *= order;
            }
        }

        return new ClassGroup(discriminant, forms, invariants);
    }

    /// <summary>
    /// Integers $(x,y)$ with $f(x,y)=n$, or <c>null</c> if $n$ is not represented. A representation with $\gcd(x,y)=g$
    /// is searched through $n/g^2$: $m$ is represented primitively iff $f$ is equivalent to $(m,b,c)$ with
    /// $b^2\equiv D\pmod{4|m|}$, $0\le b&lt;2|m|$.
    /// </summary>
    /// <exception cref="NotSupportedException">More than $10^4$ square roots of $D$ modulo $4|n|$, or a cycle longer than $10^6$.</exception>
    public (BigInteger X, BigInteger Y)? Represent(BigInteger n)
    {
        if (n.IsZero)
        {
            return (0, 0);
        }

        var d = Discriminant;
        if (d.Sign < 0 && n.Sign != A.Sign)
        {
            return null;
        }

        var divisors = new List<BigInteger> { 1 };
        foreach (var (p, e) in PrimeNumbers.PrimeFactorization(BigInteger.Abs(n)))
        {
            var count = divisors.Count;
            var power = BigInteger.One;
            for (var i = 1; i <= e / 2; i++)
            {
                power *= p;
                for (var j = 0; j < count; j++)
                {
                    divisors.Add(divisors[j] * power);
                }
            }
        }

        foreach (var g in divisors)
        {
            var m = n / (g * g);
            var modulus = 4 * BigInteger.Abs(m);
            foreach (var b in ModularArithmetic.ModularRoots(ModularArithmetic.Mod(d, modulus), 2, modulus))
            {
                if (b >= modulus / 2)
                {
                    continue;
                }

                var candidate = new BinaryQuadraticForm(m, b, (b * b - d) / (4 * m));
                if (EquivalenceTo(candidate) is { } t)
                {
                    return (g * t.P, g * t.R);
                }
            }
        }

        return null;
    }

    /// <inheritdoc/>
    public override string ToString() => $"({A}, {B}, {C})";

    private static BinaryQuadraticForm Power(BinaryQuadraticForm f, long e, BinaryQuadraticForm one)
    {
        var result = one;
        while (e > 0)
        {
            if ((e & 1) == 1)
            {
                result = result.Compose(f);
            }

            e >>= 1;
            if (e > 0)
            {
                f = f.Compose(f);
            }
        }

        return result;
    }

    // An equivalent form whose leading coefficient is non-zero and coprime to m.
    private BinaryQuadraticForm WithCoprimeLeading(BigInteger m)
    {
        for (var radius = 1; radius < 1000; radius++)
        {
            for (var x = -radius; x <= radius; x++)
            {
                for (var y = 0; y <= radius; y++)
                {
                    if (Math.Max(Math.Abs(x), y) != radius && !(radius == 1 && x == 1 && y == 0))
                    {
                        continue;
                    }

                    var value = this[x, y];
                    if (value.IsZero || !BigInteger.GreatestCommonDivisor(value, m).IsOne)
                    {
                        continue;
                    }

                    var (g, u, v) = ModularArithmetic.ExtendedGCD((BigInteger)x, (BigInteger)y);
                    if (BigInteger.Abs(g).IsOne)
                    {
                        // det (x, -v*g; y, u*g) = g (x u + y v) = g^2 = 1.
                        return Apply(new FormTransform(x, -v * g, y, u * g));
                    }
                }
            }
        }

        throw new InvalidOperationException("No value coprime to the modulus was found.");
    }

    private (BinaryQuadraticForm, FormTransform) ReduceDefinite()
    {
        var negative = A.Sign < 0;
        var f = negative ? new BinaryQuadraticForm(-A, -B, -C) : this;
        var m = FormTransform.Identity;
        while (true)
        {
            // x -> x + t y moves b into (-a, a].
            var two = 2 * f.A;
            var t = FloorDiv(f.A - f.B, two);
            if (!t.IsZero)
            {
                var shift = new FormTransform(1, t, 0, 1);
                f = f.Apply(shift);
                m *= shift;
            }

            if (f.A > f.C || (f.A == f.C && f.B.Sign < 0))
            {
                var swap = new FormTransform(0, -1, 1, 0);
                f = f.Apply(swap);
                m *= swap;
                continue;
            }

            return (negative ? new BinaryQuadraticForm(-f.A, -f.B, -f.C) : f, m);
        }
    }

    private (BinaryQuadraticForm, FormTransform) ReduceSquare(BigInteger s)
    {
        if (A.IsZero && B.IsZero && C.IsZero)
        {
            return (this, FormTransform.Identity);
        }

        // A primitive zero (x, y) of f becomes the second column; of the two zeros one gives the middle coefficient +s.
        foreach (var candidate in new[] { (-B + s, 2 * A), (-B - s, 2 * A), (-C, B), (BigInteger.One, BigInteger.Zero), (BigInteger.Zero, BigInteger.One) })
        {
            var (x, y) = candidate;
            var g = BigInteger.GreatestCommonDivisor(x, y);
            if (g.IsZero)
            {
                continue;
            }

            x /= g;
            y /= g;
            if (!this[x, y].IsZero)
            {
                continue;
            }

            // det (a h, x; -b h, y) = h (a y + b x) = h^2 = 1 with a y + b x = h = +-1.
            var (h, a, b) = ModularArithmetic.ExtendedGCD(y, x);
            var m = new FormTransform(a * h, x, -b * h, y);
            var f = Apply(m);
            if (f.B != s)
            {
                continue;
            }

            if (s.IsZero)
            {
                return (f, m);
            }

            var k = FloorDiv(-f.A + ModularArithmetic.Mod(f.A, s), s);
            var shear = new FormTransform(1, 0, k, 1);
            return (f.Apply(shear), m * shear);
        }

        throw new InvalidOperationException("A form of square discriminant has a rational zero.");
    }

    // The right neighbour (c, r, *) with r = -b (mod 2c), via (x, y) -> (-y, x + t y).
    private (BinaryQuadraticForm Form, FormTransform Transform) Neighbour(BigInteger rootD)
    {
        var two = 2 * BigInteger.Abs(C);
        var low = BigInteger.Abs(C) > rootD ? 1 - BigInteger.Abs(C) : rootD - two + 1;
        var r = low + ModularArithmetic.Mod(-B - low, two);
        var t = (r + B) / (2 * C);
        var m = new FormTransform(0, -1, 1, t);
        return (new BinaryQuadraticForm(C, r, (r * r - Discriminant) / (4 * C)), m);
    }

    private static BigInteger FloorDiv(BigInteger a, BigInteger b)
    {
        var q = BigInteger.DivRem(a, b, out var rem);
        return !rem.IsZero && (rem.Sign < 0) != (b.Sign < 0) ? q - 1 : q;
    }

}

/// <summary>The class group of a negative discriminant.</summary>
/// <param name="Discriminant">$D&lt;0$.</param>
/// <param name="Forms">The reduced primitive forms, one per class.</param>
/// <param name="Invariants">Orders $d_1,d_2,\dots$ with $d_{i+1}\mid d_i$ and group $\cong\prod \mathbb{Z}/d_i$ (empty for $h=1$).</param>
public sealed partial record ClassGroup(BigInteger Discriminant, IReadOnlyList<BinaryQuadraticForm> Forms, IReadOnlyList<long> Invariants)
{
    /// <summary>The class number $h(D)$.</summary>
    public int ClassNumber => Forms.Count;
}
